"""European rabbit and red squirrel on the vanilla hare rig.

The hare rig rests facing backwards (head at -y; the animation turns it), so everything here is modelled towards -y
(FACING = -1) and our x < 0 half is the animal's right side (".r" bones).

Rabbit (Oryctolagus cuniculus; photos rabbit 04, 07, 08, 09): rounded, hunched body with big haunches, short
forelegs, round head with a blunt nose and large dark eyes, upright ears about as long as the head, long hind feet
flat on the ground, white fluffy scut. Grey-brown agouti coat, rusty nape, pale belly and eye ring.

Red squirrel (Sciurus vulgaris; photos squirrel): slim body, round head with a short pointed muzzle and big eyes,
small ears with long tufts, long hind feet, and the bushy tail as long as the body - carried upright behind the back
at rest (own tail bones, lowered by the mod when it runs). Chestnut red with a sharply set off cream belly.
"""
from wf.model import *

VANILLA = ("Hare", ["Hare_0"])
FACING = -1


def sb(y, top, bot, w, **kw):
    return sec(y, top, bot, w, n=-Y, **kw)


def make_hare(S, squirrel=False):
    m = Model(S)
    m.facing = -1.0
    T = m.add
    head = S["Head"]
    if not squirrel:
        trunk = [
            sb(0.53, 0.33, 0.17, 0.05),
            sb(0.47, 0.46, 0.09, 0.14),
            sb(0.36, 0.58, 0.05, 0.19, wide=0.4),
            sb(0.22, 0.675, 0.06, 0.20, wide=0.42),
            sb(0.08, 0.715, 0.12, 0.185, wide=0.45),
            sb(-0.04, 0.72, 0.22, 0.16),
            Ring(V(0, -0.13, 0.56), 0.125, 0.14, 0.17),
            Ring(V(0, head.y + 0.015, head.z - 0.03), 0.10, 0.10, 0.11),
        ]
    else:
        trunk = [
            sb(0.50, 0.34, 0.20, 0.04),
            sb(0.45, 0.44, 0.12, 0.11),
            sb(0.36, 0.54, 0.08, 0.145, wide=0.4),
            sb(0.22, 0.64, 0.10, 0.155, wide=0.42),
            sb(0.08, 0.69, 0.16, 0.145, wide=0.45),
            sb(-0.04, 0.70, 0.25, 0.125),
            Ring(V(0, -0.13, 0.57), 0.10, 0.115, 0.14),
            Ring(V(0, head.y + 0.015, head.z - 0.03), 0.085, 0.09, 0.095),
        ]
    T(Loft("trunk", trunk, sides=10, chain=["Hips", "Spine", "Spine1", "Spine2", "Neck", "Head"], blend=0.06))
    H = Frame(head, -8.0, facing=-1.0)
    m.head_frame = H
    if not squirrel:
        L = 0.215
        rings = [
            H.ring(-0.07, 0.055, 0.06, 0.06),
            H.ring(0.02, 0.088, 0.09, 0.085, u=0.005),
            H.ring(0.09, 0.092, 0.088, 0.085, sq=2.1),
            H.ring(0.15, 0.072, 0.066, 0.072, u=-0.012),
            H.ring(0.20, 0.05, 0.044, 0.052, u=-0.022),
        ]
    else:
        L = 0.21
        rings = [
            H.ring(-0.07, 0.055, 0.06, 0.06),
            H.ring(0.02, 0.09, 0.098, 0.088, u=0.005),
            H.ring(0.09, 0.094, 0.094, 0.084),
            H.ring(0.15, 0.064, 0.06, 0.064, u=-0.014),
            H.ring(0.195, 0.036, 0.032, 0.04, u=-0.026),
        ]
    m.head_len = L
    T(Loft("head", rings, sides=8, ref=H.u, chain=["Head"], blend=0.04))
    m.nose = H.at(L, -0.024)
    # ---- hind leg: big haunch, shank folded back to the heel, long foot flat on the ground
    k = 0.85 if squirrel else 1.0
    T(Loft("haunch", [
        Ring(V(-0.10 * k, 0.36, 0.27), 0.085 * k, 0.13 * k, 0.13 * k),
        Ring(V(-0.14 * k, 0.22, 0.24), 0.09 * k, 0.135 * k, 0.135 * k),
        Ring(V(-0.155 * k, 0.09, 0.20), 0.07 * k, 0.10 * k, 0.10 * k),
    ], sides=8, side='L', chain=["BackUpperLeg.r", "BackLowerLeg.r"], group="hind", blend=0.05))
    T(Loft("shank", [
        Ring(V(-0.15 * k, 0.10, 0.19), 0.05 * k, 0.055, 0.055),
        Ring(V(-0.125 * k, 0.18, 0.12), 0.042 * k, 0.045, 0.045),
        Ring(V(-0.10 * k, 0.25, 0.055), 0.04 * k, 0.042, 0.042),
    ], sides=6, side='L', chain=["BackLowerLeg.r", "BackFoot.r"], group="hind", blend=0.03))
    fl = 1.0 if not squirrel else 0.85
    T(Loft("hindfoot", [
        Ring(V(-0.10 * k, 0.26, 0.045), 0.04, 0.04, 0.04),
        Ring(V(-0.115 * k, 0.26 - 0.11 * fl, 0.034), 0.042, 0.034, 0.03),
        Ring(V(-0.135 * k, 0.26 - 0.22 * fl, 0.027), 0.044, 0.027, 0.025),
    ], sides=6, side='L', chain=["BackFoot.r", "BackToe.r"], group="hind", blend=0.02))
    # ---- foreleg
    f0 = 1.0 if not squirrel else 0.8
    ff = S["FrontFoot.r"] if "FrontFoot.r" in S else V(-0.085, -0.21, 0.024)
    T(Loft("front", [
        Ring(V(-0.10 * k, -0.02, 0.50), 0.06 * f0, 0.07 * f0, 0.07 * f0),
        Ring(V(-0.155 * k, 0.03, 0.36), 0.05 * f0, 0.055 * f0, 0.055 * f0),
        Ring(V(-0.13 * k, -0.09, 0.19), 0.034 * f0, 0.036 * f0, 0.036 * f0),
        Ring(V(-0.098, ff.y + 0.02, 0.06), 0.03 * f0, 0.03 * f0, 0.03 * f0),
        Ring(V(-0.09, ff.y - 0.03, 0.024), 0.034 * f0, 0.03 * f0, 0.022),
    ], sides=6, side='L', chain=["FrontUpperLeg.r", "FrontLowerLeg.r", "FrontFoot.r"], blend=0.03))
    # ---- tail
    if not squirrel:
        T(Loft("tail", [
            Ring(V(0, 0.49, 0.22), 0.05, 0.05, 0.05),
            Ring(V(0, 0.56, 0.27), 0.058, 0.058, 0.058),
            Ring(V(0, 0.595, 0.32), 0.03, 0.03, 0.03),
        ], sides=6, chain=["Tail"], blend=0.03))
    else:
        pts = [V(0, 0.47, 0.22), V(0, 0.60, 0.38), V(0, 0.665, 0.62), V(0, 0.63, 0.88), V(0, 0.49, 1.05)]
        par = "Hips"
        for i in range(4):
            m.own_bones.append(("WF_BoneTail%d" % i, par, pts[i], pts[i + 1]))
            par = "WF_BoneTail%d" % i
        T(Loft("tail", [
            Ring(V(0, 0.46, 0.20), 0.05, 0.05, 0.05),
            Ring(V(0, 0.555, 0.31), 0.085, 0.085, 0.085),
            Ring(V(0, 0.635, 0.48), 0.12, 0.12, 0.12),
            Ring(V(0, 0.672, 0.68), 0.14, 0.135, 0.135),
            Ring(V(0, 0.64, 0.87), 0.14, 0.13, 0.13),
            Ring(V(0, 0.545, 1.01), 0.11, 0.105, 0.105),
            Ring(V(0, 0.44, 1.07), 0.045, 0.045, 0.045),
        ], sides=8, ref=X, chain=["WF_BoneTail0", "WF_BoneTail1", "WF_BoneTail2", "WF_BoneTail3"], blend=0.02))
    # ---- ears
    if not squirrel:
        eb = V(-0.045, head.y - 0.03, head.z + 0.10); et = eb + V(-0.05, 0.09, 0.21)
        ew = 0.042
    else:
        eb = V(-0.055, head.y - 0.015, head.z + 0.095); et = eb + V(-0.02, 0.03, 0.12)      # short ear + its tuft
        ew = 0.032
    d = et - eb
    T(Loft("ear", [
        Ring(eb - d * 0.12, ew, pts=[(-ew * 0.6, 0), (0, -ew * 0.5), (ew * 0.6, 0), (0, ew * 0.3)]),
        Ring(eb + d * 0.35, ew, pts=[(-ew, 0), (0, -ew * 0.6), (ew, 0), (0, -ew * 0.1)]),
        Ring(eb + d * (0.72 if not squirrel else 0.55), ew, pts=[(-ew * 0.85, 0), (0, -ew * 0.45), (ew * 0.85, 0), (0, -ew * 0.08)]),
        Ring(et, 0.006, pts=[(-ew * 0.25, 0), (0, -ew * 0.18), (ew * 0.25, 0), (0, 0.001)]),
    ], sides=4, ref=V(-0.75, -0.6, 0).normalized(), side='L', chain=["Ear.r", "ear1.r"]))
    # ---- eyes: big, on the sides of the head
    r = 0.022 if not squirrel else 0.025
    ey = H.at(0.085, 0.03, -0.09)
    m.eye = ey; m.eye_r = r
    out = V(-1, -0.2, 0.12).normalized()
    m.eye_loft = m.add_loose(Loft("eye", [
        Ring(ey, r, r * 0.9, r * 0.9, n=out), Ring(ey + out * r * 0.45, r * 0.8, r * 0.72, r * 0.72, n=out), Ring(ey + out * r * 0.65, r * 0.25, r * 0.22, r * 0.22, n=out),
    ], sides=8, side='L', chain=["Head"], cap0=False, dome=0.0))
    m.extra = {"antler": H.at(0.03, 0.1), "trophy": V(0, head.y + 0.11, head.z - 0.10), "nose": m.nose}
    return m


EYE = srgb(14, 11, 10)


def hare_coat(squirrel=False):
    if not squirrel:
        BODY = srgb(139, 120, 98); BACK = srgb(112, 96, 78); BELLY = srgb(214, 206, 192); RUST = srgb(164, 112, 70)
        FOOT = srgb(176, 150, 118); NOSE = srgb(122, 92, 82); INNER = srgb(182, 146, 126); TAILTOP = srgb(60, 50, 42)
    else:
        BODY = srgb(176, 84, 40); BACK = srgb(146, 64, 30); BELLY = srgb(226, 216, 198); RUST = BODY
        FOOT = srgb(168, 84, 42); NOSE = srgb(60, 34, 26); INNER = srgb(196, 150, 120); TAILTOP = srgb(124, 52, 26)

    def coat(P, N, part, info):
        m = info.m
        Hf = m.head_frame; L = m.head_len
        x, y, z = P[:, 0], P[:, 1], P[:, 2]
        nz = N[:, 2]
        col = np.tile(BODY, (len(P), 1))
        trunk = info.is_part("trunk"); hind = info.is_part("hind"); front = info.is_part("front")
        body = trunk + hind + front
        col = mix(col, BACK, trunk * smooth(0.5, 0.68, z) * 0.6)
        if squirrel:
            # cream underside, sharply set off: belly, chest, throat, insides of the legs
            under = smooth(0.1, -0.25, nz) * smooth(0.02, 0.1, -y + 0.5) + smooth(-0.02, -0.14, y) * smooth(0.55, 0.42, z)
            col = mix(col, BELLY, trunk * np.clip(under, 0, 1))
            col = mix(col, BELLY, front * smooth(-0.3, 0.3, N[:, 0]) * 0.7)
        else:
            col = mix(col, BELLY, trunk * smooth(0.0, -0.45, nz) * 0.9)
            col = mix(col, BELLY, trunk * smooth(-0.04, -0.14, y) * smooth(0.5, 0.38, z) * 0.6)
            col = mix(col, RUST, trunk * smooth(-0.02, -0.14, y) * smooth(0.6, 0.7, z) * 0.7)       # rusty nape
        col = mix(col, FOOT, (hind + front) * smooth(0.12, 0.05, z) * 0.8)
        tail = info.is_part("tail")
        if squirrel:
            col = mix(col, TAILTOP, tail * 0.55)
        else:
            col = mix(col, srgb(232, 228, 220), tail * 1.0)
            col = mix(col, TAILTOP, tail * smooth(0.2, 0.7, nz) * 0.9)
        head = info.is_part("head")
        f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
        u = (P - np.array(Hf.o[:])) @ np.array(Hf.u[:])
        col = mix(col, BELLY, head * smooth(-0.02, -0.06, u) * smooth(0.0, 0.08, f) * (0.9 if squirrel else 0.7))        # chin and throat
        col = mix(col, BELLY, head * smooth(m.eye_r * 2.3, m.eye_r * 1.2, info.dist(m.eye + getattr(m.eye_loft, "shift", V()))) * 0.55)   # eye ring
        col = mix(col, NOSE, head * smooth(0.028, 0.014, np.linalg.norm(P - np.array(Hf.at(L + 0.005, -0.012)[:]), axis=1)))
        ear = info.is_part("ear")
        out = N @ np.array([-0.75, -0.6, 0.0])
        col = mix(col, BACK if not squirrel else TAILTOP, ear * 0.6)
        col = mix(col, INNER, ear * smooth(0.15, 0.6, out) * (0.85 if not squirrel else 0.5))
        col = mix(col, TAILTOP, ear * smooth(0.82, 0.95, info.along("ear")) * (0.5 if not squirrel else 0.9))
        eye = info.is_part("eye")
        col = mix(col, EYE, eye * 1.0)
        col = mix(col, srgb(200, 200, 195), eye * (N[:, 2] > 0.45) * (N[:, 1] < -0.2) * 0.9)
        return col
    return coat


def hare_fur(squirrel=False):
    def fur(P, N, part, info):
        trunk = info.is_part("trunk")
        L = np.zeros(len(P))
        if squirrel:
            L = np.where(trunk, 0.035, L)
            L = np.where(info.is_part("tail"), 0.115, L)
        else:
            L = np.where(trunk, 0.045, L)
            L = np.where(info.is_part("hind") & (P[:, 2] > 0.12), 0.04, L)
            L = np.where(info.is_part("tail"), 0.04, L)
        return L
    return fur
