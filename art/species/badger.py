"""European badger (Meles meles) on the vanilla boar rig (legs shortened by the species' bone mods).

Reference (photos in WildFauna-ref/photos/badger): low, broad wedge - widest and highest over the hips, belly close
to the ground, short stout legs with big forefeet and long claws, short neck, small wedge-shaped head with a
tapering snout, small rounded ears, short tail. Coat: grizzled grey back and flanks, black legs, belly and throat,
white head with a black stripe on each side from the snout through the eye to the ear, white ear tips.
"""
from wf.model import *

VANILLA = ("Boar", ["Boar_5"])
SHADE = 36.0
HEAD_W = ([0.06, 0.18, 0.30, 0.38, 0.43], [0.125, 0.12, 0.082, 0.058, 0.044])


def make(S):
    m = Model(S)
    T = m.add
    T(Loft("trunk", [
        sec(-0.66, 0.50, 0.36, 0.06),
        sec(-0.60, 0.58, 0.22, 0.20),
        sec(-0.42, 0.665, 0.13, 0.30, wide=0.4, sq=2.5),
        sec(-0.15, 0.67, 0.12, 0.30, wide=0.4, sq=2.5),
        sec(0.10, 0.64, 0.13, 0.27, wide=0.4, sq=2.4),
        sec(0.30, 0.60, 0.15, 0.22, wide=0.45),
        Ring(V(0, 0.44, 0.40), 0.165, 0.16, 0.18),
        Ring(V(0, 0.60, 0.40), 0.135, 0.125, 0.125),
    ], sides=10, chain=["Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Head"]))
    H = Frame(S["Head"], -7.0)
    m.head_frame = H
    T(Loft("head", [
        H.ring(-0.09, 0.06, 0.06, 0.06),
        H.ring(0.06, 0.125, 0.105, 0.10),
        H.ring(0.18, 0.12, 0.098, 0.095, sq=1.9),
        H.ring(0.30, 0.082, 0.072, 0.07),
        H.ring(0.38, 0.058, 0.052, 0.05, u=-0.004),
        H.ring(0.43, 0.044, 0.04, 0.04, u=-0.006, sq=2.4),
        H.ring(0.452, 0.026, 0.024, 0.024, u=-0.006),
    ], sides=8, ref=H.u, chain=["Head"]))
    hip, calf, hl, foot = S["L Thigh"], S["L Calf"], S["L HorseLink"], S["L Foot"]
    T(Loft("hind", [
        Ring(hip + V(0.03, 0, 0.02), 0.09, 0.15, 0.14),
        Ring(calf, 0.085, 0.115, 0.11),
        Ring(hl, 0.065, 0.07, 0.075),
        Ring(foot, 0.058, 0.062, 0.06),
        Ring(V(foot.x, foot.y + 0.05, 0.035), 0.064, 0.10, 0.05),
        Ring(V(foot.x, foot.y + 0.06, 0.0), 0.066, 0.12, 0.05, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Thigh", "L Calf", "L HorseLink", "L Foot", "L Toe0"]))
    ua, hand = S["L UpperArm"], S["L Hand"]
    T(Loft("front", [
        Ring(V(-0.13, 0.25, 0.45), 0.08, 0.12, 0.12),
        Ring(ua, 0.082, 0.10, 0.10),
        Ring(hand, 0.066, 0.072, 0.066),
        Ring(V(hand.x, hand.y + 0.06, 0.035), 0.072, 0.115, 0.05),
        Ring(V(hand.x, hand.y + 0.08, 0.0), 0.075, 0.15, 0.05, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Clavicle", "L UpperArm", "L Forearm", "L Hand", "L Finger0"]))
    m.own_bones.append(("WF_BoneTail0", "Pelvis", V(0, -0.62, 0.44), V(0, -0.86, 0.36)))
    T(Loft("tail", [
        Ring(V(0, -0.60, 0.44), 0.05, 0.04, 0.05),
        Ring(V(0, -0.70, 0.40), 0.055, 0.04, 0.045),
        Ring(V(0, -0.79, 0.35), 0.04, 0.03, 0.035),
        Ring(V(0, -0.84, 0.32), 0.012, 0.01, 0.01),
    ], sides=6, chain=["WF_BoneTail0"]))
    eb = H.at(0.10, 0.082, -0.098); et = eb + (H.u * 0.8 + V(-0.6, 0, 0)).normalized() * 0.06
    d = et - eb
    T(Loft("ear", [
        Ring(eb, 0.03, pts=[(-0.032, 0), (0, -0.02), (0.032, 0), (0, 0.012)]),
        Ring(eb + d * 0.6, 0.03, pts=[(-0.032, 0), (0, -0.016), (0.032, 0), (0, 0.0)]),
        Ring(et, 0.012, pts=[(-0.014, 0), (0, -0.008), (0.014, 0), (0, 0.002)]),
    ], sides=4, ref=(H.f + V(-0.7, 0, 0)).normalized(), side='L', chain=["Head"]))
    ey = H.at(0.25, 0.042, -0.086)
    m.eye = ey
    out = V(-0.85, 0.45, 0.25).normalized()
    m.add_loose(Loft("eye", [
        Ring(ey, 0.014, 0.011, 0.011, n=out), Ring(ey + out * 0.008, 0.011, 0.009, 0.009, n=out), Ring(ey + out * 0.011, 0.003, 0.003, 0.003, n=out),
    ], sides=6, side='L', chain=["Head"], cap0=False))
    m.extra = {"antler": H.at(0.1, 0.11), "trophy": V(0, 0.40, 0.40), "nose": H.at(0.46, -0.006)}
    return m


GREY = srgb(118, 116, 114); GREY_D = srgb(84, 82, 82); BLACK = srgb(30, 27, 26); WHITE = srgb(206, 204, 198)
NOSE = srgb(18, 16, 16)


def coat(P, N, part, info):
    m = info.m
    Hf = m.head_frame
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    nz = N[:, 2]
    rng = np.random.default_rng(11)
    col = np.tile(GREY, (len(P), 1))
    trunk = info.is_part("trunk")
    # grizzled guard hairs: streaky speckle on back and flanks
    speck = rng.random(len(P)).astype(np.float32)
    col = mix(col, GREY_D, trunk * (speck < 0.3) * 0.7)
    col = mix(col, WHITE * 0.85, trunk * (speck > 0.86) * 0.6)
    legs = info.is_part("hind", "front")
    body = trunk + legs
    col = mix(col, GREY, legs * 1.0)
    col = mix(col, BLACK, body * smooth(0.36, 0.24, z + 0.05 * vnoise(P * 60.0)))   # legs and belly
    col = mix(col, BLACK, trunk * smooth(0.36, 0.46, y) * smooth(0.42, 0.32, z))     # throat and chest
    col = mix(col, srgb(150, 140, 120), legs * smooth(0.025, 0.012, z) * smooth(0.6, 0.9, N[:, 1]))   # claws
    tail = info.is_part("tail")
    col = mix(col, WHITE * 0.8, tail * (speck > 0.5) * 0.7)
    # head: white, a black stripe each side from the snout through the eye over the ear, black underside
    head = info.is_part("head")
    f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
    u = (P - np.array(Hf.o[:])) @ np.array(Hf.u[:])
    wf = np.interp(f, HEAD_W[0], HEAD_W[1])
    s = np.abs(x) / wf
    col = mix(col, WHITE, head * smooth(-0.02, 0.05, f))
    ang = np.degrees(np.arctan2(u, np.abs(x) + 1e-6))          # 0 = side of the head, 90 = top
    lo = 8 + 14 * smooth(0.1, 0.4, f); hi = 58 - 16 * smooth(0.1, 0.4, f)      # the stripe narrows towards the snout
    stripe = smooth(lo - 6, lo + 2, ang) * smooth(hi + 6, hi - 2, ang) * smooth(0.445, 0.41, f) * smooth(-0.03, 0.02, f)
    col = mix(col, BLACK, head * stripe)
    col = mix(col, BLACK, head * smooth(-0.3, -0.7, N @ np.array(Hf.u[:])) * smooth(0.36, 0.2, f))   # chin and throat
    col = mix(col, NOSE, head * smooth(0.435, 0.447, f))
    ear = info.is_part("ear")
    col = mix(col, BLACK, ear * 1.0)
    col = mix(col, WHITE, ear * smooth(0.6, 0.8, info.along("ear")))
    eye = info.is_part("eye")
    col = mix(col, NOSE, eye * 1.0)
    return col


def fur(P, N, part, info):
    """Tuft length per texel: coarse guard hair on back and flanks that hangs over the legs; head and legs smooth."""
    z = P[:, 2]
    trunk = info.is_part("trunk")
    L = np.zeros(len(P))
    L = np.where(trunk, 0.062, L)
    L = np.where(trunk & (np.abs(N[:, 0]) > 0.45) & (z < 0.45), 0.085, L)
    L = np.where(trunk & (P[:, 1] > 0.36), 0.045, L)
    L = np.where(info.is_part("tail"), 0.07, L)
    return L


FUR_SPACING = 0.6
