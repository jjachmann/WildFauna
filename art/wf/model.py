"""Low-poly animal modelling kit.

An animal is a handful of closed, faceted parts (lofts of polygonal rings) placed on the creature's skeleton and
fused with an exact boolean union - the same kind of mesh the vanilla animals have: few polygons, clear planes,
readable anatomy. Only the centre and the left side are modelled; the right side is mirrored.

Skin weights come from each part's bone chain, the texture is painted per texel from 3D rules (pixel art, point
filtered like the vanilla textures) with baked sky occlusion.
"""
import bpy, bmesh, json, math, os, struct
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from .common import u2b, OUT

X = Vector((1, 0, 0)); Y = Vector((0, 1, 0)); Z = Vector((0, 0, 1))


def V(x=0.0, y=0.0, z=0.0):
    return Vector((x, y, z))


# ---------------------------------------------------------------- skeleton

class Skel:
    """Sculpted rest pose of a species (all transforms), in Blender coordinates."""

    def __init__(self, path):
        d = json.load(open(path))
        self.species = d["species"]; self.rig = d["rig"]; self.scale = d["scale"]
        self.pos = {}; self.parent = {}; self.order = []
        for b in d["bones"]:
            if b["name"] in self.pos:
                continue
            self.pos[b["name"]] = Vector(u2b(b["pos"]))
            self.parent[b["name"]] = b["parent"]
            self.order.append(b["name"])

    def __getitem__(self, n):
        return self.pos[n].copy()

    def __contains__(self, n):
        return n in self.pos

    def lerp(self, a, b, t):
        return self.pos[a].lerp(self.pos[b], t)


def mirror_name(n):
    for a, b in (("L ", "R "), (".L", ".R"), (".l", ".r"), ("R ", "L "), (".R", ".L"), (".r", ".l")):
        if n.startswith(a) and a.endswith(" "):
            return b + n[len(a):]
        if n.endswith(a) and a.startswith("."):
            return n[:-len(a)] + b
    return n


# ---------------------------------------------------------------- numeric helpers

def pchip(t, Y, tq):
    """Monotone cubic interpolation (Fritsch-Carlson): no overshoot between the given sections."""
    t = np.asarray(t, np.float64); Y = np.asarray(Y, np.float64); tq = np.asarray(tq, np.float64)
    one = Y.ndim == 1
    if one:
        Y = Y[:, None]
    n = len(t)
    if n == 2:
        s = ((tq - t[0]) / (t[1] - t[0]))[:, None]
        R = Y[0] * (1 - s) + Y[1] * s
        return R[:, 0] if one else R
    h = np.diff(t)[:, None]
    d = np.diff(Y, axis=0) / h
    m = np.zeros_like(Y)
    w1 = 2 * h[1:] + h[:-1]; w2 = h[1:] + 2 * h[:-1]
    same = (d[:-1] * d[1:]) > 0
    with np.errstate(divide='ignore', invalid='ignore'):
        hm = (w1 + w2) / (w1 / np.where(same, d[:-1], 1) + w2 / np.where(same, d[1:], 1))
    m[1:-1] = np.where(same, hm, 0.0)
    m[0] = d[0]; m[-1] = d[-1]
    i = np.clip(np.searchsorted(t, tq, side='right') - 1, 0, n - 2)
    hh = (t[i + 1] - t[i])[:, None]
    s = ((tq - t[i]) / hh[:, 0])[:, None]
    h00 = 2 * s ** 3 - 3 * s ** 2 + 1; h10 = s ** 3 - 2 * s ** 2 + s
    h01 = -2 * s ** 3 + 3 * s ** 2; h11 = s ** 3 - s ** 2
    R = h00 * Y[i] + h10 * hh * m[i] + h01 * Y[i + 1] + h11 * hh * m[i + 1]
    return R[:, 0] if one else R


def round_poly(pts, k=4):
    """Closed Catmull-Rom through the points of a cross-section outline: k points per original edge."""
    P = np.asarray(pts, np.float64); n = len(P)
    out = []
    for i in range(n):
        p0, p1, p2, p3 = P[(i - 1) % n], P[i], P[(i + 1) % n], P[(i + 2) % n]
        for j in range(k):
            s = j / k
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * s + (2 * p0 - 5 * p1 + 4 * p2 - p3) * s * s + (-p0 + 3 * p1 - 3 * p2 + p3) * s ** 3))
    return [tuple(q) for q in out]


def _hash3(ix, iy, iz):
    h = (ix * 374761393 + iy * 668265263 + iz * 1442695041) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    return ((h ^ (h >> 16)) & 0xFFFF).astype(np.float32) / 65535.0


def vnoise(P):
    """Value noise in 0..1 for points (n, 3)."""
    P = np.asarray(P, np.float64)
    i = np.floor(P).astype(np.int64); f = (P - i).astype(np.float32)
    f = f * f * (3 - 2 * f)
    r = 0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (f[:, 0] if dx else 1 - f[:, 0]) * (f[:, 1] if dy else 1 - f[:, 1]) * (f[:, 2] if dz else 1 - f[:, 2])
                r = r + w * _hash3(i[:, 0] + dx, i[:, 1] + dy, i[:, 2] + dz)
    return r


# ---------------------------------------------------------------- parts

class Ring:
    """One polygonal cross-section: centre c, half width w, extent up / dn along the loft's reference axis.
    yw moves the widest point up or down, sq is the superellipse exponent (2 round, >2 boxy, <2 diamond)."""

    def __init__(self, c, w, up=None, dn=None, yw=0.0, sq=2.0, n=None, pts=None, tw=0.0):
        self.c = Vector(c); self.w = w
        self.up = w if up is None else up
        self.dn = self.up if dn is None else dn
        self.yw = yw; self.sq = sq; self.n = Vector(n).normalized() if n is not None else None
        self.pts = pts; self.tw = tw


class Loft:
    def __init__(self, name, rings, sides=8, ref=Z, chain=None, side=None, cap0=True, cap1=True, group=None, smooth=None,
                 phase=0.0, solid=True, blend=None, dome=1.0, flow=None, fuse=None):
        self.name = name; self.rings = rings; self.sides = sides; self.ref = Vector(ref)
        self.chain = chain or []; self.side = side; self.cap0 = cap0; self.cap1 = cap1
        self.group = group or name; self.phase = phase; self.solid = solid
        self.blend = blend              # fillet radius where this part meets others (high-poly build); None = from its size
        self.dome = dome                # how far capped ends are rounded off (0 = flat)
        self.flow = flow                # fur direction override (vector); None = along the part
        self.fuse = fuse                # part of the fused skin? None = yes, except thin shells given by outlines (ears)

    def blend_radius(self):
        if self.blend is not None:
            return self.blend
        ws = sorted(r.w for r in self.rings)
        w = ws[len(ws) // 2]
        return w * (0.25 if self.rings[0].pts is not None else 0.7)

    def dense(self, spacing, sides=32):
        """The same part with interpolated sections (monotone cubic) and many sides: a smooth body instead of facets."""
        R = self.rings; n = len(R)
        fr = self.frames()
        cs = np.array([r.c[:] for r in R], np.float64)
        seg = np.maximum(np.linalg.norm(np.diff(cs, axis=0), axis=1), 1e-5)
        t = np.concatenate([[0.0], np.cumsum(seg)])
        tq = []
        for i in range(n - 1):
            k = int(min(12, max(1, math.ceil(seg[i] / spacing))))
            tq.extend(t[i] + seg[i] * j / k for j in range(k))
        tq.append(t[-1]); tq = np.array(tq)
        C = pchip(t, cs, tq)
        S = pchip(t, np.array([[r.w, r.up, r.dn, r.yw, r.sq, r.tw] for r in R]), tq)
        T0 = np.array([f[0][:] for f in fr]); T = pchip(t, T0, tq)
        T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9)
        # a section must not turn faster than its own radius allows, or neighbouring sections cross and the skin folds
        # (e.g. where the vertical trunk sections meet the tilted ones of a rising neck): spread every turn over a
        # stretch as long as the section is big
        rad = np.maximum(np.maximum(S[:, 0], S[:, 1]), S[:, 2])
        Ts = T.copy()
        for k in range(len(tq)):
            near = np.abs(tq - tq[k]) <= rad[k] * 1.1
            v = T[near].sum(axis=0)
            n_ = np.linalg.norm(v)
            if n_ > 1e-9:
                Ts[k] = v / n_
        T = Ts
        haspts = all(r.pts is not None for r in R)
        if haspts:
            PT = pchip(t, np.array([np.array(round_poly(r.pts)).ravel() for r in R]), tq)
        rings = []
        for k in range(len(tq)):
            pts = [tuple(q) for q in PT[k].reshape(-1, 2)] if haspts else None
            rings.append(Ring(C[k], S[k, 0], S[k, 1], S[k, 2], yw=S[k, 3], sq=S[k, 4], tw=S[k, 5], n=T[k], pts=pts))
        if not haspts and self.dome > 0:
            for end, cap in ((0, self.cap0), (-1, self.cap1)):
                if not cap:
                    continue
                r = rings[end]; m = min(r.w, r.up, r.dn) * self.dome
                if m < spacing * 0.3:
                    continue
                d = r.n * (1.0 if end == -1 else -1.0)
                extra = [Ring(r.c + d * (m * o), r.w * k, r.up * k, r.dn * k, yw=r.yw * k, sq=r.sq, tw=r.tw, n=r.n)
                         for (o, k) in ((0.16, 0.94), (0.30, 0.78), (0.40, 0.52), (0.44, 0.24))]
                if end == -1:
                    rings.extend(extra)
                else:
                    rings[0:0] = list(reversed(extra))
        l = Loft(self.name, rings, sides=sides, ref=self.ref, chain=self.chain, side=self.side, cap0=self.cap0, cap1=self.cap1,
                 group=self.group, phase=self.phase, solid=self.solid, blend=self.blend, dome=0.0)
        return l

    def frames(self):
        cs = [r.c for r in self.rings]
        out = []
        for i, r in enumerate(self.rings):
            if r.n is not None:
                T = r.n
            else:
                a = cs[max(0, i - 1)]; b = cs[min(len(cs) - 1, i + 1)]
                T = (b - a)
                if T.length < 1e-9:
                    T = out[-1][0] if out else Y.copy()
                T = T.normalized()
            B = self.ref - self.ref.dot(T) * T
            if B.length < 1e-6:
                B = (Y - Y.dot(T) * T)
            B.normalize()
            A = T.cross(B).normalized()
            out.append((T, A, B))
        return out

    def ring_points(self, r, A, B):
        n = self.sides
        pts = []
        if r.pts is not None:
            for (x, z) in r.pts:
                pts.append(r.c + A * x + B * z)
            return pts
        for k in range(n):
            th = math.pi / 2 + self.phase + 2 * math.pi * k / n + r.tw
            c, s = math.cos(th), math.sin(th)
            e = 2.0 / r.sq
            x = r.w * math.copysign(abs(c) ** e, c)
            z = (r.up if s >= 0 else r.dn) * math.copysign(abs(s) ** e, s) + r.yw * abs(c)
            pts.append(r.c + A * x + B * z)
        return pts

    def build(self, bm, mat_index, mirror=False):
        fr = self.frames()
        rows = []
        for r, (T, A, B) in zip(self.rings, fr):
            pts = self.ring_points(r, A, B)
            if mirror:
                pts = [Vector((-p.x, p.y, p.z)) for p in pts]
            rows.append([bm.verts.new(p) for p in pts])
        faces = []
        n = len(rows[0])
        for i in range(len(rows) - 1):
            a, b = rows[i], rows[i + 1]
            for k in range(n):
                k1 = (k + 1) % n
                try:
                    faces.append(bm.faces.new((a[k], a[k1], b[k1], b[k])))
                except ValueError:
                    pass
        if self.cap0:
            faces.append(bm.faces.new(rows[0]))
        if self.cap1:
            faces.append(bm.faces.new(list(reversed(rows[-1]))))
        for f in faces:
            f.material_index = mat_index
        return faces

    def path(self, mirror=False):
        return [Vector((-r.c.x, r.c.y, r.c.z)) if mirror else r.c.copy() for r in self.rings]


def sec(y, top, bot, w, wide=0.5, sq=2.0, x=0.0, n=None):
    """Trunk cross-section at station y given by its top and bottom height and half width;
    wide = where between bottom (0) and top (1) the section is widest."""
    zc = bot + (top - bot) * wide
    return Ring(V(x, y, zc), w, top - zc, zc - bot, sq=sq, n=Y if n is None else n)


class Frame:
    """Local frame in the sagittal plane: origin, forward direction pitched by `pitch` degrees (+ = nose up)."""

    def __init__(self, origin, pitch, facing=1.0):
        a = math.radians(pitch)
        self.o = Vector(origin)
        self.f = Vector((0, facing * math.cos(a), math.sin(a)))
        self.u = Vector((0, -facing * math.sin(a), math.cos(a)))

    def at(self, f, u=0.0, x=0.0):
        return self.o + self.f * f + self.u * u + X * x

    def ring(self, f, w, up, dn, u=0.0, **kw):
        return Ring(self.at(f, u), w, up, dn, n=self.f, **kw)


def toes(m, name, centre, width, length, height, chain, side='L', n=4, claw=0.0, claw_chain=None, fwd=1.0):
    """A row of toes along the front edge of a paw. centre = middle of that edge on the ground, width = half width of
    the paw; claw = claw length (0 = none; claws are loose parts in the group name + "_claw")."""
    for i in range(n):
        t = (i + 0.5) / n - 0.5
        x = centre.x + t * width * 1.72
        y0 = centre.y - fwd * (length * 0.75 + abs(t) * length * 0.55)   # the outer toes sit further back
        r = width / n * 1.08
        c0 = V(x, y0, height * 0.6); c1 = V(x + t * width * 0.12, y0 + fwd * length, height * 0.45)
        m.add(Loft("%s%d" % (name, i), [
            Ring(c0, r * 0.85, height * 0.55, height * 0.55),
            Ring(c0.lerp(c1, 0.55), r, height * 0.6, height * 0.5),
            Ring(c1, r * 0.8, height * 0.45, height * 0.42),
        ], sides=6, ref=Z, side=side, chain=chain, group=name, blend=r * 0.45, dome=1.2))
        if claw > 0:
            b = c1 + V(0, fwd * r * 0.5, height * 0.05)
            l = Loft("%s_claw%d" % (name, i), [
                Ring(b, r * 0.34, height * 0.26, height * 0.2),
                Ring(b + V(0, fwd * claw * 0.55, -height * 0.12), r * 0.24, height * 0.17, height * 0.14),
                Ring(b + V(0, fwd * claw, -height * 0.34), r * 0.05, height * 0.03, height * 0.03),
            ], sides=5, ref=Z, side=side, chain=claw_chain or chain, group=name + "_claw", cap0=False, dome=0.0)
            l.snap = False
            m.add_loose(l)


def polyline_t(path, p):
    """Arc fraction (0..1) of the point on the polyline nearest to p, and the distance."""
    best = (1e18, 0.0)
    total = sum((path[i + 1] - path[i]).length for i in range(len(path) - 1)) or 1.0
    acc = 0.0
    for i in range(len(path) - 1):
        a, b = path[i], path[i + 1]
        ab = b - a
        L2 = ab.length_squared
        t = 0.0 if L2 < 1e-12 else max(0.0, min(1.0, (p - a).dot(ab) / L2))
        q = a + ab * t
        d = (p - q).length_squared
        if d < best[0]:
            best = (d, (acc + ab.length * t) / total)
        acc += ab.length
    return best[1], math.sqrt(best[0])


# ---------------------------------------------------------------- model

class Model:
    def __init__(self, skel, name=None):
        self.skel = skel
        self.name = name or skel.species
        self.parts = []                 # lofts: centre parts and left-side parts (side='L')
        self.loose = []                 # lofts joined without boolean (eyes, thin fringes)
        self.own_bones = []             # (name, parent, head position, tail position)
        self.obj = None
        self.tex_size = 256
        self.fur = 0.28                 # strength of the painted fur strands (high-poly build)
        self.ao_rays = 14
        self.bald = []                  # parts without fur strands (eyes never have any)
        self.fur_strip = 0.0            # share of the texture (top) kept free for the fur tuft tiles
        self.facing = 1.0               # +1: the head is at +y; -1: the rig rests facing backwards (hare)
        self.vn_override = {}           # vertex -> normal written to the asset (fur tufts are lit like the skin under them)
        self.variants = []              # further coats on the same model (young animals): dict(rgb, img, path)
        self.knee = (1.0, 1.0)          # optional highlight compression (start, slope); off: the mod darkens coats itself
        self.part_names = []

    def add(self, loft):
        self.parts.append(loft); return loft

    def add_loose(self, loft):
        self.loose.append(loft); return loft

    def joint(self, n):
        """Bone position; own bones are looked up too."""
        for (bn, par, head, tail) in self.own_bones:
            if bn == n:
                return Vector(head)
        return self.skel[n]

    # ---- geometry

    def _mesh_from(self, lofts, mirror_sides, name):
        bm = bmesh.new()
        for l in lofts:
            idx = self.part_names.index(l.group)
            l.build(bm, idx, False)
            if mirror_sides and l.side == 'L':
                l.build(bm, idx, True)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me); bm.free()
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob

    def build(self, union=True, weld=1e-4):
        for l in self.parts + self.loose:
            if l.group not in self.part_names:
                self.part_names.append(l.group)
        sc = bpy.context.scene
        # every part as its own object -> exact boolean union
        objs = []
        for l in self.parts:
            objs.append(self._mesh_from([l], False, "part_" + l.name))
        base = objs[0]
        # one material per part: the boolean keeps them, so every face still knows its part afterwards
        mats = [bpy.data.materials.new("part_" + n) for n in self.part_names]
        for ob in objs:
            for mt in mats:
                ob.data.materials.append(mt)
        if union and len(objs) > 1:
            coll = bpy.data.collections.new("operands")
            sc.collection.children.link(coll)
            for ob in objs[1:]:
                sc.collection.objects.unlink(ob); coll.objects.link(ob)
            mod = base.modifiers.new("union", 'BOOLEAN')
            mod.operation = 'UNION'; mod.operand_type = 'COLLECTION'; mod.collection = coll; mod.solver = 'EXACT'
            bpy.context.view_layer.objects.active = base
            base.select_set(True)
            bpy.ops.object.modifier_apply(modifier=mod.name)
            for ob in list(coll.objects):
                bpy.data.objects.remove(ob, do_unlink=True)
            bpy.data.collections.remove(coll)
        elif len(objs) > 1:
            bpy.ops.object.select_all(action='DESELECT')
            for ob in objs:
                ob.select_set(True)
            bpy.context.view_layer.objects.active = base
            bpy.ops.object.join()
        # keep the left half, clean up
        bm = bmesh.new(); bm.from_mesh(base.data)
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_outer=True, dist=1e-6)
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=weld)
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges[:], dist=weld)
        for v in bm.verts:
            if abs(v.co.x) < 1e-5:
                v.co.x = 0.0
        # loose parts (no boolean): left ones and centre ones cut at the mirror plane
        for l in self.loose:
            l.build(bm, self.part_names.index(l.group), False)
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_outer=True, dist=1e-6)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(base.data); bm.free()
        base.name = self.name
        self.obj = base
        return base

    # ---- high-poly build: dense parts -> voxel union -> fillets where parts meet -> decimation

    def fused(self):
        return [l for l in self.parts if (l.fuse if l.fuse is not None else l.rings[0].pts is None)]

    def separate(self):
        """Parts joined to the skin without fusing: thin shells, eyes, claws."""
        return [l for l in self.parts if l not in self.fused()] + self.loose

    def _instances(self, spacing, sides):
        self.insts = []
        for l in self.fused():
            d = l.dense(spacing, sides)
            for mir in ((False, True) if l.side == 'L' else (False,)):
                bm = bmesh.new()
                d.build(bm, 0, mir)
                bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
                bmesh.ops.triangulate(bm, faces=bm.faces[:])
                co = np.array([v.co[:] for v in bm.verts])
                me = bpy.data.meshes.new("inst"); bm.to_mesh(me)
                self.insts.append(dict(loft=l, mirror=mir, part=self.part_names.index(l.group), bvh=BVHTree.FromBMesh(bm),
                                       mn=co.min(axis=0), mx=co.max(axis=0), blend=l.blend_radius(), mesh=me))
                bm.free()

    def classify(self, P, margin):
        """For every point: the part instance whose surface it lies on, and the distances to all instances."""
        P = np.asarray(P, np.float64); n = len(P); K = len(self.insts)
        D = np.full((n, K), 1e9, np.float32)
        for k, it in enumerate(self.insts):
            m = np.all((P >= it["mn"] - margin) & (P <= it["mx"] + margin), axis=1)
            fn = it["bvh"].find_nearest
            for i in np.nonzero(m)[0]:
                r = fn(P[i])
                if r[3] is not None:
                    D[i, k] = r[3]
        order = np.argsort(D, axis=1)[:, :3]
        best = order[:, 0].copy()
        amb = self.voxel * 2.0
        d2 = D[np.arange(n), order[:, 1]]
        for i in np.nonzero(d2 < amb)[0]:
            cands = [int(k) for k in order[i] if D[i, k] < amb]
            for k in cands:
                q = self.insts[k]["bvh"].find_nearest(P[i])[0]
                buried = False
                for j in cands:
                    if j == k:
                        continue
                    loc, nor, _, _ = self.insts[j]["bvh"].find_nearest(q)
                    if (q - loc).dot(nor) < -amb * 0.5:
                        buried = True; break
                if not buried:
                    best[i] = k; break
        return best, D

    def on_skin(self, P):
        """Part instance of points on the finished skin (looked up on the dense skin, where it is known exactly)."""
        find = self.skin_kd.find
        return np.array([self.skin_inst[find(p)[1]] for p in P], np.int64)

    def build_hi(self, tris=12000, voxel=None, sides=32, verbose=True):
        for l in self.parts + self.loose:
            if l.group not in self.part_names:
                self.part_names.append(l.group)
        sc = bpy.context.scene
        cs = np.array([r.c[:] for l in self.parts for r in l.rings])
        diag = float(np.linalg.norm(cs.max(axis=0) - cs.min(axis=0)))
        h = voxel or diag / 400.0
        self.voxel = h; self.hi = True
        self._instances(diag / 110.0, sides)
        # all parts in one mesh; the voxel remesh fuses overlapping closed shells into one skin
        bm = bmesh.new()
        for it in self.insts:
            bm.from_mesh(it["mesh"])
            bpy.data.meshes.remove(it["mesh"]); it["mesh"] = None
        me = bpy.data.meshes.new(self.name)
        bm.to_mesh(me); bm.free()
        base = bpy.data.objects.new(self.name, me)
        sc.collection.objects.link(base)
        bpy.ops.object.select_all(action='DESELECT')
        base.select_set(True); bpy.context.view_layer.objects.active = base
        mod = base.modifiers.new("skin", 'REMESH')
        mod.mode = 'VOXEL'; mod.voxel_size = h; mod.adaptivity = 0.0
        bpy.ops.object.modifier_apply(modifier=mod.name)
        me = base.data
        # keep the outer skin only (voids between parts leave inner shells)
        bm = bmesh.new(); bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        seen = np.full(len(bm.verts), -1, np.int32); comps = []
        for v in bm.verts:
            if seen[v.index] >= 0:
                continue
            ci = len(comps); stack = [v]; seen[v.index] = ci; cnt = 0
            while stack:
                x = stack.pop(); cnt += 1
                for e in x.link_edges:
                    o = e.other_vert(x)
                    if seen[o.index] < 0:
                        seen[o.index] = ci; stack.append(o)
            comps.append(cnt)
        if len(comps) > 1:
            keep = int(np.argmax(comps))
            bmesh.ops.delete(bm, geom=[v for v in bm.verts if seen[v.index] != keep], context='VERTS')
            if verbose:
                print("  shells removed:", sorted(comps)[:-1])
        bm.verts.ensure_lookup_table()
        nv = len(bm.verts)
        co = np.array([v.co[:] for v in bm.verts], np.float64)
        ev = np.array([(e.verts[0].index, e.verts[1].index) for e in bm.edges], np.int64)
        # fillets: smooth where a second part is close, over a width given by the blend radii of the two parts
        bls = sorted(it["blend"] for it in self.insts)
        rmax = bls[-2] if len(bls) > 1 else bls[0]             # widest fillet any pair of parts can have
        best, D = self.classify(co, rmax * 1.05)
        bl = np.array([it["blend"] for it in self.insts], np.float32)
        wv = np.zeros(nv, np.float32)
        for k in range(len(self.insts)):
            r = np.minimum(bl[best], bl[k])
            x = D[:, k] / r
            t = np.clip((1.0 - x) / 0.75, 0, 1); f = t * t * (3 - 2 * t)
            f = f * np.minimum(1.0, (r / rmax) ** 2)
            f[best == k] = 0
            wv = np.maximum(wv, f)
        iters = int(min(160, max(8, (rmax / h) ** 2 * 0.7)))
        deg = np.bincount(ev.ravel(), minlength=nv).astype(np.float64)
        lam = (0.5 * wv)[:, None].astype(np.float64)
        base_l = 0.25            # a little everywhere: takes the voxel grid out of the surface
        for itn in range(iters):
            acc = np.zeros_like(co)
            for c in range(3):
                acc[:, c] = np.bincount(ev[:, 0], weights=co[ev[:, 1], c], minlength=nv) + np.bincount(ev[:, 1], weights=co[ev[:, 0], c], minlength=nv)
            avg = acc / np.maximum(deg, 1)[:, None]
            l = lam if itn >= 2 else np.maximum(lam, base_l)
            co += (avg - co) * l
        co[:, 2] = np.maximum(co[:, 2], 0.0)                    # flat soles
        kd = KDTree(nv)
        for i in range(nv):
            kd.insert(co[i], i)
        kd.balance()
        self.skin_kd = kd; self.skin_inst = best.copy()
        for v, c in zip(bm.verts, co):
            v.co = c
        if verbose:
            print("  skin: %d verts, voxel %.4f, fillet up to %.3f (%d iterations)" % (nv, h, rmax, iters))
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_outer=True, dist=1e-7)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        nt = len(bm.faces)
        bm.to_mesh(me); bm.free()
        mod = base.modifiers.new("dec", 'DECIMATE')
        mod.decimate_type = 'COLLAPSE'; mod.ratio = min(1.0, (tris * 0.5) / max(nt, 1)); mod.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier=mod.name)
        bm = bmesh.new(); bm.from_mesh(base.data)
        for e in bm.edges:
            if len(e.link_faces) == 1:
                for v in e.verts:
                    v.co.x = 0.0
        for v in bm.verts:
            if v.co.x > 0:
                v.co.x = 0.0
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=h * 0.05)
        bmesh.ops.dissolve_degenerate(bm, edges=bm.edges[:], dist=h * 0.05)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        # part of every face (for skin weights)
        bm.faces.ensure_lookup_table()
        cen = np.array([f.calc_center_median()[:] for f in bm.faces])
        fb = self.on_skin(cen)
        for f, k in zip(bm.faces, fb):
            f.material_index = self.insts[int(k)]["part"]
        # loose parts (eyes) sit on the finished skin
        skin = BVHTree.FromBMesh(bm)
        for l in self.separate():
            # (a part may bring its own density: antlers are long, thin and many)
            d = l.dense(getattr(l, "spacing", None) or diag / 110.0,
                        getattr(l, "dense_sides", None) or (max(l.sides, 12) if l.rings[0].pts is None else l.sides))
            c0 = l.rings[0].c
            hit = skin.find_nearest(c0) if (getattr(l, "snap", True) and l in self.loose) else (None,)
            sh = (hit[0] - c0) if hit[0] is not None else Vector((0, 0, 0))
            for r in d.rings:
                r.c = r.c + sh
            l.shift = sh
            fs = d.build(bm, self.part_names.index(l.group), False)
            bmesh.ops.recalc_face_normals(bm, faces=fs)
            if not d.cap0 or not d.cap1:
                # an open dome: outward = away from its own axis start
                c0 = d.rings[0].c; c1 = d.rings[-1].c
                tip = max(fs, key=lambda f: (f.calc_center_median() - c0).dot(c1 - c0))
                if tip.normal.dot(c1 - c0) < 0:
                    bmesh.ops.reverse_faces(bm, faces=fs)
        bmesh.ops.triangulate(bm, faces=bm.faces[:])
        bm.to_mesh(base.data); bm.free()
        for n_ in self.part_names:
            base.data.materials.append(bpy.data.materials.new("part_" + n_))
        self.obj = base
        return base

    def unwrap(self, angle=66.0, margin=0.02):
        ob = self.obj
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True); bpy.context.view_layer.objects.active = ob
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        if getattr(self, "hi", False):
            try:
                bpy.ops.uv.smart_project(angle_limit=math.radians(angle), margin_method='FRACTION', island_margin=3.0 / self.tex_size)
            except TypeError as e:
                print("  smart_project: no margin_method:", e)
                bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=margin)
        else:
            bpy.ops.uv.smart_project(angle_limit=math.radians(angle), island_margin=margin)
        bpy.ops.object.mode_set(mode='OBJECT')
        if self.fur_strip > 0:
            k = 1.0 - self.fur_strip
            for l in ob.data.uv_layers.active.data:
                l.uv.y *= k

    def mirror(self):
        ob = self.obj
        mod = ob.modifiers.new("mirror", 'MIRROR')
        mod.use_axis = (True, False, False); mod.use_mirror_merge = True; mod.merge_threshold = 2e-4
        mod.use_mirror_u = False; mod.use_clip = True
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.modifier_apply(modifier=mod.name)

    def shade(self, angle=38.0):
        me = self.obj.data
        if getattr(self, "hi", False):
            angle = max(angle, 80.0)
        for p in me.polygons:
            p.use_smooth = True
        try:
            me.set_sharp_from_angle(angle=math.radians(angle))
        except Exception:
            bpy.context.view_layer.objects.active = self.obj
            bpy.ops.object.shade_auto_smooth(angle=math.radians(angle))

    # ---- skin weights

    def _chain_weights(self, loft, p, mirror):
        names = loft.chain
        if not names:
            return {}
        if mirror:
            names = [mirror_name(n) for n in names]
        if len(names) == 1:
            return {names[0]: 1.0}
        pts = [self.joint(n) for n in names]
        # segment i (joint i -> joint i+1) belongs to bone i; the last bone owns everything beyond its joint
        best = None
        for i in range(len(pts) - 1):
            a, b = pts[i], pts[i + 1]
            ab = b - a; L2 = ab.length_squared
            t = 0.0 if L2 < 1e-12 else (p - a).dot(ab) / L2
            tc = max(0.0, min(1.0, t))
            d = (p - (a + ab * tc)).length
            if best is None or d < best[0]:
                best = (d, i, t)
        d, i, t = best
        n = len(pts) - 1
        if i == n - 1 and t > 1.0:
            return {names[n]: 1.0} if t > 1.25 else {names[n]: (t - 1.0) / 0.25 * 0.5 + 0.5, names[i]: 0.5 - (t - 1.0) / 0.25 * 0.5}
        t = max(0.0, min(1.0, t))
        w = {names[i]: 1.0}
        bw = 0.3
        if t > 1 - bw:
            k = 0.5 * (1 - (1 - t) / bw)
            w = {names[i]: 1 - k, names[min(i + 1, n)]: k}
        elif t < bw and i > 0:
            k = 0.5 * (1 - t / bw)
            w = {names[i]: 1 - k, names[i - 1]: k}
        return w

    def weights(self, smooth_iters=3, extra=None):
        """Per vertex bone weights: from the part the vertex belongs to, then smoothed across part seams."""
        me = self.obj.data
        n = len(me.vertices)
        lofts = {}
        for l in self.parts + self.loose:
            lofts.setdefault(l.group, l)
        by_part = {}
        for l in self.parts + self.loose:
            by_part.setdefault(self.part_names.index(l.group), []).append(l)
        # vertex -> parts of its faces
        vparts = [set() for _ in range(n)]
        for p in me.polygons:
            for vi in p.vertices:
                vparts[vi].add(p.material_index)
        bones = []; bidx = {}
        W = []
        for vi, v in enumerate(me.vertices):
            acc = {}
            p = v.co
            mirror = p.x > 1e-6
            q = Vector((-abs(p.x), p.y, p.z))
            for pi in vparts[vi]:
                # nearest loft of that group
                cands = by_part.get(pi, [])
                l = min(cands, key=lambda L: polyline_t(L.path(), q)[1]) if len(cands) > 1 else (cands[0] if cands else None)
                if l is None:
                    continue
                w = self._chain_weights(l, q, False)
                for bn, x in w.items():
                    if mirror and l.side == 'L':
                        bn = mirror_name(bn)
                    acc[bn] = acc.get(bn, 0.0) + x
            if extra:
                acc = extra(self, v.co, acc) or acc
            W.append(acc)
            for bn in acc:
                if bn not in bidx:
                    bidx[bn] = len(bones); bones.append(bn)
        M = np.zeros((n, len(bones)), np.float32)
        for vi, acc in enumerate(W):
            s = sum(acc.values()) or 1.0
            for bn, x in acc.items():
                M[vi, bidx[bn]] = x / s
        # Laplacian smoothing over edges (blends shoulders/hips into the trunk)
        if smooth_iters:
            ev = np.array([e.vertices[:] for e in me.edges], np.int32)
            deg = np.zeros(n, np.float32)
            np.add.at(deg, ev[:, 0], 1); np.add.at(deg, ev[:, 1], 1)
            for _ in range(smooth_iters):
                S = np.zeros_like(M)
                np.add.at(S, ev[:, 0], M[ev[:, 1]]); np.add.at(S, ev[:, 1], M[ev[:, 0]])
                M = 0.5 * M + 0.5 * S / np.maximum(deg, 1)[:, None]
        # keep the four strongest
        if M.shape[1] > 4:
            idx = np.argsort(-M, axis=1)[:, 4:]
            np.put_along_axis(M, idx, 0.0, axis=1)
        M /= np.maximum(M.sum(axis=1, keepdims=True), 1e-8)
        self.bones = bones; self.W = M
        ob = self.obj
        ob.vertex_groups.clear()
        for bi, bn in enumerate(bones):
            g = ob.vertex_groups.new(name=bn)
            col = M[:, bi]
            for vi in np.nonzero(col > 1e-4)[0]:
                g.add([int(vi)], float(col[vi]), 'REPLACE')
        return M

    # ---- texture

    def texels(self):
        """Rasterises the left half's triangles in UV space. Returns texel arrays (ix, iy, P, N, part, face)."""
        me = self.obj.data
        S = self.tex_size
        uvl = me.uv_layers.active.data
        hi = getattr(self, "hi", False)
        ix = []; iy = []; P = []; N = []; PART = []
        cover = np.full((S, S), -1e9, np.float32)
        for poly in me.polygons:
            vs = [me.vertices[i].co for i in poly.vertices]
            if (vs[0].x + vs[1].x + vs[2].x) / 3 > 1e-6:
                continue
            n3 = np.array([me.vertices[i].normal[:] for i in poly.vertices], np.float64) if hi else None
            uv = np.array([uvl[li].uv[:] for li in poly.loop_indices], np.float64) * S
            p3 = np.array([v[:] for v in vs], np.float64)
            mn = np.floor(uv.min(axis=0) - 1).astype(int); mx = np.ceil(uv.max(axis=0) + 1).astype(int)
            mn = np.maximum(mn, 0); mx = np.minimum(mx, S - 1)
            if mx[0] < mn[0] or mx[1] < mn[1]:
                continue
            gx, gy = np.meshgrid(np.arange(mn[0], mx[0] + 1), np.arange(mn[1], mx[1] + 1))
            px = gx + 0.5; py = gy + 0.5
            a, b, c = uv
            area = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
            if abs(area) < 1e-12:
                continue
            w0 = ((b[0] - px) * (c[1] - py) - (c[0] - px) * (b[1] - py)) / area
            w1 = ((c[0] - px) * (a[1] - py) - (a[0] - px) * (c[1] - py)) / area
            w2 = 1 - w0 - w1
            inside = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
            # conservative by distance: any point of the triangle is sampled from a texel whose centre is at most
            # 0.71 texels away, so every texel that close to the triangle must carry its colour
            dist = np.full(px.shape, 1e9)
            for (p_, q_) in ((a, b), (b, c), (c, a)):
                ex = q_[0] - p_[0]; ey = q_[1] - p_[1]
                L2 = max(ex * ex + ey * ey, 1e-12)
                t = np.clip(((px - p_[0]) * ex + (py - p_[1]) * ey) / L2, 0, 1)
                dist = np.minimum(dist, np.hypot(px - (p_[0] + ex * t), py - (p_[1] + ey * t)))
            m = inside | (dist <= 0.75)
            if not m.any():
                continue
            # a texel goes to the triangle it lies deepest in (or, outside all of them, the one it is nearest to)
            depth = np.where(inside, dist, -dist)
            sel = m & (depth > cover[gy, gx])
            if not sel.any():
                continue
            w0c = np.clip(w0[sel], 0, 1); w1c = np.clip(w1[sel], 0, 1); w2c = np.clip(1 - w0c - w1c, 0, 1)
            ws = np.maximum(w0c + w1c + w2c, 1e-9); w0c = w0c / ws; w1c = w1c / ws; w2c = w2c / ws
            pts = w0c[:, None] * p3[0] + w1c[:, None] * p3[1] + w2c[:, None] * p3[2]
            xs = gx[sel]; ys = gy[sel]
            start = len(ix)
            cover[ys, xs] = depth[sel]
            ix.extend(xs.tolist()); iy.extend(ys.tolist())
            P.extend(pts.tolist()); PART.extend([poly.material_index] * len(xs))
            if hi:
                nn = w0c[:, None] * n3[0] + w1c[:, None] * n3[1] + w2c[:, None] * n3[2]
                N.extend(nn.tolist())
            else:
                N.extend([poly.normal[:]] * len(xs))
        ix = np.array(ix); iy = np.array(iy); P = np.array(P); N = np.array(N); PART = np.array(PART)
        # a texel may have been written twice (conservative overlap): keep the last writer per texel
        key = iy * S + ix
        _, last = np.unique(key[::-1], return_index=True)
        keep = len(key) - 1 - last
        ix, iy, P, N, PART = ix[keep], iy[keep], P[keep], N[keep], PART[keep]
        if hi:
            N = N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)
            # which part a texel is on is decided per texel (clean borders); eyes and other loose parts keep their faces
            loose = np.isin(PART, [self.part_names.index(l.group) for l in self.separate()])
            best = self.on_skin(P)
            pk = np.array([it["part"] for it in self.insts])[best]
            PART = np.where(loose, PART, pk)
            self.texel_inst = best
        return ix, iy, P, N, PART

    def uv_check(self, ix, iy, P):
        """Debug: samples every triangle and compares the 3D point with the one its texel was painted for."""
        me = self.obj.data
        S = self.tex_size
        tp = np.full((S, S, 3), np.nan)
        tp[iy, ix] = P
        uvl = me.uv_layers.active.data
        bad = 0; tot = 0; worst = []
        area = sum(p.area for p in me.polygons) * 0.5
        ts = math.sqrt(area / max(len(P), 1))
        for poly in me.polygons:
            vs = [me.vertices[i].co for i in poly.vertices]
            if (vs[0].x + vs[1].x + vs[2].x) / 3 > 1e-6:
                continue
            uv = [uvl[li].uv for li in poly.loop_indices]
            for w in ((0.34, 0.33, 0.33), (0.9, 0.05, 0.05), (0.05, 0.9, 0.05), (0.05, 0.05, 0.9), (0.48, 0.48, 0.04), (0.04, 0.48, 0.48), (0.48, 0.04, 0.48)):
                p = vs[0] * w[0] + vs[1] * w[1] + vs[2] * w[2]
                u = uv[0] * w[0] + uv[1] * w[1] + uv[2] * w[2]
                x = min(S - 1, max(0, int(u.x * S))); y = min(S - 1, max(0, int(u.y * S)))
                q = tp[y, x]
                tot += 1
                d = 1e9 if np.isnan(q[0]) else float(np.linalg.norm(q - np.array(p[:])))
                if d > ts * 4:
                    bad += 1
                    worst.append((d, poly.index, self.part_names[poly.material_index], round(poly.area / ts / ts, 2)))
        worst.sort(reverse=True)
        print("UVCHECK %s: %d of %d samples off by more than 4 texels (texel %.4f)" % (self.name, bad, tot, ts))
        from collections import Counter
        print("   by part:", Counter(w[2] for w in worst).most_common(8))
        print("   worst:", worst[:6])

    def occlusion(self, P, N, rays=14, dist=None, sky=0.35, ground=0.0):
        """Sky/ambient occlusion per texel (ray casts against the final mesh)."""
        ob = self.obj
        dg = bpy.context.evaluated_depsgraph_get()
        bvh = BVHTree.FromObject(ob, dg)
        mn = np.array(ob.bound_box).min(axis=0); mx = np.array(ob.bound_box).max(axis=0)
        size = float(np.linalg.norm(mx - mn))
        dist = dist or size * 0.35
        rng = np.random.default_rng(3)
        # cosine-weighted directions around +z, reused for every texel
        u1 = (np.arange(rays) + 0.5) / rays; u2 = rng.random(rays)
        r = np.sqrt(u1); ph = 2 * np.pi * u2
        loc = np.stack([r * np.cos(ph), r * np.sin(ph), np.sqrt(1 - u1)], axis=1)
        out = np.ones(len(P), np.float32)
        for i in range(len(P)):
            n = Vector(N[i]); p = Vector(P[i]) + n * (size * 0.004)
            t = n.orthogonal().normalized(); b = n.cross(t)
            hit = 0.0; tot = 0.0
            for d in loc:
                dv = t * d[0] + b * d[1] + n * d[2]
                wgt = 1.0 + sky * dv.z                      # light mostly comes from above
                tot += wgt
                if bvh.ray_cast(p, dv, dist)[0] is not None:
                    hit += wgt
                elif ground and dv.z < -1e-3 and p.z / -dv.z < dist:
                    hit += wgt * ground                     # the ground shades bellies and the insides of legs a little
            out[i] = 1.0 - hit / tot
        return out

    def paint(self, coat, path, noise=0.07, ao_strength=0.75, seed=1, alpha=None, ao=None):
        """coat(P, N, part, info) -> RGB array (linear 0..1, written as sRGB bytes). Returns the image array."""
        S = self.tex_size
        ix, iy, P, N, PART = self.texels()
        if os.environ.get("WF_UVCHECK"):
            self.uv_check(ix, iy, P)
        info = TexelInfo(self, P, N, PART)
        rgb = np.clip(np.asarray(coat(P, N, PART, info), np.float32), 0, 1)
        # highlight knee: Valheim's bloom makes bright albedo glow, so whites are stored as light grey
        k0, ks = self.knee
        rgb = np.where(rgb > k0, k0 + (rgb - k0) * ks, rgb)
        hi = getattr(self, "hi", False)
        occ = (self.occlusion(P, N, rays=self.ao_rays, ground=0.45 if hi else 0.0)) if ao is None else ao
        shade = (1 - ao_strength) + ao_strength * np.maximum(occ, 0.35)      # creases stay readable, never black
        rng = np.random.default_rng(seed)
        grain = 1 + (rng.random(len(P)).astype(np.float32) - 0.5) * 2 * noise
        if hi and self.fur > 0:
            # fur: strands along the direction of each part (two sizes) and soft mottling
            me = self.obj.data
            area = sum(p.area for p in me.polygons) * 0.5
            ts = math.sqrt(area / max(len(P), 1))                      # size of a texel on the animal
            F = info.flow()
            along = (P * F).sum(axis=1)[:, None] * F
            across = P - along
            s1 = vnoise(across / (ts * 1.9) + along / (ts * 11.0))
            s2 = vnoise(across / (ts * 4.2) + along / (ts * 21.0) + 17.3)
            clump = vnoise(P / (ts * 13.0) + 9.7)
            mot = vnoise(P / (ts * 45.0) + 5.1)
            strand = (s1 - 0.5) * 1.1 + (s2 - 0.5) * 0.8 + (clump - 0.5) * 0.45 + (mot - 0.5) * 0.4
            grain = grain * (1 + strand * self.fur * info.fur_mask())
        self._painted = (P, N, PART, info, np.clip(rgb * shade[:, None], 0, 1))
        self._pstate = (ix, iy, shade, grain)
        rgb = np.clip(rgb * (shade * grain)[:, None], 0, 1)
        img = self._compose(ix, iy, rgb)
        self.texture = img
        from .common import save_pixels
        save_pixels(img, path)
        return img

    def paint_variant(self, coat, path):
        """Another coat for the same model (e.g. the young): same shading and strands as the coat painted before."""
        P, N, PART, info, _ = self._painted
        ix, iy, shade, grain = self._pstate
        rgb = np.clip(np.asarray(coat(P, N, PART, info), np.float32), 0, 1)
        img = self._compose(ix, iy, np.clip(rgb * (shade * grain)[:, None], 0, 1))
        self.variants.append(dict(rgb=np.clip(rgb * shade[:, None], 0, 1), img=img, path=path))
        from .common import save_pixels
        save_pixels(img, path)
        return img

    def _compose(self, ix, iy, rgb):
        S = self.tex_size
        img = np.zeros((S, S, 4), np.float32)
        mask = np.zeros((S, S), bool)
        img[iy, ix, :3] = rgb; img[iy, ix, 3] = 1.0; mask[iy, ix] = True
        # bleed colours outwards so point sampling at island borders never hits empty texels
        for _ in range(6):
            acc = np.zeros_like(img[..., :3]); cnt = np.zeros((S, S), np.float32)
            for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                sh = np.roll(np.roll(img[..., :3], dy, 0), dx, 1); ms = np.roll(np.roll(mask, dy, 0), dx, 1)
                acc += sh * ms[..., None]; cnt += ms
            new = (~mask) & (cnt > 0)
            img[new, :3] = acc[new] / cnt[new][:, None]
            mask |= new
        img[~mask, :3] = rgb.mean(axis=0)
        img[..., 3] = 1.0
        return img

    # ---- fur tufts

    def add_fur(self, fur, path, lift=14.0, spacing=0.8, width=0.62, colours=16, seed=5, segments=1):
        """Shingles the coat with fur tufts like the vanilla bear's: small bent cards that lie along the hair, stand
        a little off the skin and end in jagged strands (alpha cut-out). fur(P, N, part, info) gives the tuft length
        for every texel of the left half (0 = none). Tufts take the colour of the coat under their root; their tiles
        live in the strip at the top of the texture. Call after paint() (the mesh must be mirrored already)."""
        P, N, PART, info, rgb = self._painted
        S = self.tex_size
        L = np.asarray(fur(P, N, PART, info), np.float64)
        F = info.flow()
        f = F - (F * N).sum(axis=1, keepdims=True) * N
        fl = np.linalg.norm(f, axis=1)
        lmin = 0.5 * float(np.median(L[L > 1e-4])) if (L > 1e-4).any() else 0.0     # no swarms of tiny tufts where the length fades out
        ok = np.nonzero((L > max(lmin, 1e-4)) & (fl > 0.25) & (P[:, 0] <= 0))[0]
        if not len(ok):
            return 0
        rng = np.random.default_rng(seed)
        cand = rng.permutation(ok)[:60000]
        # Poisson-disk selection: tufts keep a distance in proportion to their size
        cell = float(L[cand].max()) * spacing
        grid = {}
        roots = []
        for i in cand:
            p = P[i]; r = L[i] * spacing
            key = (int(math.floor(p[0] / cell)), int(math.floor(p[1] / cell)), int(math.floor(p[2] / cell)))
            free = True
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    for dz in (-1, 0, 1):
                        for j in grid.get((key[0] + dx, key[1] + dy, key[2] + dz), ()):
                            d = P[j] - p
                            rr = 0.5 * (r + L[j] * spacing)
                            if d[0] * d[0] + d[1] * d[1] + d[2] * d[2] < rr * rr:
                                free = False; break
                        if not free: break
                    if not free: break
                if not free: break
            if free:
                grid.setdefault(key, []).append(i); roots.append(i)
        roots = np.array(roots)
        # palette of tuft colours (k-means over the coat colours at the roots)
        # a tuft takes the average coat colour around its root (single specks must not colour a whole tuft)
        sub = rng.permutation(len(P))[:30000]
        ckd = KDTree(len(sub))
        for j, t_ in enumerate(sub):
            ckd.insert(P[t_], j)
        ckd.balance()
        C = np.zeros((len(roots), 3)); near_idx = []
        for ri, i in enumerate(roots):
            near = [sub[j] for (_, j, _) in ckd.find_n(P[i], 10)]
            near_idx.append(near)
            C[ri] = rgb[near].mean(axis=0)
        K = min(colours, len(roots))
        cen = C[rng.choice(len(C), K, replace=False)].copy()
        for _ in range(14):
            lab = np.argmin(((C[:, None, :] - cen[None]) ** 2).sum(axis=2), axis=1)
            for k in range(K):
                if (lab == k).any():
                    cen[k] = C[lab == k].mean(axis=0)
        # tiles: 16 x 32 texels, root at the bottom, jagged strands at the top; 4 shapes per colour
        TW, TH, VAR = 16, 32, 4
        strip = int(round(self.fur_strip * S)); cols = S // TW
        assert strip >= TH * ((K * VAR + cols - 1) // cols), "fur strip too small"
        y_strip = S - strip
        shapes = []
        for v in range(VAR):
            r2 = np.random.default_rng(100 + v)
            n = int(r2.integers(5, 8))
            cs = (np.arange(n) + 0.5) / n * (TW - 3) + 1.5 + r2.uniform(-0.6, 0.6, n)
            hs = r2.uniform(0.55, 1.0, n); hs[int(r2.integers(1, n - 1))] = 1.0
            x = np.arange(TW) + 0.5
            h = np.max(hs[None, :] - np.abs(x[:, None] - cs[None, :]) * r2.uniform(0.3, 0.5, n)[None, :], axis=1)
            h = np.maximum(h, 0.2 + 0.05 * np.sin(x * 1.7 + v))
            h[0] = min(h[0], 0.2); h[-1] = min(h[-1], 0.2)
            near = np.min(np.abs(x[:, None] - cs[None, :]), axis=1)
            shapes.append((h, near, r2.uniform(-0.06, 0.06, TW)))
        tile_uv = {}

        def tiles(img, cen):
            img[y_strip:, :, :3] = cen.mean(axis=0)[None, None, :]; img[y_strip:, :, 3] = 0.0
            for k in range(K):
                for v in range(VAR):
                    t = k * VAR + v
                    x0 = (t % cols) * TW; y0 = y_strip + (t // cols) * TH
                    h, near, jit = shapes[v]
                    vv = (np.arange(TH) + 0.5) / TH
                    a = (vv[:, None] < h[None, :]).astype(np.float32)
                    # strands: lighter towards the tips, darker in the gaps between them
                    up = np.clip((vv[:, None] - 0.2) / 0.8, 0, 1)
                    sh = (1.0 + 0.07 * up) * (1.0 - 0.2 * np.clip(near[None, :] / 2.0, 0, 1) * up) * (1 + jit[None, :] * up)
                    img[y0:y0 + TH, x0:x0 + TW, :3] = np.clip(cen[k][None, None, :] * sh[..., None], 0, 1)
                    img[y0:y0 + TH, x0:x0 + TW, 3] = a
                    tile_uv[(k, v)] = ((x0 + 0.6) / S, (x0 + TW - 0.6) / S, (y0 + 0.6) / S, (y0 + TH - 0.6) / S)

        from .common import save_pixels
        tiles(self.texture, cen)
        save_pixels(self.texture, path)
        # the other coats of this model use the same tufts: their tiles take the colours of that coat at the same roots
        for var in self.variants:
            Cv = np.array([var["rgb"][n_].mean(axis=0) for n_ in near_idx])
            cv = np.array([Cv[lab == k].mean(axis=0) if (lab == k).any() else cen[k] for k in range(K)])
            tiles(var["img"], cv)
            save_pixels(var["img"], var["path"])
        # geometry: root - middle - tip, bent outwards and drooping a little; a twin on the right side
        me = self.obj.data
        nb = len(me.vertices)
        kd = KDTree(nb)
        for v in me.vertices:
            kd.insert(v.co, v.index)
        kd.balance()
        bm = bmesh.new(); bm.from_mesh(me)
        uvl = bm.loops.layers.uv.verify()
        a_ = math.radians(lift)
        newW = []; card_part = len(self.part_names)
        self.part_names.append("fur")
        ncards = 0
        for ri, i in enumerate(roots):
            p = P[i]; n = N[i]; fd = f[i] / fl[i]
            Li = L[i] * rng.uniform(0.82, 1.2); wi = L[i] * width * rng.uniform(0.8, 1.2) * 0.5
            side = np.cross(n, fd); side /= max(np.linalg.norm(side), 1e-9)
            yaw = rng.uniform(-0.3, 0.3)
            fd2 = fd * math.cos(yaw) + side * math.sin(yaw); side2 = np.cross(n, fd2)
            al = a_ * rng.uniform(0.7, 1.35)
            droop = 0.16 * Li * (1.0 - max(n[2], 0.0))
            root = p - n * (0.05 * Li) - fd2 * (0.12 * Li)
            mid = p + fd2 * (0.5 * Li * math.cos(al)) + n * (0.62 * Li * math.sin(al))
            tip = p + fd2 * (Li * math.cos(al)) + n * (Li * math.sin(al)); tip[2] -= droop
            k = int(lab[ri]); u0, u1, v0, v1 = tile_uv[(k, int(rng.integers(0, VAR)))]
            vm = v0 + (v1 - v0) * 0.5
            rows = ((root, wi, v0), (mid, wi * 1.05, vm), (tip, wi * 0.95, v1)) if segments > 1 else ((root, wi, v0), (tip, wi, v1))
            for mir in (False, True):
                sx = -1.0 if mir else 1.0
                vs = []
                for (c, w_, v_) in rows:
                    for sg, uu in ((-1.0, u0), (1.0, u1)):
                        q = c + side2 * (w_ * sg)
                        bv = bm.verts.new((q[0] * sx, q[1], q[2]))
                        vs.append((bv, uu, v_))
                rootv = Vector((p[0] * sx, p[1], p[2]))
                src = kd.find(rootv)[1]
                nrm = Vector((n[0] * sx, n[1], n[2])).normalized()
                for (bv, _, _) in vs:
                    newW.append((src, nrm))
                for (i0, i1, i2, i3) in (((0, 1, 3, 2), (2, 3, 5, 4)) if segments > 1 else ((0, 1, 3, 2),)):
                    quad = [vs[i0], vs[i1], vs[i2], vs[i3]]
                    if mir:
                        quad.reverse()
                    face = bm.faces.new([q_[0] for q_ in quad])
                    face.material_index = min(card_part, max(len(me.materials) - 1, 0))
                    face.smooth = True
                    for lp, q_ in zip(face.loops, quad):
                        lp[uvl].uv = (q_[1], q_[2])
                ncards += 1
        bmesh.ops.triangulate(bm, faces=[f_ for f_ in bm.faces if len(f_.verts) > 3])
        bm.to_mesh(me); bm.free()
        me.update()
        assert len(me.vertices) == nb + len(newW)
        W2 = np.zeros((len(newW), self.W.shape[1]), np.float32)
        for j, (src, nrm) in enumerate(newW):
            W2[j] = self.W[src]
            self.vn_override[nb + j] = nrm.copy()
        self.W = np.vstack([self.W, W2])
        self.fur_cards = ncards
        return ncards

    # ---- export

    def export(self, path, extra=None):
        """Binary asset for the mod (Unity root space, left-handed): split vertices, UVs, weights by bone name."""
        me = self.obj.data
        me.calc_loop_triangles()
        try:
            me.calc_normals_split()
        except Exception:
            pass
        uvl = me.uv_layers.active.data
        cn = me.corner_normals
        verts = {}; out_v = []; tris = []
        for lt in me.loop_triangles:
            tri = []
            for li, vi in zip(lt.loops, lt.vertices):
                n = self.vn_override[vi] if vi in self.vn_override else cn[li].vector
                uv = uvl[li].uv
                key = (vi, round(n.x, 3), round(n.y, 3), round(n.z, 3), round(uv.x, 5), round(uv.y, 5))
                o = verts.get(key)
                if o is None:
                    o = len(out_v); verts[key] = o
                    out_v.append((vi, (n.x, n.y, n.z), (uv.x, uv.y)))
                tri.append(o)
            tris.append((tri[0], tri[2], tri[1]))            # winding flips with the reflection
        with open(path, "wb") as f:
            def s(x):
                b = x.encode("utf-8"); f.write(struct.pack("<H", len(b))); f.write(b)
            f.write(b"WFA1")
            s(self.name)
            f.write(struct.pack("<H", len(self.bones)))
            for b in self.bones:
                s(b)
            f.write(struct.pack("<H", len(self.own_bones)))
            for (bn, par, head, tail) in self.own_bones:
                s(bn); s(par)
                f.write(struct.pack("<6f", head[0], head[2], head[1], tail[0], tail[2], tail[1]))
            f.write(struct.pack("<I", len(out_v)))
            for (vi, n, uv) in out_v:
                p = me.vertices[vi].co
                f.write(struct.pack("<8f", p.x, p.z, p.y, n[0], n[2], n[1], uv[0], uv[1]))
                w = self.W[vi]
                top = np.argsort(-w)[:4]
                f.write(struct.pack("<4H4f", *[int(t) for t in top], *[float(w[t]) for t in top]))
            f.write(struct.pack("<I", len(tris)))
            for t in tris:
                f.write(struct.pack("<3H" if len(out_v) < 65536 else "<3I", *t))
            ex = extra or {}
            f.write(struct.pack("<H", len(ex)))
            for k, v in ex.items():
                s(k); f.write(struct.pack("<3f", v[0], v[2], v[1]))
        return len(out_v), len(tris)


class TexelInfo:
    """Helpers for coat rules: which part a texel is on and where along it."""

    def __init__(self, model, P, N, PART):
        self.m = model; self.P = P; self.N = N; self.PART = PART
        self._t = {}

    def is_part(self, *names):
        idx = [self.m.part_names.index(n) for n in names if n in self.m.part_names]
        return np.isin(self.PART, idx)

    def along(self, loft_name):
        """Arc fraction along the named loft for every texel (left-side texels)."""
        if loft_name in self._t:
            return self._t[loft_name]
        l = next(L for L in self.m.parts + self.m.loose if L.name == loft_name)
        path = l.path()
        t = np.array([polyline_t(path, Vector(p))[0] for p in self.P], np.float32)
        self._t[loft_name] = t
        return t

    def dist(self, point):
        return np.linalg.norm(self.P - np.array(point[:]), axis=1)

    def flow(self):
        """Fur direction per texel: the tangent of the centre line of its part at the nearest point (unit vectors)."""
        m = self.m
        F = np.zeros((len(self.P), 3), np.float64); F[:, 1] = -1.0
        insts = getattr(m, "insts", None)
        ti = getattr(m, "texel_inst", None)
        if insts is None or ti is None:
            return F
        body = None; z_lo = z_hi = 0.0
        tr = next((l for l in m.parts if l.name == "trunk"), None)
        if tr is not None:
            belly = min(r.c.z - r.dn for r in tr.rings[1:-1]); top = max(r.c.z + r.up for r in tr.rings)
            z_lo = belly - 0.05 * (top - belly); z_hi = belly + 0.3 * (top - belly)
            body = np.array([0.0, -m.facing, -0.4]); body /= np.linalg.norm(body)
        for k, it in enumerate(insts):
            sel = np.nonzero(ti == k)[0]
            if not len(sel):
                continue
            l = it["loft"]
            if l.name == "trunk" and body is not None:
                F[sel] = body; continue
            if l.flow is not None:
                d = np.array(l.flow[:], np.float64); F[sel] = d / np.linalg.norm(d); continue
            path = l.path(it["mirror"])
            d = np.array((path[-1] - path[0])[:], np.float64)
            d /= max(np.linalg.norm(d), 1e-9)
            if d[1] * m.facing > 0:
                d = -d                                                  # hair lies towards the tail ...
            d[2] -= 0.4                                                 # ... and hangs down the sides
            d /= np.linalg.norm(d)
            F[sel] = d
            if l.side == 'L' and body is not None and len(l.chain) > 2:
                # limbs: above the belly line the strands follow the body, so shoulders and haunches show no patch
                k = smooth(z_lo, z_hi, self.P[sel, 2])[:, None]
                v = d[None] * (1 - k) + body[None] * k
                F[sel] = v / np.maximum(np.linalg.norm(v, axis=1, keepdims=True), 1e-9)
        return F

    def fur_mask(self):
        bald = list(self.m.bald) + [l.group for l in self.m.loose]            # ears keep their fur
        return 1.0 - self.is_part(*bald).astype(np.float32)


def smooth(e0, e1, x):
    d = np.asarray(e1, np.float32) - np.asarray(e0, np.float32)
    d = np.where(np.abs(d) < 1e-9, 1e-9, d)
    t = np.clip((np.asarray(x, np.float32) - e0) / d, 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    a = np.asarray(a, np.float32); b = np.asarray(b, np.float32)
    t = np.asarray(t, np.float32)
    if t.ndim == 1:
        t = t[:, None]
    return a * (1 - t) + b * t


def srgb(r, g, b):
    """Colour given as 0..255 sRGB (what you see) -> the value stored in the texture (also sRGB): just 0..1."""
    return np.array([r / 255.0, g / 255.0, b / 255.0], np.float32)
