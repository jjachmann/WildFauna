"""Roe deer and red deer on the vanilla deer rig (upright neck, unlike the reindeer).

Roe deer (Capreolus capreolus; photos roedeer 01, 03, 04, 05): small and slender, long thin legs, level back a little
higher over the rump, slim upright neck, short head with a black nose and white chin, very large ears, no visible
tail, pale rump patch. Summer coat foxy red, face greyer.

Red deer (Cervus elaphus; photos reddeer 02, 03, 05, 07, 13): big and deep-chested, the stag with a thick neck and a
shaggy dark mane, long head, large ears, short tail in a buff rump patch that is edged dark. Red-brown body,
grey-brown legs and face.

The antlers are the vanilla deer's (scaled by the mod); the anchor sits where the rig carries them.
"""
from wf.model import *

VANILLA = ("Deer", ["Deer_0"])


def make_deer(S, red=False):
    m = Model(S)
    T = m.add
    k = 1.08 if red else 0.84                       # limb thickness
    if red:
        trunk = [
            sec(-0.90, 1.27, 1.05, 0.06),
            sec(-0.85, 1.33, 0.92, 0.15),
            sec(-0.72, 1.37, 0.80, 0.215, sq=2.2),
            sec(-0.50, 1.375, 0.73, 0.24, sq=2.2),
            sec(-0.25, 1.36, 0.70, 0.25, wide=0.45, sq=2.2),
            sec(0.00, 1.35, 0.68, 0.255, wide=0.42, sq=2.2),
            sec(0.20, 1.385, 0.67, 0.245, wide=0.42, sq=2.2),
            sec(0.36, 1.39, 0.72, 0.20, wide=0.45),
            Ring(V(0, 0.50, 1.12), 0.16, 0.30, 0.36, sq=1.9),
            Ring(V(0, 0.62, 1.27), 0.135, 0.21, 0.30, sq=1.8),          # the mane hangs under the neck
            Ring(V(0, 0.73, 1.40), 0.115, 0.16, 0.22, sq=1.8),
            Ring(V(0, 0.83, 1.52), 0.10, 0.13, 0.15),
        ]
    else:
        trunk = [
            sec(-0.89, 1.30, 1.10, 0.05),
            sec(-0.84, 1.35, 0.96, 0.13),
            sec(-0.72, 1.375, 0.85, 0.185),
            sec(-0.50, 1.37, 0.79, 0.205),
            sec(-0.25, 1.35, 0.76, 0.215, wide=0.45),
            sec(0.00, 1.34, 0.745, 0.22, wide=0.42),
            sec(0.20, 1.36, 0.74, 0.21, wide=0.42),
            sec(0.36, 1.37, 0.78, 0.17, wide=0.45),
            Ring(V(0, 0.50, 1.14), 0.12, 0.22, 0.27),
            Ring(V(0, 0.62, 1.28), 0.095, 0.15, 0.19),
            Ring(V(0, 0.73, 1.41), 0.08, 0.115, 0.14),
            Ring(V(0, 0.825, 1.51), 0.072, 0.10, 0.105),
        ]
    T(Loft("trunk", trunk, sides=10, chain=["Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Neck1", "Head"]))
    # ---- head
    H = Frame(S["Head"], -16.0)
    m.head_frame = H
    L = 0.47 if red else 0.37
    m.head_len = L
    s = L / 0.38
    w = 1.12 if red else 1.0
    T(Loft("head", [
        H.ring(-0.10, 0.06 * w, 0.07, 0.08),
        H.ring(0.03, 0.10 * w, 0.16, 0.125 * w),
        H.ring(0.13 * s, 0.098 * w, 0.135, 0.12 * w, sq=2.1),
        H.ring(0.24 * s, 0.07 * w, 0.088, 0.098 * w, u=-0.01),
        H.ring(0.33 * s, 0.054 * w, 0.06, 0.07 * w, u=-0.02, sq=2.2),
        H.ring(0.38 * s, 0.046 * w, 0.048, 0.054 * w, u=-0.025, sq=2.2),
    ], sides=8, ref=H.u, chain=["Head"]))
    T(Loft("nose", [
        H.ring(L - 0.035, 0.036 * w, 0.03, 0.03, u=-0.005),
        H.ring(L + 0.0, 0.04 * w, 0.034, 0.034, u=-0.012),
        H.ring(L + 0.02, 0.03 * w, 0.024, 0.024, u=-0.016),
    ], sides=8, ref=H.u, chain=["Head"], blend=0.01))
    m.nose = H.at(L + 0.02, -0.016)
    # ---- legs (ref = forward: up = towards the nose, dn = towards the tail)
    stifle, hock, fet = S["L Calf"], S["L HorseLink"], S["L Foot"]
    T(Loft("hind", [
        Ring(V(-0.12, stifle.y + 0.03, 1.16), 0.07 * k, 0.15, 0.15),
        Ring(V(-0.155, stifle.y + 0.02, 0.95), 0.095 * k, 0.20 * k, 0.19 * k),
        Ring(stifle + V(-0.02, 0, 0.03), 0.085 * k, 0.17 * k, 0.15 * k),
        Ring(stifle.lerp(hock, 0.55), 0.056 * k, 0.09 * k, 0.085 * k),
        Ring(hock + V(0, 0.03, -0.02), 0.042 * k, 0.045 * k, 0.064 * k),
        Ring(hock.lerp(fet, 0.3) + V(0, 0.02, 0), 0.033 * k, 0.035 * k, 0.042 * k),
        Ring(hock.lerp(fet, 0.7), 0.029 * k, 0.031 * k, 0.033 * k),
        Ring(fet + V(0, 0, 0.02), 0.035 * k, 0.037 * k, 0.045 * k),
        Ring(V(fet.x, fet.y + 0.03, 0.11), 0.035 * k, 0.036 * k, 0.04 * k),
        Ring(V(fet.x, fet.y + 0.06, 0.06), 0.047 * k, 0.058 * k, 0.047 * k),
        Ring(V(fet.x, fet.y + 0.08, 0.0), 0.054 * k, 0.074 * k, 0.05 * k, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Thigh", "L Calf", "L HorseLink", "L Foot", "L Toe0"]))
    T(Loft("front", [
        Ring(V(-0.13, 0.27, 1.15), 0.065 * k, 0.12, 0.13),
        Ring(V(-0.17, 0.27, 0.92), 0.085 * k, 0.14 * k, 0.15 * k),
        Ring(V(-0.165, 0.26, 0.73), 0.065 * k, 0.09 * k, 0.115 * k),
        Ring(V(-0.16, 0.26, 0.58), 0.045 * k, 0.055 * k, 0.06 * k),
        Ring(V(-0.16, 0.262, 0.44), 0.038 * k, 0.042 * k, 0.042 * k),
        Ring(V(-0.16, 0.265, 0.34), 0.03 * k, 0.032 * k, 0.032 * k),
        Ring(V(-0.16, 0.26, 0.21), 0.027 * k, 0.029 * k, 0.029 * k),
        Ring(V(-0.16, 0.262, 0.12), 0.034 * k, 0.036 * k, 0.042 * k),
        Ring(V(-0.16, 0.285, 0.06), 0.047 * k, 0.058 * k, 0.047 * k),
        Ring(V(-0.16, 0.30, 0.0), 0.054 * k, 0.074 * k, 0.05 * k, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Clavicle", "L UpperArm", "L Forearm", "L Hand", "L Finger0"]))
    # ---- tail: a short one on the red deer, a mere stub on the roe
    if red:
        T(Loft("tail", [
            Ring(V(0, -0.86, 1.27), 0.045, 0.035, 0.045),
            Ring(V(0, -0.925, 1.21), 0.045, 0.03, 0.04),
            Ring(V(0, -0.945, 1.10), 0.025, 0.018, 0.022),
        ], sides=6, ref=Y, chain=["Tail"]))
    else:
        T(Loft("tail", [
            Ring(V(0, -0.85, 1.29), 0.035, 0.028, 0.035),
            Ring(V(0, -0.905, 1.25), 0.03, 0.022, 0.028),
        ], sides=6, ref=Y, chain=["Tail"]))
    # ---- ears: large, held up and out
    el = 0.2 if red else 0.21
    eb = H.at(0.02, 0.125, -0.085 * w)
    et = eb + (H.u * 0.75 - H.f * 0.35 + V(-0.5, 0, 0)).normalized() * el
    d = et - eb
    ew = 0.05 if red else 0.048
    T(Loft("ear", [
        Ring(eb - d * 0.12, ew, pts=[(-ew * 0.6, 0), (0, -ew * 0.5), (ew * 0.6, 0), (0, ew * 0.3)]),
        Ring(eb + d * 0.35, ew, pts=[(-ew, 0), (0, -ew * 0.55), (ew, 0), (0, -ew * 0.08)]),
        Ring(eb + d * 0.75, ew, pts=[(-ew * 0.8, 0), (0, -ew * 0.4), (ew * 0.8, 0), (0, -ew * 0.06)]),
        Ring(et, 0.01, pts=[(-ew * 0.2, 0), (0, -ew * 0.14), (ew * 0.2, 0), (0, 0.001)]),
    ], sides=4, ref=(H.f + V(-0.8, 0, 0)).normalized(), side='L', chain=["L Ear"]))
    # ---- eye where the rig has it
    e = S["Eye L"]
    ey = V(-abs(e.x) - 0.004, e.y - 0.01, e.z - 0.015)
    m.eye = ey
    r = 0.021 if red else 0.02
    m.eye_r = r
    out = V(-1, 0.25, 0.1).normalized()
    m.eye_loft = m.add_loose(Loft("eye", [
        Ring(ey, r, r * 0.8, r * 0.8, n=out), Ring(ey + out * r * 0.5, r * 0.8, r * 0.62, r * 0.62, n=out), Ring(ey + out * r * 0.72, r * 0.25, r * 0.2, r * 0.2, n=out),
    ], sides=8, side='L', chain=["Head"], cap0=False, dome=0.0))
    a = S["Antlers 01"]
    m.bald = ["nose"]
    m.extra = {"antler": V(0, a.y, a.z - 0.025), "trophy": V(0, 0.55, 1.20), "nose": m.nose}
    return m


HOOF = srgb(26, 23, 21); NOSE = srgb(22, 19, 18); EYE = srgb(14, 11, 10)


def deer_coat(red=False):
    if red:
        BODY = srgb(150, 84, 48); BACK = srgb(118, 62, 36); BELLY = srgb(132, 90, 60); MANE = srgb(84, 54, 38)
        RUMP = srgb(214, 182, 136); RIM = srgb(62, 38, 26); LEG = srgb(104, 78, 60); FACE = srgb(122, 92, 70)
    else:
        BODY = srgb(164, 94, 50); BACK = srgb(140, 76, 40); BELLY = srgb(196, 150, 104); MANE = BODY
        RUMP = srgb(226, 214, 192); RIM = BACK; LEG = srgb(170, 112, 66); FACE = srgb(128, 104, 86)
    PALE = srgb(226, 218, 204)

    def coat(P, N, part, info):
        m = info.m
        Hf = m.head_frame; L = m.head_len
        x, y, z = P[:, 0], P[:, 1], P[:, 2]
        nz = N[:, 2]
        col = np.tile(BODY, (len(P), 1))
        trunk = info.is_part("trunk")
        legs = info.is_part("hind", "front")
        body = trunk + legs
        col = mix(col, BACK, body * smooth(1.2, 1.36, z) * smooth(0.5, 0.3, y) * 0.75)
        col = mix(col, BELLY, body * smooth(0.86, 0.74, z) * smooth(0.0, -0.5, nz) * 0.85)
        neck = trunk * smooth(0.34, 0.5, y)
        if red:
            col = mix(col, MANE, neck * (0.55 + 0.35 * smooth(1.25, 1.0, z - (y - 0.5) * 1.1)))     # the stag's dark mane
            rump = trunk * smooth(-0.76, -0.86, y) * smooth(0.98, 1.08, z)
            col = mix(col, RIM, trunk * smooth(-0.66, -0.78, y) * smooth(0.98, 1.1, z) * 0.6)
            col = mix(col, RUMP, rump)
            col = mix(col, RIM, info.is_part("tail") * 0.35)
            col = mix(col, RUMP, info.is_part("tail") * smooth(0.0, -0.4, N[:, 1]) * 0.8)
        else:
            col = mix(col, RUMP, trunk * smooth(-0.80, -0.87, y) * smooth(1.02, 1.12, z) * 0.9)
            col = mix(col, RUMP, info.is_part("tail") * 0.9)
            col = mix(col, PALE, neck * smooth(1.2, 1.3, z) * smooth(0.5, 1.0, np.abs(N[:, 1])) * 0.0)
        # legs: paler and greyer lower down, black hooves
        col = mix(col, LEG, legs * smooth(0.85, 0.5, z))
        col = mix(col, HOOF, legs * smooth(0.062, 0.05, z))
        # head: greyer face, dark muzzle band, black nose, white chin
        head = info.is_part("head")
        f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
        u = (P - np.array(Hf.o[:])) @ np.array(Hf.u[:])
        col = mix(col, FACE, head * smooth(0.02, 0.14, f) * 0.85)
        col = mix(col, FACE * 0.62, head * smooth(L - 0.14, L - 0.07, f) * smooth(-0.02, 0.01, u) * 0.8)
        col = mix(col, PALE, head * smooth(L - 0.12, L - 0.04, f) * smooth(-0.015, -0.04, u) * (0.95 if not red else 0.5))
        col = mix(col, PALE, head * smooth(0.06, 0.035, info.dist(m.eye + getattr(m.eye_loft, "shift", V()))) * 0.3)
        col = mix(col, NOSE, info.is_part("nose") * 1.0)
        ear = info.is_part("ear")
        fwd = N @ np.array(Hf.f[:])
        col = mix(col, BODY * 0.8, ear * 1.0)
        col = mix(col, PALE * 0.92, ear * smooth(0.15, 0.6, fwd) * 0.85)
        eye = info.is_part("eye")
        col = mix(col, EYE, eye * 1.0)
        col = mix(col, srgb(200, 200, 195), eye * (N[:, 2] > 0.4) * (N[:, 1] > 0.2) * 0.9)
        return col
    return coat


def deer_fur(red=False):
    def fur(P, N, part, info):
        y = P[:, 1]
        trunk = info.is_part("trunk")
        L = np.zeros(len(P))
        if red:
            L = np.where(trunk, 0.05, L)
            L = np.where(trunk & (y > 0.36), 0.085, L)
            L = np.where(trunk & (y > 0.36) & (N[:, 2] < 0.1), 0.125, L)
            L = np.where(trunk & (y < -0.74), 0.06, L)
            L = np.where(info.is_part("tail"), 0.05, L)
        else:
            L = np.where(trunk, 0.042, L)
            L = np.where(trunk & (y < -0.76), 0.055, L)
        return L
    return fur


def deer_coat_young(red=False):
    """Fawns and calves: the adult coat with rows of white spots along back and flanks, no mane."""
    from wf.model import _hash3
    adult = deer_coat(red)
    PALE = srgb(232, 224, 208)
    BODY = srgb(150, 84, 48) if red else srgb(160, 96, 54)

    def coat(P, N, part, info):
        col = adult(P, N, part, info)
        trunk = info.is_part("trunk")
        y = P[:, 1]; z = P[:, 2]
        if red:
            col = mix(col, BODY, trunk * smooth(0.3, 0.45, y) * 0.8)          # calves have no dark mane yet
        c = 0.1
        g = np.floor(P / c).astype(np.int64)
        jit = np.stack([_hash3(g[:, 0], g[:, 1], g[:, 2] + k) for k in (11, 23, 37)], axis=1) - 0.5
        d = np.linalg.norm(P - (g + 0.5 + jit * 0.55) * c, axis=1)
        on = _hash3(g[:, 0] + 5, g[:, 1] + 9, g[:, 2] + 3) > 0.3
        spot = smooth(0.04, 0.024, d) * on
        col = mix(col, PALE, trunk * spot * smooth(0.98, 1.08, z) * smooth(0.42, 0.3, y) * smooth(-0.84, -0.74, y) * 0.9)
        return col
    return coat

