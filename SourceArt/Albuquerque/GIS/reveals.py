"""Recess the Blender units in the envelope. Collision stays on the survey line."""
from collections import defaultdict
import numpy as np


# Half width, lower/upper edges and setback in metres. The rough opening
# overlaps the module's backing plate on every edge, including the coarse LOD.
SIZES = {
    'window': (.821, .056, 1.204, .133),
    'windowTall': (.581, .056, 1.584, .133),
    'entry': (.526, .012, 2.169, .182),
    'garage': (2.437, .014, 2.136, .175),
}


class Elevation:
    def __init__(self, quad, panel, finish):
        self.quad = quad
        self.panel = panel
        self.finish = finish
        self.openings = defaultdict(list)

    def insert(self, edge, kind, pos, side, normal, width, base, scale, colour):
        half, low, high, depth = SIZES['garage' if kind.startswith('garage') else kind]
        left, right = pos-side*half*width, pos+side*half*width
        sill, head = base+low*scale, base+high*scale
        self.openings[edge].append((left, right, sill, head))
        # Jambs and soffit wind inwards, toward the opening. The sill faces up.
        def corner(p, y, d=0):
            return (p[0]-normal[0]*d, y, p[1]-normal[1]*d)
        corners = [(left, sill), (left, head), (right, head), (right, sill)]
        for i, a in enumerate(corners):
            b = corners[(i+1) % 4]
            self.quad('base', self.finish, corner(*a), corner(*b),
                      corner(*b, depth), corner(*a, depth))
        self.panel('far', colour, left-normal*depth, right-normal*depth,
                   lambda *_: sill, lambda *_: head)
        return depth

    def wall(self, edge, a, b, floor, ceiling, finish, accent=None, joint=None):
        """Split at every jamb and material change, after clipping to each roof plane."""
        p = np.asarray(a)
        axis = np.asarray(b)-p
        length = np.linalg.norm(axis)
        if length < 1e-6:
            return
        axis /= length
        limits = {0., length}
        holes = []
        for left, right, sill, head in self.openings.get(edge, ()):
            lo, hi = max(0., float((left-p) @ axis)), min(length, float((right-p) @ axis))
            if hi-lo > 1e-6:
                limits.update((lo, hi))
                holes.append((lo, hi, sill, head))

        def span(u, v, lo, hi):
            if hi is not None and hi-lo < 1e-5:
                return
            start, end = p+axis*u, p+axis*v
            if accent and lo < joint:
                cap = joint if hi is None else min(hi, joint)
                self.panel('base', accent, start, end, lambda *_: lo, lambda *_: cap)
                if hi is not None and hi <= joint:
                    return
                lo = joint
            self.panel('base', finish, start, end, lambda *_: lo,
                       ceiling if hi is None else lambda *_: hi)

        limits = sorted(limits)
        for u, v in zip(limits, limits[1:]):
            if v-u < 1e-6:
                continue
            bottom = floor
            for lo, hi, sill, head in sorted(holes, key=lambda h: h[2]):
                if lo <= (u+v)*.5 <= hi:
                    span(u, v, bottom, sill)
                    bottom = max(bottom, head)
            span(u, v, bottom, None)
