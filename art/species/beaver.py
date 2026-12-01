"""Eurasian beaver (Castor fiber) on the vanilla boar rig (legs shortened by the species' bone mods).

Reference (photos in WildFauna-ref/photos/beaver): pear-shaped - a big, high, rounded rump sloping down to a small
blunt head carried low, hardly any neck, tiny ears and eyes, short legs (big webbed hind feet), and the flat, scaly
paddle tail lying on the ground. Coat: chestnut brown, a little paler underneath and on the cheeks, dark feet,
dark grey tail.
"""
from wf.model import *

VANILLA = ("Boar", ["Boar_5"])
SHADE = 38.0


def make(S):
    m = Model(S)
    T = m.add
    T(Loft("trunk", [
        sec(-0.64, 0.42, 0.18, 0.10),
        sec(-0.56, 0.60, 0.10, 0.26),
        sec(-0.36, 0.705, 0.07, 0.33, wide=0.42, sq=2.3),
        sec(-0.10, 0.70, 0.07, 0.32, wide=0.42, sq=2.3),
        sec(0.15, 0.635, 0.09, 0.27, wide=0.42, sq=2.2),
        sec(0.34, 0.565, 0.13, 0.215, wide=0.45),
        Ring(V(0, 0.46, 0.385), 0.175, 0.165, 0.18),
        Ring(V(0, 0.61, 0.385), 0.15, 0.135, 0.135),
    ], sides=10, chain=["Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Head"]))
    H = Frame(S["Head"], -5.0)
    m.head_frame = H
    T(Loft("head", [
        H.ring(-0.10, 0.06, 0.06, 0.06),
        H.ring(0.05, 0.145, 0.12, 0.115),
        H.ring(0.17, 0.138, 0.112, 0.105, sq=2.2),
        H.ring(0.27, 0.108, 0.088, 0.088, sq=2.2),
        H.ring(0.34, 0.086, 0.07, 0.072, sq=2.4),
        H.ring(0.375, 0.05, 0.042, 0.045),
    ], sides=8, ref=H.u, chain=["Head"]))
    hip, calf, hl, foot = S["L Thigh"], S["L Calf"], S["L HorseLink"], S["L Foot"]
    T(Loft("hind", [
        Ring(hip + V(0.03, 0, 0.02), 0.09, 0.16, 0.15),
        Ring(calf, 0.085, 0.12, 0.115),
        Ring(hl, 0.062, 0.07, 0.075),
        Ring(foot, 0.058, 0.065, 0.06),
        Ring(V(foot.x - 0.01, foot.y + 0.07, 0.03), 0.085, 0.13, 0.05, sq=2.6),
        Ring(V(foot.x - 0.015, foot.y + 0.09, 0.0), 0.095, 0.17, 0.05, n=(0, 0, -1), sq=2.6),
    ], sides=6, ref=Y, side='L', chain=["L Thigh", "L Calf", "L HorseLink", "L Foot", "L Toe0"]))
    ua, hand = S["L UpperArm"], S["L Hand"]
    T(Loft("front", [
        Ring(V(-0.13, 0.25, 0.42), 0.07, 0.10, 0.10),
        Ring(ua, 0.065, 0.08, 0.08),
        Ring(hand, 0.05, 0.055, 0.05),
        Ring(V(hand.x, hand.y + 0.04, 0.03), 0.052, 0.08, 0.04),
        Ring(V(hand.x, hand.y + 0.05, 0.0), 0.054, 0.10, 0.04, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Clavicle", "L UpperArm", "L Forearm", "L Hand", "L Finger0"]))
    # paddle on two own bones (the boar's curly tail hangs straight down)
    m.own_bones.append(("WF_BoneTail0", "Pelvis", V(0, -0.60, 0.24), V(0, -0.86, 0.06)))
    m.own_bones.append(("WF_BoneTail1", "WF_BoneTail0", V(0, -0.86, 0.06), V(0, -1.18, 0.035)))
    T(Loft("tail", [
        Ring(V(0, -0.56, 0.27), 0.12, 0.08, 0.08),
        Ring(V(0, -0.71, 0.15), 0.13, 0.05, 0.05),
        Ring(V(0, -0.86, 0.065), 0.15, 0.026, 0.026, sq=3.0),
        Ring(V(0, -1.05, 0.045), 0.155, 0.022, 0.022, sq=3.0),
        Ring(V(0, -1.16, 0.04), 0.10, 0.018, 0.018, sq=2.4),
        Ring(V(0, -1.20, 0.038), 0.04, 0.012, 0.012),
    ], sides=8, chain=["WF_BoneTail0", "WF_BoneTail1"]))
    eb = H.at(0.06, 0.10, -0.115); et = eb + (H.u * 0.8 + V(-0.6, 0, 0)).normalized() * 0.045
    d = et - eb
    T(Loft("ear", [
        Ring(eb, 0.022, pts=[(-0.024, 0), (0, -0.016), (0.024, 0), (0, 0.01)]),
        Ring(eb + d * 0.6, 0.022, pts=[(-0.024, 0), (0, -0.012), (0.024, 0), (0, 0.0)]),
        Ring(et, 0.01, pts=[(-0.01, 0), (0, -0.006), (0.01, 0), (0, 0.002)]),
    ], sides=4, ref=(H.f + V(-0.7, 0, 0)).normalized(), side='L', chain=["Head"]))
    ey = H.at(0.20, 0.06, -0.105)
    m.eye = ey
    out = V(-0.85, 0.4, 0.3).normalized()
    m.add_loose(Loft("eye", [
        Ring(ey, 0.013, 0.011, 0.011, n=out), Ring(ey + out * 0.008, 0.01, 0.009, 0.009, n=out), Ring(ey + out * 0.011, 0.003, 0.003, 0.003, n=out),
    ], sides=6, side='L', chain=["Head"], cap0=False))
    m.extra = {"antler": H.at(0.1, 0.12), "trophy": V(0, 0.42, 0.385), "nose": H.at(0.38, 0.0)}
    return m


BROWN = srgb(96, 62, 38); DARK = srgb(62, 40, 26); PALE = srgb(128, 96, 66); FOOT = srgb(38, 32, 29)
TAILC = srgb(44, 40, 38); NOSE = srgb(24, 20, 19)


def coat(P, N, part, info):
    m = info.m
    Hf = m.head_frame
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    nz = N[:, 2]
    col = np.tile(BROWN, (len(P), 1))
    trunk = info.is_part("trunk")
    col = mix(col, DARK, trunk * smooth(0.52, 0.68, z) * 0.7)
    col = mix(col, PALE, trunk * smooth(0.22, 0.12, z) * 0.7)
    legs = info.is_part("hind", "front")
    col = mix(col, FOOT, legs * smooth(0.14, 0.07, z))
    tail = info.is_part("tail")
    col = mix(col, TAILC, tail * smooth(-0.66, -0.76, y))
    # scales: a criss-cross of darker lines on the paddle
    sc = ((np.floor((y * 1.0 + x) * 38) + np.floor((y * 1.0 - x) * 38)) % 2)
    col = mix(col, TAILC * 0.7, tail * smooth(-0.74, -0.8, y) * sc * 0.45)
    head = info.is_part("head")
    f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
    u = (P - np.array(Hf.o[:])) @ np.array(Hf.u[:])
    col = mix(col, PALE, head * smooth(-0.01, -0.06, u) * smooth(0.05, 0.2, f) * 0.7)
    col = mix(col, NOSE, head * smooth(0.085, 0.06, np.linalg.norm(P - np.array(Hf.at(0.40, 0.03)[:]), axis=1)))
    ear = info.is_part("ear")
    col = mix(col, DARK, ear * 0.8)
    eye = info.is_part("eye")
    col = mix(col, NOSE, eye * 1.0)
    return col


def fur(P, N, part, info):
    """Tuft length per texel: dense, fairly sleek fur on back and flanks; head, feet and the paddle stay smooth."""
    trunk = info.is_part("trunk")
    L = np.zeros(len(P))
    L = np.where(trunk & (N[:, 2] > -0.3), 0.055, L)
    L = np.where(trunk & (P[:, 1] > 0.34), 0.04, L)
    return L


FUR_SPACING = 0.62
