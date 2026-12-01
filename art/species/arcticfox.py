"""Arctic fox (Vulpes lagopus, winter coat) on the vanilla wolf rig: the red fox model made compact - thicker body
and legs under dense fur, short muzzle, small rounded ears, very bushy tail; all white with a black nose."""
from . import fox as _fox
from wf.model import *

VANILLA = _fox.VANILLA
SHADE = 36.0


def make(S):
    m = _fox.make(S)
    H = m.head_frame
    for l in m.parts + m.loose:
        k = {"trunk": 1.22, "hind": 1.42, "front": 1.4, "tail": 1.25}.get(l.name)
        if k:
            for i, r in enumerate(l.rings):
                if l.name in ("hind", "front") and i >= len(l.rings) - 2:
                    k2 = 1.25
                else:
                    k2 = k
                r.w *= k2; r.up *= k2; r.dn *= k2
        if l.name in ("head", "eye", "ear"):
            # short muzzle: everything in front of the cheeks moves back
            for r in l.rings:
                f = (r.c - H.o).dot(H.f)
                if f > 0.18:
                    r.c = r.c - H.f * (f - 0.18) * 0.3
                if l.name == "head":
                    r.w *= 1.18; r.up *= 1.12; r.dn *= 1.1
        if l.name == "ear":
            eb = H.at(0.03, 0.08, -0.09); et = H.at(0.0, 0.245, -0.128)
            d = et - eb
            l.rings = [
                Ring(eb, 0.05, pts=[(-0.06, 0), (0, -0.04), (0.06, 0), (0, 0.022)]),
                Ring(eb + d * 0.45, 0.05, pts=[(-0.062, 0), (0, -0.036), (0.062, 0), (0, -0.002)]),
                Ring(eb + d * 0.8, 0.04, pts=[(-0.046, 0), (0, -0.028), (0.046, 0), (0, -0.004)]),
                Ring(et, 0.015, pts=[(-0.02, 0), (0, -0.014), (0.02, 0), (0, -0.002)]),
            ]
    m.extra["nose"] = H.at(0.35, -0.03)
    m.fur = 0.2
    return m


WHITE = srgb(182, 180, 174); SHADE_C = srgb(140, 142, 148); NOSE = srgb(22, 20, 20); EYE = srgb(92, 60, 26)


def head_rim(info, m):
    return info.is_part("head") * smooth(0.024, 0.017, info.dist(m.eye + getattr(m.eye_loft, "shift", V())))


def coat(P, N, part, info):
    m = info.m
    Hf = m.head_frame
    z = P[:, 2]
    col = np.tile(WHITE, (len(P), 1))
    col = mix(col, SHADE_C, smooth(0.2, -0.6, N[:, 2]) * 0.35)
    col = mix(col, NOSE, head_rim(info, m) * 0.8)
    head = info.is_part("head")
    f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
    col = mix(col, NOSE, head * smooth(0.335, 0.348, f))
    ear = info.is_part("ear")
    col = mix(col, SHADE_C * 0.8, ear * smooth(0.2, 0.6, N @ np.array(Hf.f[:])) * 0.7)
    eye = info.is_part("eye")
    col = mix(col, EYE, eye * 1.0)
    col = mix(col, NOSE, eye * (info.dist(m.eye - Hf.f * 0.006 + V(-0.012, 0.007, 0.002)) < 0.006))
    return col


def fur(P, N, part, info):
    return _fox.fur(P, N, part, info, k=1.25)


FUR_SPACING = 0.45
