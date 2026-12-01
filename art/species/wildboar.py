"""Wild boar (Sus scrofa) on the vanilla boar rig.

Reference (photos wildboar 09, 10, 18, 19): a wedge - the huge head makes up about a third of the animal and runs
without a visible neck into high, massive shoulders; the back slopes from the withers (crest of long bristles) to
lower, narrower hindquarters; short thin legs under a deep body; long straight snout with a flat disc, small eyes,
erect hairy ears, short tusks curving up from the lower jaw, straight thin tail with a tassel. Coat: coarse dark
grey-brown bristles, grizzled paler on flanks and cheeks, black legs, ears and snout.
"""
from wf.model import *

VANILLA = ("Boar", ["Boar_5"])
TRIS = 12000
FUR_SPACING = 0.6
FUR_LIFT = 20.0


def make(S):
    m = Model(S)
    T = m.add
    head = S["Head"]
    T(Loft("trunk", [
        sec(-0.62, 0.80, 0.54, 0.05),
        sec(-0.56, 0.88, 0.43, 0.15),
        sec(-0.40, 0.93, 0.37, 0.215, sq=2.2),
        sec(-0.16, 0.965, 0.335, 0.24, wide=0.45, sq=2.2),
        sec(0.07, 1.01, 0.32, 0.25, wide=0.45, sq=2.2),
        sec(0.27, 1.045, 0.33, 0.245, wide=0.48, sq=2.2),            # withers
        sec(0.42, 1.02, 0.37, 0.225, wide=0.5),
        sec(head.y - 0.02, 0.975, 0.42, 0.20, wide=0.5),
        sec(head.y + 0.10, 0.94, 0.47, 0.18, wide=0.5),
    ], sides=10, chain=["Pelvis", "Spine", "Spine1", "Spine2", "Neck", "Head"], blend=0.12))
    H = Frame(head, -27.0)
    m.head_frame = H
    L = 0.58
    m.head_len = L
    T(Loft("head", [
        H.ring(-0.14, 0.13, 0.15, 0.15),
        H.ring(0.02, 0.185, 0.215, 0.20, sq=2.1),
        H.ring(0.16, 0.172, 0.185, 0.185, sq=2.1),
        H.ring(0.30, 0.125, 0.125, 0.14),
        H.ring(0.42, 0.09, 0.085, 0.105, u=-0.008),
        H.ring(0.52, 0.074, 0.07, 0.082, u=-0.012),
        H.ring(L - 0.01, 0.066, 0.064, 0.07, u=-0.014, sq=2.2),
    ], sides=8, ref=H.u, chain=["Head"], dome=0.4, blend=0.09))
    # the snout disc
    T(Loft("nose", [
        H.ring(L - 0.03, 0.066, 0.064, 0.07, u=-0.014, sq=2.2),
        H.ring(L + 0.012, 0.074, 0.072, 0.076, u=-0.014, sq=2.2),
        H.ring(L + 0.03, 0.07, 0.068, 0.072, u=-0.014, sq=2.2),
    ], sides=8, ref=H.u, chain=["Head"], dome=0.25, blend=0.012))
    m.nose = H.at(L + 0.04, -0.014)
    # ---- legs: short and thin under the deep body (ref = forward)
    hip, stifle, hock, fet = S["L Thigh"], S["L Calf"], S["L HorseLink"], S["L Foot"]
    T(Loft("hind", [
        Ring(V(-0.13, hip.y, 0.80), 0.10, 0.19, 0.18),
        Ring(V(-0.165, stifle.y + 0.01, 0.60), 0.105, 0.17, 0.16),
        Ring(stifle.lerp(hock, 0.5) + V(-0.005, 0.01, 0), 0.07, 0.085, 0.09),
        Ring(hock + V(0, 0.01, 0), 0.046, 0.046, 0.06),
        Ring(hock.lerp(fet, 0.6), 0.036, 0.036, 0.04),
        Ring(fet + V(0, 0, -0.04), 0.036, 0.038, 0.04),
        Ring(V(fet.x, fet.y + 0.02, 0.06), 0.046, 0.055, 0.045),
        Ring(V(fet.x, fet.y + 0.03, 0.0), 0.05, 0.066, 0.046, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Thigh", "L Calf", "L HorseLink", "L Foot", "L Toe0"], blend=0.07))
    ua, fa, hand = S["L UpperArm"], S["L Forearm"], S["L Hand"]
    T(Loft("front", [
        Ring(V(-0.15, ua.y + 0.01, 0.82), 0.10, 0.15, 0.16),
        Ring(V(-0.185, ua.y, 0.58), 0.105, 0.14, 0.15),
        Ring(V(ua.x, ua.y, 0.38), 0.07, 0.075, 0.085),
        Ring(V(ua.x, ua.y, 0.26), 0.045, 0.046, 0.05),
        Ring(V(fa.x, fa.y, 0.16), 0.036, 0.037, 0.038),
        Ring(V(hand.x, hand.y, 0.10), 0.036, 0.038, 0.04),
        Ring(V(hand.x, hand.y + 0.02, 0.06), 0.046, 0.055, 0.045),
        Ring(V(hand.x, hand.y + 0.03, 0.0), 0.05, 0.066, 0.046, n=(0, 0, -1)),
    ], sides=6, ref=Y, side='L', chain=["L Clavicle", "L UpperArm", "L Forearm", "L Hand", "L Finger0"], blend=0.07))
    # ---- tail: thin, hanging, with a tassel
    t1, t2, t3 = S["Tail01"], S["Tail02"], S["Tail03"]
    T(Loft("tail", [
        Ring(V(0, t1.y + 0.03, t1.z - 0.02), 0.03, 0.03, 0.03),
        Ring(t2 + V(0, -0.01, 0.03), 0.02, 0.02, 0.02),
        Ring(t3 + V(0, 0, 0.05), 0.018, 0.018, 0.018),
        Ring(t3 + V(0, 0.005, -0.03), 0.03, 0.03, 0.03),
        Ring(t3 + V(0, 0.01, -0.10), 0.012, 0.012, 0.012),
    ], sides=6, ref=Y, chain=["Tail01", "Tail02", "Tail03"], blend=0.02))
    # ---- ears: erect, triangular, hairy
    eb = H.at(0.0, 0.17, -0.125); et = H.at(-0.07, 0.35, -0.19)
    d = et - eb
    T(Loft("ear", [
        Ring(eb - d * 0.15, 0.06, pts=[(-0.05, 0), (0, -0.045), (0.05, 0), (0, 0.03)]),
        Ring(eb + d * 0.35, 0.06, pts=[(-0.062, 0), (0, -0.04), (0.062, 0), (0, -0.004)]),
        Ring(eb + d * 0.75, 0.04, pts=[(-0.04, 0), (0, -0.026), (0.04, 0), (0, -0.004)]),
        Ring(et, 0.01, pts=[(-0.008, 0), (0, -0.008), (0.008, 0), (0, 0.001)]),
    ], sides=4, ref=(H.f + V(-0.8, 0, 0)).normalized(), side='L', chain=["L Ear"]))
    # ---- small eyes, high on the head
    e = S["Eye L"]
    ey = V(-abs(e.x) - 0.06, e.y - 0.03, e.z + 0.02)
    m.eye = ey; m.eye_r = 0.016
    out = V(-0.9, 0.35, 0.2).normalized(); r = m.eye_r
    m.eye_loft = m.add_loose(Loft("eye", [
        Ring(ey, r, r * 0.8, r * 0.8, n=out), Ring(ey + out * r * 0.5, r * 0.8, r * 0.62, r * 0.62, n=out), Ring(ey + out * r * 0.72, r * 0.25, r * 0.2, r * 0.2, n=out),
    ], sides=8, side='L', chain=["Head"], cap0=False, dome=0.0))
    # ---- tusks: from the lower jaw, curving up and out
    tb = H.at(0.40, -0.075, -0.07)
    tusk = Loft("tusk", [
        Ring(tb, 0.017, 0.017, 0.017),
        Ring(tb + V(-0.022, 0.012, 0.035), 0.014, 0.014, 0.014),
        Ring(tb + V(-0.034, 0.0, 0.075), 0.009, 0.009, 0.009),
        Ring(tb + V(-0.036, -0.018, 0.105), 0.002, 0.002, 0.002),
    ], sides=6, ref=Y, side='L', chain=["Head"], cap0=False, dome=0.0)
    tusk.snap = False
    m.add_loose(tusk)
    m.bald = ["nose", "tusk"]
    m.extra = {"antler": H.at(0.05, 0.2), "trophy": V(0, head.y - 0.12, 0.72), "nose": m.nose}
    return m


BODY = srgb(84, 70, 58); DARK = srgb(40, 33, 29); PALE = srgb(128, 112, 94); SNOUT = srgb(70, 54, 50)
IVORY = srgb(214, 200, 168); EYE = srgb(16, 12, 10)


def coat(P, N, part, info):
    m = info.m
    Hf = m.head_frame; L = m.head_len
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    col = np.tile(BODY, (len(P), 1))
    trunk = info.is_part("trunk"); legs = info.is_part("hind", "front")
    body = trunk + legs
    # grizzled: paler bristle tips on the flanks, dark crest and back, black legs and belly
    col = mix(col, PALE, body * smooth(0.5, 0.75, z) * smooth(0.98, 0.84, z) * 0.55 * vnoise(P * 26.0))
    col = mix(col, DARK, body * smooth(0.9, 1.02, z) * 0.6)
    col = mix(col, DARK, body * smooth(0.5, 0.3, z) * 0.9)
    head = info.is_part("head")
    f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
    u = (P - np.array(Hf.o[:])) @ np.array(Hf.u[:])
    col = mix(col, PALE, head * smooth(0.02, 0.12, f) * smooth(0.36, 0.2, f) * smooth(0.02, -0.08, u) * 0.6)     # pale cheeks
    col = mix(col, DARK, head * smooth(0.3, 0.5, f) * 0.75)                                                     # dark snout
    col = mix(col, DARK, head * smooth(m.eye_r * 2.2, m.eye_r * 1.1, info.dist(m.eye + getattr(m.eye_loft, "shift", V()))) * 0.7)
    col = mix(col, SNOUT, info.is_part("nose") * 1.0)
    # nostrils
    nd = np.minimum(np.linalg.norm(P - np.array(Hf.at(L + 0.035, -0.012, -0.03)[:]), axis=1),
                    np.linalg.norm(P - np.array(Hf.at(L + 0.035, -0.012, 0.03)[:]), axis=1))
    col = mix(col, DARK * 0.6, info.is_part("nose") * smooth(0.02, 0.01, nd))
    col = mix(col, DARK, info.is_part("tail") * 0.7)
    col = mix(col, DARK, info.is_part("ear") * 0.85)
    col = mix(col, IVORY, info.is_part("tusk") * 1.0)
    eye = info.is_part("eye")
    col = mix(col, EYE, eye * 1.0)
    col = mix(col, srgb(170, 170, 165), eye * (N[:, 2] > 0.5) * (N[:, 1] > 0.25) * 0.8)
    return col


def fur(P, N, part, info):
    """Tuft length per texel: coarse bristles, a tall crest along neck and back; snout and legs smooth."""
    m = info.m
    Hf = m.head_frame
    z = P[:, 2]
    f = (P - np.array(Hf.o[:])) @ np.array(Hf.f[:])
    trunk = info.is_part("trunk")
    L = np.zeros(len(P))
    L = np.where(trunk, 0.075, L)
    L = np.where(trunk & (N[:, 2] > 0.75), 0.115, L)
    L = np.where(trunk & (N[:, 2] < -0.3), 0.085, L)
    L = np.where(info.is_part("head"), 0.06 * smooth(0.26, 0.1, f), L)
    return L


YB = srgb(150, 106, 68); YPALE = srgb(214, 184, 136); YDARK = srgb(84, 58, 38)


def coat_y(P, N, part, info):
    """Boarlets: light brown with cream stripes running along the body."""
    col = coat(P, N, part, info)
    z = P[:, 2]
    trunk = info.is_part("trunk"); legs = info.is_part("hind", "front"); head = info.is_part("head")
    furry = trunk + legs + head + info.is_part("ear", "tail")
    y_ = np.tile(YB, (len(P), 1))
    t = z * 9.5 + 0.35 * vnoise(P * 7.0)
    fr = np.abs(t - np.floor(t) - 0.5) * 2.0                       # 0 in the middle of a band, 1 at its edge
    stripe = smooth(0.55, 0.3, fr)
    body = (trunk + legs) * smooth(0.42, 0.52, z)
    y_ = mix(y_, YDARK, body * smooth(0.5, 0.75, fr) * 0.55)
    y_ = mix(y_, YPALE, body * stripe * 0.9)
    y_ = mix(y_, YDARK, legs * smooth(0.4, 0.2, z) * 0.5)
    m = info.m
    f = (P - np.array(m.head_frame.o[:])) @ np.array(m.head_frame.f[:])
    y_ = mix(y_, YDARK, head * smooth(0.3, 0.5, f) * 0.6)
    return np.where(furry[:, None], y_, col)

