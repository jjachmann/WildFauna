"""Red squirrel - see _hare.py."""
from ._hare import *

TRIS = 9000
FUR_SPACING = 0.5
FUR_LIFT = 22.0


def make(S):
    m = make_hare(S, squirrel=True)
    m.fur = 0.26
    return m


coat = hare_coat(squirrel=True)
fur = hare_fur(squirrel=True)
