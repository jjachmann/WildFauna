"""Red fox (Vulpes vulpes) on the vanilla wolf rig.

Reference (photos in WildFauna-ref/photos/fox, mainly 06, 07, 12, 17): slender, long-legged, narrow body with a
tucked waist, deep narrow chest, long bushy tail (about three quarters of the body length, nearly as thick as the
body) with a white tip, wedge-shaped head with a slim pointed muzzle and broad cheeks, large upright triangular ears.
Coat: orange-red, darker along the back, white throat/chest/belly and lower face, black stockings and ear backs.
"""
from wf.model import *

VANILLA = ("Wolf", ["Wolf_0"])
SHADE = 34.0


def make(S):
    m = Model(S)
    T = m.add
    T(Loft("trunk", [
        sec(-0.745, 0.90, 0.80, 0.04),
        sec(-0.69, 0.965, 0.67, 0.115),
        sec(-0.53, 0.998, 0.565, 0.178),
        sec(-0.30, 1.0, 0.56, 0.172, wide=0.55),
        sec(-0.05, 1.005, 0.525, 0.184, wide=0.5),
        sec(0.15, 1.02, 0.48, 0.194, wide=0.45),
        sec(0.30, 1.03, 0.50, 0.175, wide=0.5),
        Ring(V(0, 0.42, 0.89), 0.145, 0.155, 0.24),
        Ring(V(0, 0.54, 0.955), 0.13, 0.13, 0.175),
        Ring(V(0, 0.70, 1.005), 0.118, 0.115, 0.125),
    ], sides=10, chain=["Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Head"]))
    H = Frame(S["Head"], -9.0)
    m.head_frame = H
    T(Loft("head", [
        H.ring(-0.10, 0.06, 0.06, 0.06),
        H.ring(0.02, 0.118, 0.10, 0.10, u=0.01),
        H.ring(0.11, 0.138, 0.102, 0.10, u=0.01, sq=1.8, yw=-0.025),      # cheek ruff
        H.ring(0.20, 0.09, 0.084, 0.08),
        H.ring(0.265, 0.05, 0.048, 0.056, u=-0.018),
        H.ring(0.35, 0.04, 0.038, 0.044, u=-0.026),
        H.ring(0.40, 0.03, 0.03, 0.034, u=-0.03),
        H.ring(0.418, 0.018, 0.018, 0.02, u=-0.032),
    ], sides=8, ref=H.u, chain=["Head"]))
    hip, stifle, hock, paw = S["L Thigh"], S["L Calf"], S["L HorseLink"], S["L Foot"]
    T(Loft("hind", [
        Ring(hip + V(0.055, 0.03, 0.12), 0.055, 0.12, 0.12),
        Ring(hip + V(0.02, 0.02, -0.03), 0.075, 0.17, 0.135),
        Ring(hip.lerp(stifle, 0.55) + V(0.005, 0.035, 0), 0.068, 0.15, 0.12),
        Ring(stifle + V(0, -0.03, 0.02), 0.048, 0.085, 0.075),
        Ring(stifle.lerp(hock, 0.6), 0.038, 0.05, 0.055),
        Ring(hock, 0.032, 0.034, 0.05),
        Ring(hock.lerp(paw, 0.5), 0.028, 0.03, 0.033),
        Ring(paw + V(0, 0, -0.02), 0.031, 0.034, 0.037),
        Ring(V(paw.x, paw.y + 0.04, 0.045), 0.04, 0.07, 0.04),
        Ring(V(paw.x, paw.y + 0.05, 0.0), 0.042, 0.08, 0.04, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Thigh", "L Calf", "L HorseLink", "L Foot"]))
    sh, el, wr = S["L UpperArm"], S["L Forearm"], S["L Hand"]
    T(Loft("front", [
        Ring(sh + V(0.07, 0, -0.01), 0.05, 0.09, 0.09),
        Ring(sh + V(0.02, 0, -0.12), 0.075, 0.115, 0.125),
        Ring(sh.lerp(el, 0.7) + V(0.005, 0, 0), 0.066, 0.088, 0.112),
        Ring(el + V(0, 0, -0.02), 0.05, 0.058, 0.074),
        Ring(el.lerp(wr, 0.5), 0.034, 0.038, 0.04),
        Ring(wr + V(0, 0, 0.03), 0.03, 0.032, 0.032),
        Ring(wr + V(0, 0.01, -0.04), 0.033, 0.037, 0.033),
        Ring(V(wr.x, wr.y + 0.04, 0.045), 0.04, 0.066, 0.04),
        Ring(V(wr.x, wr.y + 0.05, 0.0), 0.042, 0.076, 0.04, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L UpperArm", "L Forearm", "L Hand"]))
    # the brush: thin at the root, thick in the middle, pointed tip
    t0, t1, t2, t3 = S["Tail"], S["Tail1"], S["Tail2"], S["Tail3"]
    T(Loft("tail", [
        Ring(V(0, -0.70, 0.86), 0.04, 0.04, 0.045),
        Ring(t0 + V(0, -0.05, -0.01), 0.07, 0.07, 0.085),
        Ring(t1 + V(0, 0, -0.02), 0.115, 0.11, 0.135),
        Ring(t2 + V(0, 0, -0.035), 0.14, 0.125, 0.155),
        Ring(t3 + V(0, 0, -0.05), 0.13, 0.115, 0.14),
        Ring(t3 + V(0, -0.17, -0.07), 0.09, 0.085, 0.095),
        Ring(t3 + V(0, -0.29, -0.09), 0.025, 0.025, 0.028),
    ], sides=8, chain=["Tail", "Tail1", "Tail2", "Tail3"]))
    # big upright triangular ears, opening forwards and a little outwards
    eb = H.at(0.045, 0.07, -0.062); et = H.at(0.01, 0.275, -0.098)
    d = et - eb
    T(Loft("ear", [
        Ring(eb, 0.05, pts=[(-0.055, 0), (0, -0.04), (0.055, 0), (0, 0.02)]),
        Ring(eb + d * 0.4, 0.045, pts=[(-0.047, 0), (0, -0.034), (0.047, 0), (0, -0.004)]),
        Ring(eb + d * 0.78, 0.022, pts=[(-0.025, 0), (0, -0.02), (0.025, 0), (0, -0.004)]),
        Ring(et, 0.004, pts=[(-0.005, 0), (0, -0.006), (0.005, 0), (0, 0.001)]),
    ], sides=4, ref=(H.f + V(-0.9, 0, 0)).normalized(), side='L', chain=["Head"]))
    ey = H.at(0.20, 0.036, -0.066)
    m.eye = ey
    out = V(-0.85, 0.5, 0.15).normalized()
    m.eye_loft = m.add_loose(Loft("eye", [
        Ring(ey, 0.016, 0.012, 0.012, n=out), Ring(ey + out * 0.01, 0.013, 0.01, 0.01, n=out), Ring(ey + out * 0.014, 0.004, 0.003, 0.003, n=out),
    ], sides=6, side='L', chain=["Head"], cap0=False))
    m.extra = {"antler": H.at(0.05, 0.1), "trophy": V(0, 0.47, 0.93), "nose": H.at(0.42, -0.03)}
    return m


ORANGE = srgb(172, 92, 40); BACK = srgb(138, 70, 32); WHITE = srgb(204, 198, 186); BLACK = srgb(34, 29, 27)
TAIL = srgb(150, 84, 44); NOSE = srgb(20, 18, 17); AMBER = srgb(168, 104, 28)


def coat(P, N, part, info):
    m = info.m
    Hf = m.head_frame
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    nz = N[:, 2]
    col = np.tile(ORANGE, (len(P), 1))
    trunk = info.is_part("trunk")
    col = mix(col, BACK, smooth(0.90, 0.99, z) * trunk * 0.85)
    # white underside: belly, chest bib, throat
    col = mix(col, WHITE, trunk * smooth(0.68, 0.60, z) * smooth(0.0, -0.45, nz))
    bib = trunk * smooth(0.24, 0.36, y) * smooth(0.90, 0.80, z + (y - 0.3) * -0.35)
    col = mix(col, WHITE, bib)
    # black stockings
    legs = info.is_part("hind", "front")
    col = mix(col, BLACK, legs * smooth(0.46, 0.34, z))
    # brush: greyer orange, white tip
    tail = info.is_part("tail")
    col = mix(col, TAIL, tail * 1.0)
    col = mix(col, BACK * 0.8, tail * smooth(0.0, 0.5, nz) * 0.6)
    col = mix(col, WHITE, tail * smooth(-1.50, -1.58, y))
    # head: white lower face and muzzle sides, black nose
    head = info.is_part("head")
    f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
    u = (P - np.array(Hf.o[:])) @ np.array(Hf.u[:])
    col = mix(col, WHITE, head * smooth(0.0, -0.03, u + smooth(0.2, 0.3, f) * 0.02) * smooth(0.02, 0.1, f))
    col = mix(col, NOSE, head * smooth(0.40, 0.412, f))
    ear = info.is_part("ear")
    fwd = N @ np.array(Hf.f[:])
    col = mix(col, BLACK, ear * smooth(0.1, -0.3, fwd))
    col = mix(col, WHITE * 0.9, ear * smooth(0.2, 0.6, fwd) * 0.85)
    eye = info.is_part("eye")
    col = mix(col, NOSE, head * smooth(0.025, 0.017, info.dist(m.eye + getattr(m.eye_loft, "shift", V()))) * 0.8)   # dark lids
    col = mix(col, AMBER, eye * 1.0)
    col = mix(col, NOSE, eye * (info.dist(m.eye + V(-0.012, 0.007, 0.002)) < 0.006))
    return col


def fur(P, N, part, info, k=1.0):
    """Tuft length per texel: thick winter coat, a ruff round the neck and cheeks, a bushy brush; lower legs and
    face smooth."""
    m = info.m
    Hf = m.head_frame
    z = P[:, 2]; y = P[:, 1]
    f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
    trunk = info.is_part("trunk"); legs = info.is_part("front", "hind"); head = info.is_part("head")
    L = np.zeros(len(P))
    L = np.where(trunk, 0.075, L)
    L = np.where(trunk & (N[:, 2] < -0.25), 0.085, L)
    L = np.where(trunk & (y > 0.3), 0.095, L)
    L = np.where(legs, 0.06 * smooth(0.45, 0.62, z), L)
    L = np.where(head, 0.055 * smooth(0.15, 0.05, f), L)
    L = np.where(info.is_part("tail"), 0.125, L)
    return L * k


FUR_SPACING = 0.45
