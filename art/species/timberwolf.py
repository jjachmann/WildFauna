"""Timber wolf (Canis lupus) on the vanilla wolf rig.

Reference (photos wolf, and the vanilla wolf's measures): long-legged and deep-chested with a tucked-up waist,
level back, heavy shoulders and neck with a ruff, broad head with wide cheeks, strong long muzzle, upright
triangular ears (shorter and rounder than a fox's), big paws, bushy tail hanging to the hocks. Coat: grizzled
grey-brown with a dark saddle down the back and on the tail tip, pale cream legs, belly, cheeks and muzzle.
"""
from wf.model import *

VANILLA = ("Wolf", ["Wolf_0"])
TRIS = 12500
FUR_SPACING = 0.5


def make(S):
    m = Model(S)
    T = m.add
    T(Loft("trunk", [
        sec(-0.80, 1.07, 0.93, 0.06),
        sec(-0.74, 1.14, 0.80, 0.15),
        sec(-0.56, 1.175, 0.69, 0.21),
        sec(-0.30, 1.18, 0.69, 0.205, wide=0.55),
        sec(-0.05, 1.19, 0.63, 0.225, wide=0.5),
        sec(0.15, 1.215, 0.565, 0.24, wide=0.45),
        sec(0.30, 1.24, 0.58, 0.225, wide=0.5),
        Ring(V(0, 0.42, 1.05), 0.195, 0.21, 0.31),
        Ring(V(0, 0.54, 1.18), 0.18, 0.185, 0.25),
        Ring(V(0, 0.68, 1.30), 0.16, 0.16, 0.17),
    ], sides=10, chain=["Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Head"]))
    H = Frame(S["Head"], -22.0)
    m.head_frame = H
    L = 0.565
    m.head_len = L
    T(Loft("head", [
        H.ring(-0.12, 0.11, 0.11, 0.11),
        H.ring(0.03, 0.185, 0.185, 0.155, u=0.01),
        H.ring(0.16, 0.21, 0.18, 0.16, u=0.01, sq=1.9, yw=-0.03),           # broad cheeks, high forehead
        H.ring(0.26, 0.15, 0.145, 0.14),
        H.ring(0.335, 0.108, 0.094, 0.115, u=-0.015),                       # the stop, then a strong, deep muzzle
        H.ring(0.44, 0.096, 0.084, 0.105, u=-0.022),
        H.ring(0.52, 0.086, 0.074, 0.093, u=-0.027, sq=2.2),
        H.ring(L - 0.015, 0.07, 0.06, 0.076, u=-0.03, sq=2.2),
    ], sides=8, ref=H.u, chain=["Head"]))
    T(Loft("nose", [
        H.ring(L - 0.04, 0.046, 0.036, 0.036, u=-0.006),
        H.ring(L + 0.005, 0.052, 0.042, 0.042, u=-0.014),
        H.ring(L + 0.03, 0.04, 0.032, 0.032, u=-0.02),
    ], sides=8, ref=H.u, chain=["Head"], blend=0.012))
    m.nose = H.at(L + 0.03, -0.03)
    hip, stifle, hock, paw = S["L Thigh"], S["L Calf"], S["L HorseLink"], S["L Foot"]
    T(Loft("hind", [
        Ring(hip + V(0.07, 0.03, 0.08), 0.085, 0.17, 0.17),
        Ring(hip + V(0.02, 0.02, -0.06), 0.125, 0.25, 0.20),
        Ring(hip.lerp(stifle, 0.55) + V(0.005, 0.045, 0), 0.115, 0.22, 0.18),
        Ring(stifle + V(0, -0.03, 0.02), 0.085, 0.135, 0.115),
        Ring(stifle.lerp(hock, 0.6), 0.066, 0.078, 0.086),
        Ring(hock, 0.056, 0.058, 0.078),
        Ring(hock.lerp(paw, 0.5), 0.05, 0.052, 0.056),
        Ring(paw + V(0, 0, -0.06), 0.054, 0.056, 0.06),
        Ring(V(paw.x, paw.y + 0.05, 0.08), 0.072, 0.11, 0.07),
        Ring(V(paw.x, paw.y + 0.06, 0.0), 0.078, 0.12, 0.07, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Thigh", "L Calf", "L HorseLink", "L Foot"]))
    sh, el, wr = S["L UpperArm"], S["L Forearm"], S["L Hand"]
    T(Loft("front", [
        Ring(sh + V(0.10, 0, -0.02), 0.08, 0.14, 0.14),
        Ring(sh + V(0.04, 0, -0.16), 0.115, 0.17, 0.185),
        Ring(sh.lerp(el, 0.7) + V(0.015, 0, 0), 0.10, 0.13, 0.165),
        Ring(el + V(0, 0, -0.02), 0.078, 0.086, 0.105),
        Ring(el.lerp(wr, 0.5), 0.06, 0.064, 0.066),
        Ring(wr + V(0, 0, 0.06), 0.054, 0.056, 0.056),
        Ring(wr + V(0, 0.01, -0.04), 0.058, 0.062, 0.058),
        Ring(V(wr.x, wr.y + 0.05, 0.08), 0.074, 0.11, 0.07),
        Ring(V(wr.x, wr.y + 0.06, 0.0), 0.08, 0.12, 0.07, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L UpperArm", "L Forearm", "L Hand"]))
    toes(m, "toes", V(wr.x, wr.y + 0.20, 0), 0.076, 0.06, 0.075, ["L Hand"], claw=0.035)
    toes(m, "toes", V(paw.x, paw.y + 0.20, 0), 0.076, 0.06, 0.075, ["L Foot"], claw=0.035)
    # ---- tail: bushy, hanging
    t0, t1, t2, t3 = S["Tail"], S["Tail1"], S["Tail2"], S["Tail3"]
    T(Loft("tail", [
        Ring(V(0, -0.76, 1.03), 0.055, 0.055, 0.06),
        Ring(t0 + V(0, -0.06, -0.03), 0.075, 0.075, 0.09),
        Ring(t1 + V(0, 0, -0.03), 0.10, 0.095, 0.115),
        Ring(t2 + V(0, 0, -0.04), 0.11, 0.10, 0.125),
        Ring(t3 + V(0, 0, -0.05), 0.10, 0.09, 0.11),
        Ring(t3 + V(0, -0.16, -0.07), 0.07, 0.065, 0.075),
        Ring(t3 + V(0, -0.26, -0.09), 0.02, 0.02, 0.022),
    ], sides=8, chain=["Tail", "Tail1", "Tail2", "Tail3"]))
    # ---- ears
    eb = H.at(0.04, 0.13, -0.12); et = H.at(-0.02, 0.32, -0.165)
    d = et - eb
    T(Loft("ear", [
        Ring(eb - d * 0.1, 0.07, pts=[(-0.07, 0), (0, -0.05), (0.07, 0), (0, 0.03)]),
        Ring(eb + d * 0.4, 0.06, pts=[(-0.066, 0), (0, -0.044), (0.066, 0), (0, -0.004)]),
        Ring(eb + d * 0.78, 0.035, pts=[(-0.04, 0), (0, -0.028), (0.04, 0), (0, -0.004)]),
        Ring(et, 0.006, pts=[(-0.01, 0), (0, -0.01), (0.01, 0), (0, 0.001)]),
    ], sides=4, ref=(H.f + V(-0.9, 0, 0)).normalized(), side='L', chain=["L Ear"]))
    ey = H.at(0.26, 0.08, -0.11)
    m.eye = ey; m.eye_r = 0.017
    out = V(-0.8, 0.55, 0.2).normalized(); r = m.eye_r
    m.eye_loft = m.add_loose(Loft("eye", [
        Ring(ey, r, r * 0.75, r * 0.75, n=out), Ring(ey + out * r * 0.5, r * 0.8, r * 0.6, r * 0.6, n=out), Ring(ey + out * r * 0.72, r * 0.25, r * 0.2, r * 0.2, n=out),
    ], sides=8, side='L', chain=["Head"], cap0=False, dome=0.0))
    m.bald = ["nose", "toes_claw"]
    m.extra = {"antler": H.at(0.05, 0.14), "trophy": V(0, 0.46, 1.10), "nose": m.nose}
    return m


GREY = srgb(128, 116, 100); SADDLE = srgb(58, 52, 46); CREAM = srgb(206, 196, 178); TAN = srgb(150, 122, 92)
NOSE = srgb(20, 18, 17); AMBER = srgb(150, 116, 50); CLAW = srgb(40, 36, 32)


def coat(P, N, part, info):
    m = info.m
    Hf = m.head_frame; L = m.head_len
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    nz = N[:, 2]
    col = np.tile(GREY, (len(P), 1))
    trunk = info.is_part("trunk"); legs = info.is_part("hind", "front", "toes")
    body = trunk + legs
    # dark saddle over back and shoulders (broken up), tan flanks, cream underside and legs
    sad = smooth(1.0, 1.16, z + 0.05 * vnoise(P * 14.0)) * smooth(0.5, 0.3, y)
    col = mix(col, SADDLE, body * sad * 0.8)
    col = mix(col, TAN, body * smooth(1.0, 0.85, z) * smooth(0.7, 0.85, z) * 0.5)
    col = mix(col, CREAM, body * smooth(0.82, 0.66, z) * 0.9)
    col = mix(col, CREAM, trunk * smooth(0.3, 0.42, y) * smooth(1.12, 0.95, z + (y - 0.4) * -0.5) * 0.8)       # chest and throat
    tail = info.is_part("tail")
    col = mix(col, SADDLE, tail * smooth(0.0, 0.6, nz) * 0.6)
    col = mix(col, SADDLE, tail * smooth(-1.5, -1.62, y) * 0.9)
    head = info.is_part("head")
    f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
    u = (P - np.array(Hf.o[:])) @ np.array(Hf.u[:])
    col = mix(col, SADDLE, head * smooth(0.06, 0.12, u) * smooth(0.4, 0.2, f) * 0.5)            # darker forehead
    col = mix(col, CREAM, head * smooth(0.0, -0.04, u + smooth(0.25, 0.4, f) * 0.03) * smooth(0.02, 0.12, f) * 0.95)   # cheeks, lower face
    col = mix(col, CREAM, head * smooth(0.3, 0.42, f) * smooth(0.06, 0.0, u) * 0.6)
    col = mix(col, NOSE, head * smooth(m.eye_r * 1.6, m.eye_r * 1.05, info.dist(m.eye + getattr(m.eye_loft, "shift", V()))) * 0.8)
    mu = -0.075 - 0.02 * smooth(L - 0.1, 0.3, f)
    col = mix(col, NOSE, head * smooth(0.012, 0.004, np.abs(u - mu)) * smooth(0.3, 0.38, f) * smooth(L, L - 0.05, f) * smooth(0.3, 0.6, np.abs(N[:, 0])) * 0.8)
    col = mix(col, NOSE, info.is_part("nose") * 1.0)
    ear = info.is_part("ear")
    fwd = N @ np.array(Hf.f[:])
    col = mix(col, SADDLE, ear * 0.55)
    col = mix(col, CREAM * 0.9, ear * smooth(0.2, 0.6, fwd) * 0.85)
    col = mix(col, CLAW, info.is_part("toes_claw") * 1.0)
    eye = info.is_part("eye")
    col = mix(col, AMBER, eye * 1.0)
    col = mix(col, NOSE, eye * (info.dist(m.eye + getattr(m.eye_loft, "shift", V()) + V(-0.014, 0.01, 0.003)) < 0.008))
    return col


def fur(P, N, part, info):
    """Tuft length per texel: thick coat, a ruff round neck and cheeks, bushy tail; lower legs and face smooth."""
    m = info.m
    Hf = m.head_frame
    z = P[:, 2]; y = P[:, 1]
    f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
    trunk = info.is_part("trunk"); legs = info.is_part("front", "hind")
    L = np.zeros(len(P))
    L = np.where(trunk, 0.095, L)
    L = np.where(trunk & (N[:, 2] < -0.25), 0.105, L)
    L = np.where(trunk & (y > 0.3), 0.125, L)
    L = np.where(legs, 0.08 * smooth(0.55, 0.75, z), L)
    L = np.where(info.is_part("head"), 0.075 * smooth(0.2, 0.07, f), L)
    L = np.where(info.is_part("tail"), 0.13, L)
    return L
