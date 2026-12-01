"""Reindeer (Rangifer tarandus) on the vanilla deer rig.

Reference (wild reindeer, photos in WildFauna-ref/photos/reindeer, mainly 02, 09, 15): body depth about 0.4 of the
shoulder height, long thin legs with knobby joints and big hooves, level back with slightly raised withers, neck
carried low and forward (head top barely above the withers) with a pale mane under the throat, long head pointing
down-forward with a broad blunt muzzle, short rounded ears, short white tail.
Coat: grey-brown, darker along back and lower flanks, creamy neck/mane, white rump patch and belly line, grey-brown
legs with a white ring above the hooves, dark face.
Antlers (photos 02, 04, 09, 15): the long beam sweeps back and up from the skull and curls forward at the top into a
flattened end with several points; near the base a brow tine reaches forward over the face and ends in a small
upright shovel, above it the bez tine with a fork; a short spur points back half way up the beam. They sit on a bone
of their own (WF_BoneAntler on the head), which the mod scales: full size on the bull, small on the cow, none on calves.
"""
from wf.model import *

VANILLA = ("Deer", ["Deer_0"])
SHADE = 32.0


def make(S):
    m = Model(S)
    T = m.add
    # ---- trunk + neck (one loft, back to front)
    T(Loft("trunk", [
        sec(-0.895, 1.13, 1.01, 0.05),
        sec(-0.85, 1.175, 0.87, 0.14),
        sec(-0.72, 1.20, 0.75, 0.205, sq=2.3),
        sec(-0.52, 1.205, 0.70, 0.23, sq=2.3),
        sec(-0.26, 1.19, 0.675, 0.245, wide=0.45, sq=2.3),
        sec(0.00, 1.19, 0.645, 0.25, wide=0.42, sq=2.3),
        sec(0.20, 1.225, 0.625, 0.235, wide=0.42, sq=2.2),
        sec(0.37, 1.215, 0.66, 0.185, wide=0.45),
        Ring(V(0, 0.50, 0.99), 0.14, 0.185, 0.33, sq=1.9),
        Ring(V(0, 0.62, 1.035), 0.115, 0.145, 0.29, sq=1.8),          # the mane hangs below the neck
        Ring(V(0, 0.74, 1.085), 0.10, 0.12, 0.23, sq=1.8),
        Ring(V(0, 0.85, 1.13), 0.09, 0.115, 0.15),
    ], sides=10, chain=["Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Neck1", "Head"]))
    # ---- head: frame at the head joint, pointing down-forward
    H = Frame(S["Head"], -28.0)
    m.head_frame = H
    T(Loft("head", [
        H.ring(-0.09, 0.055, 0.055, 0.065, u=0.02),
        H.ring(0.02, 0.094, 0.10, 0.115, u=0.03),
        H.ring(0.12, 0.102, 0.094, 0.115, u=0.02, sq=2.2),             # broad, flat forehead
        H.ring(0.22, 0.08, 0.078, 0.098, u=0.0, sq=2.2),
        H.ring(0.31, 0.068, 0.064, 0.082, u=-0.012, sq=2.3),
        H.ring(0.385, 0.06, 0.054, 0.068, u=-0.02, sq=2.3),           # broad blunt muzzle, haired all over
    ], sides=8, ref=H.u, chain=["Head"]))
    # ---- hind leg (ref = forward: up = front, dn = back)
    T(Loft("hind", [
        Ring(V(-0.13, -0.50, 1.02), 0.08, 0.17, 0.17),
        Ring(V(-0.165, -0.51, 0.88), 0.10, 0.20, 0.19),
        Ring(V(-0.16, -0.53, 0.74), 0.085, 0.17, 0.15),
        Ring(V(-0.145, -0.60, 0.62), 0.058, 0.095, 0.085),
        Ring(V(-0.1315, -0.672, 0.49), 0.042, 0.045, 0.066),
        Ring(V(-0.133, -0.662, 0.42), 0.034, 0.036, 0.044),
        Ring(V(-0.134, -0.652, 0.30), 0.03, 0.032, 0.034),
        Ring(V(-0.137, -0.638, 0.20), 0.038, 0.04, 0.05),
        Ring(V(-0.14, -0.608, 0.12), 0.04, 0.04, 0.045),
        Ring(V(-0.142, -0.575, 0.07), 0.055, 0.066, 0.055),
        Ring(V(-0.142, -0.555, 0.0), 0.065, 0.09, 0.06, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Thigh", "L Calf", "L HorseLink", "L Foot", "L Toe0"]))
    # ---- front leg
    T(Loft("front", [
        Ring(V(-0.14, 0.27, 1.02), 0.07, 0.12, 0.13),
        Ring(V(-0.175, 0.27, 0.84), 0.085, 0.13, 0.15),
        Ring(V(-0.165, 0.255, 0.66), 0.07, 0.095, 0.12),
        Ring(V(-0.16, 0.26, 0.54), 0.048, 0.06, 0.065),
        Ring(V(-0.16, 0.262, 0.42), 0.04, 0.045, 0.045),
        Ring(V(-0.16, 0.266, 0.33), 0.042, 0.05, 0.04),
        Ring(V(-0.16, 0.26, 0.21), 0.03, 0.032, 0.032),
        Ring(V(-0.16, 0.262, 0.10), 0.038, 0.04, 0.05),
        Ring(V(-0.16, 0.285, 0.06), 0.055, 0.066, 0.055),
        Ring(V(-0.16, 0.30, 0.0), 0.065, 0.09, 0.06, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Clavicle", "L UpperArm", "L Forearm", "L Hand", "L Finger0"]))
    # ---- tail
    T(Loft("tail", [
        Ring(V(0, -0.85, 1.13), 0.04, 0.03, 0.04),
        Ring(V(0, -0.905, 1.085), 0.045, 0.025, 0.035),
        Ring(V(0, -0.925, 1.00), 0.022, 0.015, 0.02),
    ], sides=6, ref=Y, chain=["Tail"]))
    # ---- ear: short, rounded, held out sideways
    eb = H.at(-0.005, 0.11, -0.068); et = H.at(-0.085, 0.215, -0.15)
    d = (et - eb)
    T(Loft("ear", [
        Ring(eb, 0.03, pts=[(-0.024, 0), (0, -0.022), (0.024, 0), (0, 0.012)]),
        Ring(eb + d * 0.45, 0.05, pts=[(-0.032, 0), (0, -0.02), (0.032, 0), (0, -0.004)]),
        Ring(eb + d * 0.85, 0.035, pts=[(-0.022, 0), (0, -0.014), (0.022, 0), (0, -0.003)]),
        Ring(et, 0.008, pts=[(-0.008, 0), (0, -0.005), (0.008, 0), (0, 0.001)]),
    ], sides=4, ref=H.f, side='L', chain=["L Ear"]))
    # ---- eye
    ey = H.at(0.14, 0.072, -0.078)
    m.eye = ey
    m.eye_loft = m.add_loose(Loft("eye", [
        Ring(ey, 0.02, 0.015, 0.015, n=(-1, 0, 0)), Ring(ey + V(-0.012, 0, 0), 0.016, 0.012, 0.012, n=(-1, 0, 0)), Ring(ey + V(-0.016, 0, 0), 0.005, 0.004, 0.004, n=(-1, 0, 0)),
    ], sides=6, side='L', chain=["Head"], cap0=False))
    # ---- antlers
    ab = H.at(0.035, 0.085)                                             # between the pedicles, inside the skull
    m.own_bones.append(("WF_BoneAntler", "Head", ab, ab + V(0, 0, 0.1)))
    B = H.at(0.035, 0.092, -0.048)
    m.antler_base = B
    K = ANTLER_SIZE

    def A(dx, dy, dz):
        return B + V(dx, dy, dz) * K

    def tine(name, pts, r0, r1, broad=None, wide=1.0):
        """A tapering tube through pts (offsets from the pedicle); broad = per point widening in the sagittal plane,
        wide = how far the antlers spread sideways."""
        n = len(pts); rings = []
        for i, q in enumerate(pts):
            r = r0 + (r1 - r0) * (i / (n - 1.0)) ** 0.8
            b = broad[i] if broad else 1.0
            rings.append(Ring(A(q[0] * wide, q[1], q[2]), r * b, r, r))
        l = Loft(name, rings, sides=8, ref=X, side='L', chain=["WF_BoneAntler"], group="antler")
        l.snap = False
        l.spacing = 0.045; l.dense_sides = 8
        m.add_loose(l)

    # main beam: back and up, then forward into the flattened top
    tine("beam", [(0, 0, -0.02), (-0.02, -0.07, 0.07), (-0.065, -0.165, 0.19), (-0.125, -0.225, 0.34), (-0.175, -0.24, 0.50),
                  (-0.20, -0.205, 0.64), (-0.205, -0.12, 0.745), (-0.195, -0.02, 0.80), (-0.18, 0.08, 0.825)],
         0.03, 0.013, broad=[1, 1, 1, 1, 1, 1.15, 1.7, 2.0, 0.8], wide=1.55)
    # points of the top
    tine("top1", [(-0.20, -0.20, 0.62), (-0.215, -0.29, 0.74), (-0.215, -0.335, 0.87)], 0.015, 0.004, wide=1.55)
    tine("top2", [(-0.205, -0.125, 0.73), (-0.215, -0.17, 0.87), (-0.21, -0.185, 0.99)], 0.015, 0.004, wide=1.55)
    tine("top3", [(-0.195, -0.03, 0.79), (-0.20, -0.045, 0.92), (-0.195, -0.03, 1.02)], 0.014, 0.004, wide=1.55)
    tine("top4", [(-0.185, 0.06, 0.82), (-0.18, 0.11, 0.90), (-0.17, 0.17, 0.95)], 0.012, 0.004, wide=1.55)
    # spur at the back of the beam
    tine("spur", [(-0.14, -0.225, 0.40), (-0.155, -0.31, 0.44), (-0.16, -0.375, 0.50)], 0.013, 0.004, wide=1.55)
    # bez tine: forward and outward above the brow tine, forked
    tine("bez", [(-0.02, -0.06, 0.06), (-0.055, 0.04, 0.14), (-0.095, 0.17, 0.19), (-0.115, 0.27, 0.27)], 0.017, 0.004, wide=1.3)
    tine("bez2", [(-0.09, 0.15, 0.185), (-0.115, 0.25, 0.17), (-0.125, 0.32, 0.19)], 0.012, 0.004, wide=1.3)
    # brow tine: low over the face, ending in an upright shovel with points
    tine("brow", [(0.0, -0.01, 0.0), (0.008, 0.11, 0.005), (0.016, 0.22, -0.03), (0.02, 0.30, -0.06), (0.02, 0.36, -0.075)],
         0.016, 0.006, broad=[1, 1, 1.6, 3.6, 1.2])
    tine("brow2", [(0.02, 0.29, -0.04), (0.02, 0.34, 0.01), (0.02, 0.37, 0.05)], 0.008, 0.003)
    tine("brow3", [(0.02, 0.30, -0.075), (0.02, 0.35, -0.11), (0.02, 0.39, -0.125)], 0.008, 0.003)
    m.extra = {"antler": H.at(0.05, 0.14), "trophy": V(0, 0.60, 1.03), "nose": H.at(0.4, -0.03)}
    return m


BODY = srgb(120, 106, 92); BACK = srgb(88, 76, 66); MANE = srgb(206, 199, 184); BELLY = srgb(182, 173, 158)
LEG = srgb(82, 70, 61); SOCK = srgb(196, 190, 178); HOOF = srgb(26, 23, 21); RUMP = srgb(214, 208, 196)
FACE = srgb(84, 70, 60); MUZZLE = srgb(132, 119, 106); NOSE = srgb(24, 21, 20); EYE = srgb(14, 11, 10)
ANTLER = srgb(176, 152, 114); ANTLER_DARK = srgb(104, 80, 56); ANTLER_TIP = srgb(222, 208, 182)
ANTLER_SIZE = 0.85                                                      # 1 = a record bull


def coat(P, N, part, info):
    m = info.m
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    nz = N[:, 2]
    col = np.tile(BODY, (len(P), 1))
    trunk = info.is_part("trunk")
    # back darker, dark band along the lower flank, pale belly line
    col = mix(col, BACK, smooth(1.06, 1.18, z) * trunk * 0.8)
    col = mix(col, BACK, smooth(0.92, 0.82, z) * trunk * smooth(0.36, 0.2, y) * 0.75)
    col = mix(col, BELLY, smooth(0.74, 0.68, z) * trunk * smooth(-0.1, -0.5, nz))
    # creamy neck and mane, rump patch, tail
    neck = smooth(0.34, 0.50, y) * trunk
    col = mix(col, MANE, neck * (0.5 + 0.5 * smooth(1.08, 0.92, z)))
    col = mix(col, RUMP, smooth(-0.80, -0.87, y) * smooth(1.16, 1.06, z) * trunk)
    col = mix(col, RUMP, info.is_part("tail") * 1.0)
    # legs: grey-brown, darker lower down, white ring above the black hoof
    legs = info.is_part("hind", "front")
    col = mix(col, LEG, legs * smooth(0.80, 0.55, z))
    col = mix(col, SOCK, legs * smooth(0.15, 0.115, z) * smooth(0.058, 0.075, z))
    col = mix(col, HOOF, legs * smooth(0.068, 0.058, z))
    # head: dark face, greyer muzzle, black nose, pale eye ring
    head = info.is_part("head")
    f = (P - np.array(m.head_frame.o[:])) @ np.array(m.head_frame.f[:])
    u = (P - np.array(m.head_frame.o[:])) @ np.array(m.head_frame.u[:])
    col = mix(col, MANE, head * 0.75)                                   # behind the jaw the head carries on the neck
    col = mix(col, FACE, head * smooth(0.0, 0.15, f + u * 0.4))          # dark face, starting higher on the forehead
    col = mix(col, MUZZLE, head * smooth(0.27, 0.35, f))
    col = mix(col, MANE * 0.95, head * smooth(0.345, 0.385, f) * smooth(0.01, -0.03, u) * 0.8)   # pale lips and chin
    nostril = smooth(0.017, 0.008, np.linalg.norm(P - np.array(m.head_frame.at(0.40, -0.004, -0.036)[:]), axis=1))
    col = mix(col, NOSE, head * nostril)
    col = mix(col, MUZZLE * 1.1, head * smooth(0.05, 0.025, info.dist(m.eye + getattr(m.eye_loft, "shift", V()))) * 0.55)
    ear = info.is_part("ear")
    col = mix(col, BODY * 0.85, ear * 1.0)
    col = mix(col, MANE * 0.85, ear * smooth(0.2, 0.7, N @ np.array(m.head_frame.f[:])) * 0.8)
    eye = info.is_part("eye")
    col = mix(col, EYE, eye * 1.0)
    col = mix(col, srgb(200, 200, 195), eye * (N[:, 2] > 0.35) * (N[:, 1] > 0.2) * 0.9)
    # antlers: stained bone, darker towards the burr and in the grain, the points rubbed pale
    ant = info.is_part("antler")
    b = np.array(m.antler_base[:])
    far = np.linalg.norm(P - b, axis=1) / ANTLER_SIZE
    bone = mix(np.tile(ANTLER, (len(P), 1)), ANTLER_DARK, smooth(0.16, 0.02, far) * 0.7)
    bone = mix(bone, ANTLER_DARK, smooth(0.45, 0.75, vnoise(P * np.array([60.0, 14.0, 14.0]))) * 0.45)
    bone = mix(bone, ANTLER_TIP, smooth(0.62, 0.95, far) * 0.6)
    bone = mix(bone, ANTLER_TIP, smooth(0.30, 0.42, P[:, 1] - b[1]) * 0.6)          # brow and bez points
    col = np.where((ant > 0.5)[:, None], bone, col)
    return col


def fur(P, N, part, info):
    """Tuft length per texel: short dense coat, the long pale mane under the neck, a fluffy rump."""
    y = P[:, 1]
    trunk = info.is_part("trunk")
    L = np.zeros(len(P))
    L = np.where(trunk, 0.05, L)
    L = np.where(trunk & (y < -0.72), 0.065, L)
    L = np.where(trunk & (y > 0.36), 0.07, L)
    L = np.where(trunk & (y > 0.36) & (N[:, 2] < 0.1), 0.125, L)
    L = np.where(info.is_part("tail"), 0.05, L)
    return L


FUR_SPACING = 0.6
