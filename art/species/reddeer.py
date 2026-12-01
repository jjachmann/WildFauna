"""Red deer - see _deer.py."""
from ._deer import *

TRIS = 12000
FUR_SPACING = 0.62


def make(S):
    m = make_deer(S, red=True)
    m.fur = 0.28
    return m


coat = deer_coat(red=True)
fur = deer_fur(red=True)
coat_y = deer_coat_young(red=True)
