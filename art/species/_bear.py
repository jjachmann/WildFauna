"""Bears on the vanilla Bjørn rig (legs set closer together by the species' bone mods).

Brown bear (photos brownbear 07, 22, 10): shoulder hump is the highest point, back sloping to a rounded rump, thick
column legs with big flat paws and long pale claws, short thick neck, head carried low; broad skull, dished face,
medium muzzle, small round ears, stub tail.

Polar bear (photos polarbear4 09, 24, 43, 17, 23): a long, heavy, pear-shaped body - no shoulder hump, the back is
highest over the loins and hips; a long neck that tapers evenly from the deep chest into a small, narrow head carried
below the shoulder line; straight "Roman" profile from forehead to nose (hardly any stop), small round ears set wide
apart and far back; massive column legs that hardly taper (long fur down the back of the forelegs), huge round paws
wider than the legs, short black claws mostly hidden in fur, a short tail. Creamy white, yellower on legs, rump and
flanks; black nose, lips and eyes, grey skin showing on the muzzle.
"""
from wf.model import *

VANILLA = ("Bjorn", ["Bjorn_0"])


def make_bear(S, polar=False):
    m = Model(S)
    T = m.add
    neck = S["Neck"]; head = S["Head"]; nose = S["Nose"]
    chest = S["Chest"]
    cy = chest.y            # the polar bear's chest sits further forward (longer body)
    if not polar:
        trunk = [
            sec(-2.13, 1.45, 1.18, 0.14),
            sec(-2.02, 1.66, 0.96, 0.40, sq=2.2),
            sec(-1.70, 1.84, 0.78, 0.57, wide=0.44, sq=2.3),
            sec(-1.20, 1.90, 0.69, 0.62, wide=0.42, sq=2.3),
            sec(-0.60, 1.94, 0.67, 0.64, wide=0.42, sq=2.3),
            sec(cy - 0.27, 2.08, 0.70, 0.63, wide=0.42, sq=2.3),
            sec(cy + 0.18, 2.25, 0.76, 0.58, wide=0.42, sq=2.2),
            sec(cy + 0.58, 2.14, 0.88, 0.49, wide=0.46, sq=2.1),
            Ring(V(0, neck.y + 0.06, neck.z - 0.12), 0.40, 0.47, 0.47),
            Ring(V(0, head.y + 0.08, head.z - 0.06), 0.34, 0.37, 0.39),
        ]
    else:
        trunk = [
            sec(-2.16, 1.58, 1.24, 0.15),
            sec(-2.06, 1.77, 1.05, 0.40),
            sec(-1.72, 1.97, 0.90, 0.61, wide=0.46, sq=2.15),
            sec(-1.20, 2.09, 0.80, 0.68, wide=0.43, sq=2.15),
            sec(-0.55, 2.10, 0.71, 0.70, wide=0.42, sq=2.15),
            sec(0.00, 2.04, 0.69, 0.67, wide=0.42, sq=2.15),
            sec(cy + 0.12, 2.07, 0.76, 0.61, wide=0.46, sq=2.1),
            sec(cy + 0.52, 1.99, 0.93, 0.50, wide=0.5),
            sec(cy + 0.84, 1.88, 1.05, 0.42),
            sec(cy + 1.14, 1.82, 1.12, 0.36),
            sec(head.y + 0.03, 1.77, 1.15, 0.32),
        ]
    T(Loft("trunk", trunk, sides=12, chain=["Hip", "Spine_01", "Spine_02", "Chest", "Neck", "Head"], blend=0.3))
    d = nose - head
    pitch = math.degrees(math.atan2(d.z, d.y))
    H = Frame(head, pitch)
    m.head_frame = H
    L = d.length                      # head joint -> nose joint
    m.head_len = L
    if not polar:
        rings = [
            H.ring(-0.22, 0.22, 0.20, 0.24),
            H.ring(0.04, 0.36, 0.35, 0.36, u=0.0),
            H.ring(0.28, 0.36, 0.32, 0.33, u=0.02, sq=2.2),         # broad skull, wide cheeks
            H.ring(0.47, 0.28, 0.24, 0.29, u=0.0),
            H.ring(0.60, 0.19, 0.155, 0.24, u=-0.02),               # the stop: the face dishes in front of the eyes
            H.ring(0.72, 0.165, 0.15, 0.21, u=-0.03),
            H.ring(L - 0.03, 0.155, 0.14, 0.19, u=-0.035, sq=2.2),
        ]
        eye = H.at(0.49, 0.10, -0.19); ear_b = H.at(0.20, 0.27, -0.25); ear_len = 0.18; ear_w = 0.11
        nose_u = -0.04; er = 0.032
    else:
        rings = [
            H.ring(-0.25, 0.24, 0.19, 0.26),
            H.ring(0.00, 0.30, 0.295, 0.29, sq=2.1),
            H.ring(0.20, 0.305, 0.30, 0.27, u=0.01, sq=2.1),       # cheeks
            H.ring(0.40, 0.255, 0.26, 0.25, u=0.01),
            H.ring(0.55, 0.205, 0.215, 0.235, u=0.0),
            H.ring(0.70, 0.185, 0.18, 0.215, u=-0.01),
            H.ring(L - 0.04, 0.17, 0.155, 0.195, u=-0.015, sq=2.2),
        ]
        eye = H.at(0.47, 0.125, -0.16); ear_b = H.at(0.06, 0.25, -0.25); ear_len = 0.115; ear_w = 0.075
        nose_u = -0.02; er = 0.027
    T(Loft("head", rings, sides=10, ref=H.u, chain=["Head"], blend=0.16))
    # nose pad
    m.nose = H.at(L + 0.05, nose_u + 0.05)
    T(Loft("nose", [
        H.ring(L - 0.07, 0.075, 0.055, 0.05, u=nose_u + 0.075),
        H.ring(L + 0.02, 0.09, 0.062, 0.06, u=nose_u + 0.065),
        H.ring(L + 0.065, 0.068, 0.046, 0.042, u=nose_u + 0.05),
    ], sides=8, ref=H.u, chain=["Head"], blend=0.02))
    # ---- legs (ref = forward: up = towards the nose, dn = towards the tail)
    sh, el, wr = S["Front_UpperLeg.L"], S["Front_LowerLeg.L"], S["Front_Foot.L"]
    hip, knee, ank = S["Back_UpperLeg.L"], S["Back_LowerLeg.L"], S["Back_Foot.L"]
    fc = ["Front_UpperLeg.L", "Front_LowerLeg.L", "Front_Foot.L", "Front_Toe.L"]
    hc = ["Back_UpperLeg.L", "Back_LowerLeg.L", "Back_Foot.L", "Back_Toe.L"]
    if not polar:
        T(Loft("front", [
            Ring(sh + V(0.22, 0, 0.25), 0.18, 0.32, 0.34),
            Ring(sh + V(0.10, 0, -0.2), 0.24, 0.36, 0.38),
            Ring(sh.lerp(el, 0.7) + V(0.06, 0, 0), 0.21, 0.30, 0.34),
            Ring(el + V(0.02, 0.02, -0.05), 0.19, 0.24, 0.27),
            Ring(el.lerp(wr, 0.55), 0.18, 0.21, 0.21),
            Ring(wr + V(0, 0, 0.03), 0.17, 0.19, 0.19),
            Ring(V(wr.x, wr.y + 0.10, 0.14), 0.19, 0.27, 0.19),
            Ring(V(wr.x, wr.y + 0.13, 0.0), 0.21, 0.31, 0.20, n=(0, 0, -1), sq=2.4),
        ], sides=8, ref=Y, side='L', chain=fc, blend=0.2))
        T(Loft("hind", [
            Ring(hip + V(0.2, 0.05, 0.22), 0.18, 0.40, 0.36),
            Ring(hip + V(0.1, 0.05, -0.2), 0.23, 0.46, 0.40),
            Ring(hip.lerp(knee, 0.65) + V(0.04, 0.05, 0), 0.22, 0.40, 0.34),
            Ring(knee + V(0, 0, -0.03), 0.21, 0.27, 0.27),
            Ring(knee.lerp(ank, 0.6), 0.17, 0.19, 0.22),
            Ring(ank + V(0, 0.02, 0.02), 0.16, 0.18, 0.20),
            Ring(V(ank.x, ank.y + 0.12, 0.13), 0.19, 0.29, 0.20),
            Ring(V(ank.x, ank.y + 0.14, 0.0), 0.21, 0.33, 0.22, n=(0, 0, -1), sq=2.4),
        ], sides=8, ref=Y, side='L', chain=hc, blend=0.2))
        toes(m, "toes", V(wr.x, wr.y + 0.46, 0), 0.20, 0.13, 0.15, ["Front_Toe.L"], claw=0.15)
        toes(m, "toes", V(ank.x, ank.y + 0.49, 0), 0.20, 0.13, 0.15, ["Back_Toe.L"], claw=0.10)
    else:
        T(Loft("front", [
            Ring(V(-0.27, sh.y - 0.02, 1.82), 0.20, 0.34, 0.38),
            Ring(V(-0.40, sh.y - 0.02, 1.42), 0.27, 0.38, 0.44),
            Ring(V(-0.45, sh.y - 0.05, 1.05), 0.25, 0.31, 0.39),
            Ring(V(-0.50, el.y + 0.0, 0.76), 0.22, 0.26, 0.32),
            Ring(V(-0.53, el.y + 0.07, 0.52), 0.20, 0.23, 0.28),
            Ring(V(-0.54, wr.y, 0.30), 0.19, 0.21, 0.23),
            Ring(V(-0.54, wr.y + 0.10, 0.14), 0.22, 0.30, 0.21),
            Ring(V(-0.54, wr.y + 0.13, 0.0), 0.245, 0.34, 0.23, n=(0, 0, -1), sq=2.3),
        ], sides=8, ref=Y, side='L', chain=fc, blend=0.22))
        T(Loft("hind", [
            Ring(V(-0.27, hip.y + 0.01, 1.70), 0.22, 0.44, 0.40),
            Ring(V(-0.40, hip.y + 0.04, 1.28), 0.30, 0.50, 0.46),
            Ring(V(-0.44, hip.y + 0.08, 0.92), 0.27, 0.41, 0.38),
            Ring(V(-0.48, knee.y + 0.02, 0.64), 0.23, 0.29, 0.31),
            Ring(V(-0.50, knee.y - 0.12, 0.42), 0.20, 0.22, 0.25),
            Ring(V(-0.51, ank.y + 0.04, 0.25), 0.19, 0.21, 0.21),
            Ring(V(-0.51, ank.y + 0.15, 0.13), 0.22, 0.32, 0.24),
            Ring(V(-0.51, ank.y + 0.19, 0.0), 0.245, 0.36, 0.28, n=(0, 0, -1), sq=2.3),
        ], sides=8, ref=Y, side='L', chain=hc, blend=0.22))
        toes(m, "toes", V(-0.54, wr.y + 0.50, 0), 0.235, 0.12, 0.16, ["Front_Toe.L"], claw=0.05)
        toes(m, "toes", V(-0.51, ank.y + 0.58, 0), 0.235, 0.12, 0.16, ["Back_Toe.L"], claw=0.045)
    # ---- stub tail
    tz = 1.50 if not polar else 1.58
    ty = -2.02 if not polar else -2.04
    T(Loft("tail", [
        Ring(V(0, ty, tz), 0.11, 0.09, 0.11),
        Ring(V(0, ty - 0.12, tz - 0.10), 0.10, 0.08, 0.10),
        Ring(V(0, ty - 0.16, tz - 0.24), 0.06, 0.05, 0.06),
    ], sides=6, ref=Y, chain=["Hip"], blend=0.08))
    # ---- small round ears (thick, furry rims)
    et = ear_b + (H.u * 0.9 + V(-0.45, 0, 0) - H.f * 0.1).normalized() * ear_len
    dd = et - ear_b
    w = ear_w
    T(Loft("ear", [
        Ring(ear_b - dd * 0.25, w, pts=[(-w, 0), (0, -w * 0.5), (w, 0), (0, w * 0.4)]),
        Ring(ear_b + dd * 0.3, w, pts=[(-w * 1.05, 0), (0, -w * 0.5), (w * 1.05, 0), (0, w * 0.12)]),
        Ring(ear_b + dd * 0.7, w, pts=[(-w * 0.9, 0), (0, -w * 0.42), (w * 0.9, 0), (0, w * 0.1)]),
        Ring(ear_b + dd * 0.93, w * 0.6, pts=[(-w * 0.6, 0), (0, -w * 0.32), (w * 0.6, 0), (0, w * 0.12)]),
        Ring(et, 0.01, pts=[(-w * 0.25, 0), (0, -w * 0.2), (w * 0.25, 0), (0, w * 0.1)]),
    ], sides=4, ref=(H.f + V(-0.6, 0, 0)).normalized(), side='L', chain=["Ear.L"], blend=0.03, fuse=True))
    m.eye = eye
    out = V(-0.8, 0.55, 0.2).normalized()
    r = er
    m.eye_r = er
    m.eye_loft = m.add_loose(Loft("eye", [
        Ring(eye, r, r * 0.8, r * 0.8, n=out), Ring(eye + out * r * 0.5, r * 0.8, r * 0.62, r * 0.62, n=out), Ring(eye + out * r * 0.72, r * 0.25, r * 0.2, r * 0.2, n=out),
    ], sides=8, side='L', chain=["Head"], cap0=False, dome=0.0))
    m.bald = ["nose", "toes_claw"]
    m.extra = {"antler": H.at(0.2, 0.3), "trophy": V(0, neck.y - (0.1 if not polar else 0.04), neck.z - 0.1), "nose": m.nose}
    return m


def bear_coat(body, dark, light, muzzle, nose_col, claws, polar=False):
    def coat(P, N, part, info):
        m = info.m
        Hf = m.head_frame
        L = m.head_len
        x = P[:, 0]; z = P[:, 2]; y = P[:, 1]
        nz = N[:, 2]
        col = np.tile(body, (len(P), 1))
        trunk = info.is_part("trunk")
        legs = info.is_part("hind", "front", "toes")
        head = info.is_part("head")
        f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
        u = (P - np.array(Hf.o[:])) @ np.array(Hf.u[:])
        fur = trunk + legs + head + info.is_part("tail", "ear")
        if polar:
            # cream white; the long fur of legs, belly, flanks and rump is yellower, the top of the back the whitest
            col = mix(col, light, fur * smooth(1.6, 2.05, z) * 0.7)
            col = mix(col, dark, fur * smooth(1.35, 0.5, z) * 0.7 * (1 - head))
            col = mix(col, dark, trunk * smooth(-1.5, -2.1, y) * 0.4)
            col = mix(col, dark * 0.86, legs * smooth(0.22, 0.03, z) * 0.6)          # paws get dirty
            # grey skin shows through the short hair of the muzzle
            col = mix(col, muzzle, head * smooth(0.55, 0.78, f) * 0.6)
            col = mix(col, muzzle * 0.8, head * smooth(L - 0.2, L - 0.06, f) * smooth(0.0, 0.1, u) * 0.6)
        else:
            # lighter grizzled hump and back, darker belly and legs
            col = mix(col, light, trunk * smooth(1.75, 2.05, z) * 0.6)
            col = mix(col, dark, trunk * smooth(0.95, 0.75, z) * 0.6)
            col = mix(col, dark, legs * smooth(1.3, 0.5, z) * 0.9)
            col = mix(col, muzzle, head * smooth(0.55, 0.7, f) * 0.85)
        # mouth: a dark line along the side of the muzzle, dropping a little towards the corner
        side = smooth(0.25, 0.6, np.abs(N[:, 0]))
        mu = (-0.115 if not polar else -0.10) - 0.05 * smooth(L - 0.1, 0.5, f)
        line = smooth(0.018, 0.005, np.abs(u - mu)) * smooth(0.50, 0.58, f) * smooth(L + 0.0, L - 0.05, f)
        col = mix(col, nose_col, head * line * side * 0.9)
        # dark rims round the eyes
        er = m.eye_r
        col = mix(col, nose_col, head * smooth(er * 1.7, er * 1.05, info.dist(m.eye + getattr(m.eye_loft, "shift", V()))) * 0.7)
        ear = info.is_part("ear")
        col = mix(col, dark, ear * (0.0 if polar else 0.35))
        inner = ear * smooth(0.2, 0.7, N @ np.array(Hf.f[:]))
        col = mix(col, dark * 0.55 if not polar else muzzle * 0.9, inner * (0.7 if not polar else 0.3))
        col = mix(col, nose_col, info.is_part("nose") * 1.0)
        col = mix(col, claws, info.is_part("toes_claw") * 1.0)
        eye = info.is_part("eye")
        col = mix(col, srgb(18, 13, 11), eye * 1.0)
        col = mix(col, srgb(150, 150, 145), eye * (N[:, 2] > 0.55) * (N[:, 1] > 0.35) * 0.8)
        return col
    return coat


def bear_fur(polar=False):
    """Tuft length per texel: shaggy all over; longer on the neck and hump (brown bear), on belly and the back of the
    legs; the face, ears and paws stay smooth."""
    def fur(P, N, part, info):
        m = info.m
        Hf = m.head_frame
        z = P[:, 2]; y = P[:, 1]
        f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
        trunk = info.is_part("trunk"); legs = info.is_part("front", "hind"); head = info.is_part("head")
        L = np.zeros(len(P))
        if polar:
            L = np.where(trunk, 0.23, L)
            L = np.where(trunk & (N[:, 2] < -0.25), 0.31, L)
            L = np.where(legs, 0.24 * smooth(0.3, 0.6, z), L)
            L = np.where(legs & (N[:, 1] < -0.2), 0.33 * smooth(0.3, 0.6, z), L)
            L = np.where(head, 0.15 * smooth(0.28, 0.08, f), L)
        else:
            L = np.where(trunk, 0.25, L)
            L = np.where(trunk & (y > m.skel["Chest"].y - 0.35), 0.34, L)
            L = np.where(trunk & (N[:, 2] < -0.25), 0.3, L)
            L = np.where(legs, 0.23 * smooth(0.35, 0.7, z), L)
            L = np.where(legs & (N[:, 1] < -0.2), 0.3 * smooth(0.35, 0.7, z), L)
            L = np.where(head, 0.2 * smooth(0.34, 0.1, f), L)
        L = np.where(info.is_part("tail"), 0.18, L)
        return L * 0.82
    return fur
