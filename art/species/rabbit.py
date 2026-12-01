"""European rabbit - see _hare.py."""
from ._hare import *

TRIS = 9000
FUR_SPACING = 0.6


def make(S):
    m = make_hare(S, squirrel=False)
    m.fur = 0.26
    return m


coat = hare_coat(squirrel=False)
fur = hare_fur(squirrel=False)
