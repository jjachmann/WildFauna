"""Measures a vanilla reference animal (plain Python, no Blender): cross-sections of trunk and legs.
Usage: py -3 measure.py Deer_0 [stations]
Prints, in Blender coordinates (x right, y forward, z up): trunk slices along y and leg slices along z."""
import sys, os

REF = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "WildFauna-ref", "vanilla"))
name = sys.argv[1]
vs = []
for line in open(os.path.join(REF, "ref_%s.obj" % name)):
    p = line.split()
    if p and p[0] == 'v':
        vs.append((float(p[1]), float(p[3]), float(p[2])))        # Unity (x,y,z) -> (x, z, y)
bones = []; dom = []
wp = os.path.join(REF, "ref_%s.weights.txt" % name)
if os.path.exists(wp):
    lines = open(wp).read().splitlines()
    bones = lines[0].split("|")
    for l in lines[1:]:
        q = l.split()
        dom.append(bones[int(q[0])])
else:
    dom = [""] * len(vs)


def is_leg(b):
    b = b.lower()
    return any(k in b for k in ("thigh", "calf", "horselink", "foot", "toe", "upperarm", "forearm", "hand", "finger", "clavicle", "leg", "shoulder", "pelvis."))


trunk = [v for v, b in zip(vs, dom) if not is_leg(b)]
ys = [v[1] for v in trunk]
n = int(sys.argv[2]) if len(sys.argv) > 2 else 16
y0, y1 = min(ys), max(ys)
print("trunk (non-leg vertices): y %.3f .. %.3f" % (y0, y1))
print("   y      halfW   top     bottom  n")
for i in range(n + 1):
    y = y0 + (y1 - y0) * i / n
    win = (y1 - y0) / n * 0.75
    s = [v for v in trunk if abs(v[1] - y) <= win]
    if not s:
        continue
    print(" %6.3f  %6.3f  %6.3f  %6.3f  %d" % (y, max(abs(v[0]) for v in s), max(v[2] for v in s), min(v[2] for v in s), len(s)))
for label, keys in (("front leg", ("upperarm", "forearm", "hand", "finger", "front")), ("hind leg", ("thigh", "calf", "horselink", "foot", "toe", "back"))):
    leg = [v for v, b in zip(vs, dom) if any(k in b.lower() for k in keys) and v[0] < 0]
    if not leg:
        continue
    zs = [v[2] for v in leg]
    print("%s (left): z %.3f .. %.3f" % (label, min(zs), max(zs)))
    print("   z      xmin    xmax    ymin    ymax   n")
    m = 10
    for i in range(m + 1):
        z = min(zs) + (max(zs) - min(zs)) * i / m
        win = (max(zs) - min(zs)) / m * 0.75
        s = [v for v in leg if abs(v[2] - z) <= win]
        if s:
            print(" %6.3f  %6.3f  %6.3f  %6.3f  %6.3f  %d" % (z, min(v[0] for v in s), max(v[0] for v in s), min(v[1] for v in s), max(v[1] for v in s), len(s)))
