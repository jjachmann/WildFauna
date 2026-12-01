"""Roe deer - see _deer.py."""
from ._deer import *

TRIS = 12000
FUR_SPACING = 0.78


def make(S):
    m = make_deer(S, red=False)
    m.fur = 0.24
    return m


coat = deer_coat(red=False)
fur = deer_fur(red=False)
coat_y = deer_coat_young(red=False)
