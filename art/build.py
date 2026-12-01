"""Builds species models:  blender --background --factory-startup --python build.py -- Reindeer [Fox ...] [--fast] [--export]

For each species: geometry (species/<name>.py), UVs, skin weights, painted texture, a contact sheet in out/
(four views + a side-by-side with the vanilla animal of the same rig) and, with --export, the asset for the mod.
"""
import sys, os, importlib, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from wf.common import *
from wf.model import *

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
names = [a for a in argv if not a.startswith("--")]
FAST = "--fast" in argv
EXPORT = "--export" in argv
NOTEX = "--notex" in argv
LOW = "--low" in argv              # the faceted low-poly build (first generation)
NOFUR = "--nofur" in argv          # without fur tufts
ASSETS = os.path.normpath(os.path.join(ART, "..", "assets"))

for name in names:
    t0 = time.time()
    sc = reset_scene()
    mod = importlib.import_module("species." + name.lower())
    S = Skel(os.path.join(ART, "skeletons", name + ".skeleton.json"))
    m = mod.make(S)
    m.facing = float(getattr(mod, "FACING", 1.0))
    if LOW:
        m.build()
    else:
        m.tex_size = getattr(mod, "TEX", 512)
        m.ao_rays = 8 if FAST else 16
        m.fur_strip = 0.125 if (hasattr(mod, "fur") and not NOFUR) else 0.0
        tris = getattr(mod, "TRIS", 12000)
        if m.fur_strip > 0:
            tris = int(tris * 0.78)             # the tufts take over part of the triangle budget
        m.build_hi(tris=tris, voxel=getattr(mod, "VOXEL", None))
        print("BUILT %s (%.1fs)" % (name, time.time() - t0))
    m.unwrap()
    m.mirror()
    m.shade(getattr(mod, "SHADE", 38.0))
    m.weights(smooth_iters=3 if LOW else 10, extra=getattr(mod, "weights_extra", None))
    me = m.obj.data
    print("MODEL %s: %d verts, %d tris, bones %d  (%.1fs)" % (name, len(me.vertices), len(me.polygons), len(m.bones), time.time() - t0))
    tex_path = os.path.join(OUT, name + "_M.png")
    if NOTEX:
        m.obj.data.materials.clear()
        m.obj.data.materials.append(image_material("clay", color=(0.55, 0.5, 0.45)))
        for p in me.polygons:
            p.material_index = 0
    else:
        m.paint(mod.coat, tex_path)
        extra_tex = []
        for sfx, fn in (("F", "coat_f"), ("Y", "coat_y")):         # own coats for females / young where a species has them
            if hasattr(mod, fn):
                pth = os.path.join(OUT, "%s_%s.png" % (name, sfx))
                m.paint_variant(getattr(mod, fn), pth)
                extra_tex.append((sfx, pth))
        if m.fur_strip > 0:
            nc = m.add_fur(mod.fur, tex_path, lift=getattr(mod, "FUR_LIFT", 14.0), spacing=getattr(mod, "FUR_SPACING", 0.8),
                           segments=getattr(mod, "FUR_SEGMENTS", 1))
            m.extra = dict(getattr(m, "extra", None) or {}); m.extra["furcards"] = V(1, 0, 0)
            print("FUR %s: %d tufts, %d tris in all" % (name, nc, len(m.obj.data.polygons)))
        mat = image_material(name + "_coat", tex_path, True, alpha_clip=m.fur_strip > 0)
        m.obj.data.materials.clear()
        m.obj.data.materials.append(mat)
        for p in me.polygons:
            p.material_index = 0
        print("PAINTED %s (%.1fs)" % (name, time.time() - t0))
    if EXPORT:
        os.makedirs(ASSETS, exist_ok=True)
        nv, nt = m.export(os.path.join(ASSETS, name + ".wfa"), getattr(m, "extra", None))
        import shutil
        shutil.copyfile(tex_path, os.path.join(ASSETS, name + "_M.png"))
        for sfx, pth in (extra_tex if not NOTEX else []):
            shutil.copyfile(pth, os.path.join(ASSETS, "%s_%s.png" % (name, sfx)))
        print("EXPORTED %s: %d split verts, %d tris" % (name, nv, nt))
    # ---- renders: the model at its in-game scale, then next to the vanilla animal
    scale = S.scale[0]
    m.obj.scale = (scale, scale, scale)
    if m.facing < 0:
        m.obj.rotation_euler = (0, 0, math.pi)       # show it like the others: head towards +y
    cam = studio(sc, samples=24 if FAST else 48, res=(800, 500))
    bpy.context.view_layer.update()
    tiles = []
    mn, mx = bounds([m.obj])
    c = (mn + mx) * 0.5; size = mx - mn
    r = max(size.y, size.z * 1.5, size.x * 1.5) * 0.5 * 1.12
    dist = r / math.tan(math.atan(36 / 2 / 85))
    for v in ("side", "front34", "rear34", "front"):
        d, k = VIEWS[v]
        aim(cam, c + d.normalized() * dist * k, c)
        sc.render.filepath = os.path.join(OUT, "_tmp.png")
        bpy.ops.render.render(write_still=True)
        tiles.append(load_pixels(sc.render.filepath))
    # head close-up
    hp = S["Head"] * scale
    if m.facing < 0:
        hp = Vector((-hp.x, -hp.y, hp.z))
    aim(cam, hp + Vector((0.75, 0.95, 0.25)).normalized() * dist * 0.42, hp + Vector((0, 0.12 * scale, 0)))
    bpy.ops.render.render(write_still=True)
    tiles.append(load_pixels(sc.render.filepath))
    # side by side with the vanilla animal
    vname, vparts = mod.VANILLA
    vobjs = []
    for p in vparts:
        t = os.path.join(REF, "vanilla", "ref_%s_m0_MainTex.png" % p)
        if not os.path.exists(t):
            t = os.path.join(REF, "vanilla", "ref_%s_m0_MainTex.png" % vparts[0])
        vo = load_ref_obj(os.path.join(REF, "vanilla", "ref_%s.obj" % p), p, t)
        if m.facing < 0:
            vo.rotation_euler = (0, 0, math.pi)
        vobjs.append(vo)
    bpy.context.view_layer.update()
    vmn, vmx = bounds(vobjs)
    shift = mn.y - vmx.y - 0.25
    for vo in vobjs:
        vo.location.y = shift
    bpy.context.view_layer.update()
    amn, amx = bounds([m.obj] + vobjs)
    c2 = (amn + amx) * 0.5; s2 = amx - amn
    r2 = max(s2.y * 0.5 * 800 / 500 * 0.66, s2.z) * 0.62
    aim(cam, c2 + Vector((1, 0, 0.06)).normalized() * (r2 / math.tan(math.atan(36 / 2 / 85))), c2)
    bpy.ops.render.render(write_still=True)
    tiles.append(load_pixels(sc.render.filepath))
    save_sheet(tiles, os.path.join(OUT, name + ".png"), cols=3)
    print("RENDERED %s (%.1fs)" % (name, time.time() - t0))
