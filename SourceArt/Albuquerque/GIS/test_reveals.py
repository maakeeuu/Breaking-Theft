"""Geometry invariants for the offline Piermont bake, in local metres."""
import unittest

import numpy as np
from shapely import Polygon, box, union_all

from frontages import cross_gable
from reveals import Elevation


class StreetElevation(unittest.TestCase):
    def setUp(self):
        self.side = np.array([.6, .8])
        self.normal = np.array([.8, -.6])
        self.origin = np.array([23., -90.])
        self.reveals = []
        self.faces = []
        self.glass = []
        self.wall = Elevation(lambda *args: self.reveals.append(args), self.panel, 'stucco')

    def panel(self, band, material, a, b, low, high):
        x, y = ((v - self.origin) @ self.side for v in (a, b))
        face = Polygon([(x, low(*a)), (x, high(*a)), (y, high(*b)), (y, low(*b))])
        self.assertTrue(face.is_valid and face.area > 0)
        if band == 'far':
            for v in (a, b):
                self.assertAlmostEqual((v - self.origin) @ self.normal, -.133)
            self.glass.append(face)
        else:
            self.faces.append((material, face))

    def test_stacked_openings_on_rotated_two_tone_wall(self):
        # Insert the upper window first. The masonry transition crosses the lower one.
        center = self.origin + 2 * self.side
        for sill in (3.4, .9):
            self.wall.insert(1, 'window', center, self.side, self.normal, 1, sill, 1, 'glass')
        self.wall.wall(1, self.origin, self.origin + 5*self.side, 0,
                       lambda *p: 5 + .2*((p - self.origin) @ self.side),
                       'stucco', 'brick', 1.4)
        self.assertEqual(len(self.reveals), 8)
        self.assertEqual(len(self.glass), 2)
        profile = Polygon([(0, 0), (0, 5), (5, 6), (5, 0)])
        expected = profile.difference(union_all([box(1.179, .956, 2.821, 2.104),
                                                 box(1.179, 3.456, 2.821, 4.604)]))
        faces = [f for _, f in self.faces]
        self.assertAlmostEqual(sum(f.area for f in faces), expected.area)
        self.assertLess(expected.symmetric_difference(union_all(faces)).area, 1e-8)
        self.assertLess(profile.symmetric_difference(union_all(faces + self.glass)).area, 1e-8)
        for material, f in self.faces:
            if material == 'brick':
                self.assertLessEqual(f.bounds[3], 1.4)
            else:
                self.assertGreaterEqual(f.bounds[1], 1.4)

    def test_only_two_sided_slopes_form_ridge(self):
        x, z = np.meshgrid(np.linspace(-2.8, 2.8, 15), [.5, 2., 4.])
        u = x.ravel()
        points = self.origin + np.outer(u, self.side) - np.outer(z.ravel(), self.normal)
        def fit(h):
            return cross_gable(self.origin, self.side, self.normal, 6, points, h)
        self.assertIsNone(fit(3.9 - .25*u))
        self.assertIsNone(fit(3.9 - .25*abs(u) + (u < 0)*1.5))
        ridge = fit(3.9 - .25*abs(u))
        self.assertAlmostEqual(ridge['pitch'], .25)
        self.assertAlmostEqual(ridge['peak'], 3.9)
        self.assertEqual(ridge['samples'], len(u))
