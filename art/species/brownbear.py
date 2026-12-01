"""Brown bear - see _bear.py."""
from ._bear import *

SHADE = 38.0
TRIS = 14000
VOXEL = 0.015


def make(S):
    m = make_bear(S, polar=False)
    m.fur = 0.34
    return m


coat = bear_coat(body=srgb(98, 68, 44), dark=srgb(58, 40, 28), light=srgb(126, 94, 62), muzzle=srgb(140, 108, 76),
                 nose_col=srgb(26, 21, 18), claws=srgb(150, 132, 104))

fur = bear_fur(polar=False)
FUR_SPACING = 0.45
