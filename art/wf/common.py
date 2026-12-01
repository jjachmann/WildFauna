"""Shared helpers for the WildFauna Blender pipeline (run inside Blender, headless).

Coordinates: Unity root space is left-handed (x right, y up, z forward); Blender is right-handed with z up.
We map Unity (x, y, z) -> Blender (x, z, y): right stays right, forward becomes +Y, up becomes +Z.
The map is a reflection, so triangle winding flips on the way in and out.
"""
import bpy, bmesh, os, math
import numpy as np
from mathutils import Vector, Matrix

ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
REF = os.path.normpath(os.path.join(ART, "..", "..", "WildFauna-ref"))
OUT = os.path.join(ART, "out")


def u2b(v):
    return (v[0], v[2], v[1])


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    return sc


def load_ref_obj(path, name=None, tex=None, closest=True):
    """Loads an OBJ written by the test harness (Unity root space) as a Blender mesh object."""
    vs, vts, vns, faces = [], [], [], []
    with open(path) as f:
        for line in f:
            p = line.split()
            if not p:
                continue
            if p[0] == 'v':
                vs.append((float(p[1]), float(p[2]), float(p[3])))
            elif p[0] == 'vt':
                vts.append((float(p[1]), float(p[2])))
            elif p[0] == 'vn':
                vns.append((float(p[1]), float(p[2]), float(p[3])))
            elif p[0] == 'f':
                idx = [int(q.split('/')[0]) - 1 for q in p[1:4]]
                faces.append((idx[0], idx[2], idx[1]))        # winding flips with the reflection
    v = np.array(vs, dtype=np.float64)
    if len(v) and np.abs(v).max() < 0.2:                      # baked from a 100x armature: stored 100x too small
        v *= 100.0
    me = bpy.data.meshes.new(name or os.path.basename(path))
    me.from_pydata([u2b(p) for p in v], [], faces)
    if vts:
        uv = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            for li in poly.loop_indices:
                uv.data[li].uv = vts[me.loops[li].vertex_index]
    for p in me.polygons:
        p.use_smooth = True
    if vns and len(vns) == len(vs):
        me.normals_split_custom_set_from_vertices([Vector(u2b(n)).normalized() for n in vns])
    me.update()
    ob = bpy.data.objects.new(me.name, me)
    bpy.context.scene.collection.objects.link(ob)
    if tex:
        ob.data.materials.append(image_material(os.path.basename(tex), tex, closest))
    return ob


def image_material(name, path=None, closest=True, color=(0.5, 0.5, 0.5), image=None, alpha_clip=False):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    bsdf.inputs["Roughness"].default_value = 0.85
    for nm in ("Specular IOR Level", "Specular"):
        if nm in bsdf.inputs:
            bsdf.inputs[nm].default_value = 0.1
    if path or image:
        img = image or bpy.data.images.load(path)
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = img
        tn.interpolation = 'Closest' if closest else 'Linear'
        nt.links.new(tn.outputs["Color"], bsdf.inputs["Base Color"])
        if alpha_clip:
            nt.links.new(tn.outputs["Alpha"], bsdf.inputs["Alpha"])
    else:
        bsdf.inputs["Base Color"].default_value = (*color, 1.0)
    return mat


# ---------------------------------------------------------------- studio & rendering

def studio(sc, engine="CYCLES", samples=48, res=(960, 600)):
    if engine == "CYCLES":
        try:
            bpy.ops.preferences.addon_enable(module="cycles")
        except Exception:
            pass
        sc.render.engine = 'CYCLES'
        try:
            cp = bpy.context.preferences.addons["cycles"].preferences
            cp.compute_device_type = 'OPTIX'
            cp.get_devices()
            for d in cp.devices:
                d.use = d.type == 'OPTIX'
            sc.cycles.device = 'GPU'
        except Exception as e:
            print("GPU setup failed, CPU:", e)
        sc.cycles.samples = samples
        sc.cycles.use_denoising = True
    else:
        sc.render.engine = engine
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.film_transparent = False
    sc.view_settings.view_transform = 'Standard'
    world = bpy.data.worlds.new("W")
    world.use_nodes = True
    bg = world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = (0.42, 0.50, 0.58, 1.0)
    bg.inputs[1].default_value = 0.55
    sc.world = world
    sun = bpy.data.lights.new("Sun", 'SUN')
    sun.energy = 3.2
    sun.angle = math.radians(3)
    so = bpy.data.objects.new("Sun", sun)
    so.rotation_euler = (math.radians(52), 0, math.radians(-35))
    sc.collection.objects.link(so)
    # ground
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, 0))
    g = bpy.context.active_object
    g.name = "Ground"
    g.data.materials.append(image_material("ground", color=(0.16, 0.2, 0.13)))
    cam = bpy.data.cameras.new("Cam")
    co = bpy.data.objects.new("Cam", cam)
    sc.collection.objects.link(co)
    sc.camera = co
    return co


def bounds(objs):
    mn = Vector((1e9, 1e9, 1e9)); mx = Vector((-1e9, -1e9, -1e9))
    for ob in objs:
        for c in ob.bound_box:
            w = ob.matrix_world @ Vector(c)
            mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
    return mn, mx


def aim(cam, frm, at, lens=85):
    cam.data.lens = lens
    cam.location = frm
    d = Vector(at) - Vector(frm)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()


VIEWS = {
    "side": (Vector((1, 0, 0.08)), 1.0),
    "front34": (Vector((0.62, 0.75, 0.22)), 1.0),
    "front": (Vector((0, 1, 0.1)), 0.8),
    "rear34": (Vector((-0.6, -0.65, 0.5)), 1.0),
    "top": (Vector((0, 0.001, 1)), 1.0),
}


def render_views(sc, cam, objs, path, views=("side", "front34", "rear34", "front"), lens=85, margin=1.15, cols=2):
    """Renders the views and writes one contact sheet PNG."""
    mn, mx = bounds(objs)
    c = (mn + mx) * 0.5
    size = mx - mn
    r = max(size.y, size.z * 1.5, size.x * 1.5) * 0.5 * margin
    dist = r / math.tan(math.atan(36 / 2 / lens))
    tiles = []
    for v in views:
        d, k = VIEWS[v]
        aim(cam, c + d.normalized() * dist * k, c, lens)
        tmp = os.path.join(OUT, "_tmp_%s.png" % v)
        sc.render.filepath = tmp
        bpy.ops.render.render(write_still=True)
        tiles.append(load_pixels(tmp))
    save_sheet(tiles, path, cols)


def load_pixels(path):
    img = bpy.data.images.load(path)
    w, h = img.size
    a = np.empty(w * h * 4, dtype=np.float32)
    img.pixels.foreach_get(a)
    a = a.reshape(h, w, 4)
    bpy.data.images.remove(img)
    return a


def save_pixels(a, path):
    h, w = a.shape[:2]
    img = bpy.data.images.new("out", w, h, alpha=True)
    if a.shape[2] == 3:
        a = np.concatenate([a, np.ones((h, w, 1), np.float32)], axis=2)
    img.pixels.foreach_set(np.ascontiguousarray(a, dtype=np.float32).ravel())
    img.filepath_raw = path
    img.file_format = 'PNG' if path.lower().endswith(".png") else 'JPEG'
    img.save()
    bpy.data.images.remove(img)


def save_sheet(tiles, path, cols=2):
    h, w = tiles[0].shape[:2]
    rows = (len(tiles) + cols - 1) // cols
    sheet = np.zeros((rows * h, cols * w, 4), np.float32)
    sheet[..., 3] = 1
    for i, t in enumerate(tiles):
        r, c = divmod(i, cols)
        y0 = (rows - 1 - r) * h                      # image origin is bottom-left
        sheet[y0:y0 + h, c * w:(c + 1) * w] = t
    save_pixels(sheet, path)
