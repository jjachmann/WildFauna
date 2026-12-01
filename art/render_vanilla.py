"""Benchmark renders of the vanilla animals (reference dumps, see tools/TestHarness -Mode ref)."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from wf.common import *

which = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["Wolf", "Deer", "Boar", "Bjorn", "Hare"]
parts = {"Wolf": ["Wolf_0"], "Deer": ["Deer_0"], "Boar": ["Boar_5", "Boar_2"],
         "Bjorn": ["Bjorn_0", "Bjorn_1", "Bjorn_2", "Bjorn_3", "Bjorn_4"], "Hare": ["Hare_0"]}
tex = {"Boar_2": "Boar_5"}
for n in which:
    sc = reset_scene()
    cam = studio(sc)
    objs = []
    for p in parts[n]:
        t = os.path.join(REF, "vanilla", "ref_%s_m0_MainTex.png" % tex.get(p, p))
        if not os.path.exists(t):
            t = os.path.join(REF, "vanilla", "ref_%s_m0_MainTex.png" % parts[n][0])
        objs.append(load_ref_obj(os.path.join(REF, "vanilla", "ref_%s.obj" % p), p, t))
    render_views(sc, cam, objs, os.path.join(OUT, "vanilla_%s.png" % n))
    print("RENDERED", n)
