"""Debug helper: prints the top line of the dense parts of a species around the withers.
blender --background --factory-startup --python probe.py -- Fox 0.1 0.7"""
import sys, os, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from wf.common import *
from wf.model import *

argv = sys.argv[sys.argv.index("--") + 1:]
name = argv[0]; y0 = float(argv[1]); y1 = float(argv[2])
reset_scene()
mod = importlib.import_module("species." + name.lower())
S = Skel(os.path.join(ART, "skeletons", name + ".skeleton.json"))
m = mod.make(S)
for l in m.parts:
    if l.rings[0].pts is not None:
        continue
    d = l.dense(0.02, 32)
    rows = []
    fr = d.frames()
    for r, (T, A, B) in zip(d.rings, fr):
        pts = d.ring_points(r, A, B)
        top = max(pts, key=lambda p: p.z)
        if y0 <= r.c.y <= y1 or y0 <= top.y <= y1:
            rows.append("c(%.3f,%.3f) top(%.3f,%.3f) w%.3f T(%.2f,%.2f)" % (r.c.y, r.c.z, top.y, top.z, r.w, T.y, T.z))
    if rows:
        print("PART", l.name)
        for r in rows:
            print("   ", r)
