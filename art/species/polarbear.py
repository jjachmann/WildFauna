"""Polar bear - see _bear.py."""
from ._bear import *

SHADE = 36.0
TRIS = 14000
VOXEL = 0.015


def make(S):
    m = make_bear(S, polar=True)
    m.fur = 0.24
    return m


coat = bear_coat(body=srgb(176, 171, 155), dark=srgb(158, 146, 115), light=srgb(185, 183, 174), muzzle=srgb(130, 124, 116),
                 nose_col=srgb(22, 20, 19), claws=srgb(34, 30, 28), polar=True)

fur = bear_fur(polar=True)
FUR_SPACING = 0.45
