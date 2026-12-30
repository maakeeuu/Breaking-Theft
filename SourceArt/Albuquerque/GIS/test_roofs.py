"""Probe roof-to-wall joints on real outlines without writing a district."""
from collections import defaultdict
import unittest
from unittest.mock import patch

import numpy as np
import shapely as sh

import bake


def upward(triangles):
    a,b,c = triangles.transpose(1,0,2)
    return np.cross(b-a,c-a)[:,1]


def clearance(points, undersides):
    """Signed distance along Y to each overlapping soffit triangle."""
    plan = undersides[:,:,[0,2]]
    delta = points[None,:,[0,2]]-plan[:,:1]
    weights = delta @ np.linalg.inv(plan[:,1:]-plan[:,:1])
    mask = (weights.min(axis=2) >= -1.e-6) & (weights.sum(axis=2) <= 1.000001)
    y = undersides[:,:,1]
    alt = y[:,:1]+(weights*(y[:,None,1:]-y[:,None,:1])).sum(axis=2)
    return np.where(mask, alt-points[:,1], np.inf)


class RoofJunctions(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.plans = bake.read(bake.out/'CoveredPatios.json')
        cls.houses = [r for r in bake.buildings if not r['profile'].startswith('Walter')]

    def setUp(self):
        # The site is levelled by the terrain pass before construction. Here
        # only height differences within a single house matter.
        self.enterContext(patch.multiple(bake, index=[], drives=[], patios=self.plans,
                                         cells=defaultdict(bake.cells.default_factory),
                                         grade=np.zeros_like(bake.grade),
                                         key=None, result=None, create=True))

    def shell(self, rec):
        bake.cells.clear()
        bake.drives.clear()
        bake.building(rec)
        return bake.cells[bake.key]['base']

    def test_wall_heads_meet_actual_soffits(self):
        # Collect the final wall spans after splitting at jambs and roof seams.
        # The roof is sampled independently from its triangulated underside.
        spans = []
        class Recorded(bake.Elevation):
            def wall(self,edge,a,b,floor,ceiling,*args):
                def panel(group,mat,p,q,lo,hi):
                    if hi is ceiling:
                        spans.append([bake.at(x,hi(*x)) for x in (p,q)])
                    bake.panel(group,mat,p,q,lo,hi)
                self.panel = panel
                super().wall(edge,a,b,floor,ceiling,*args)
        self.enterContext(patch.object(bake,'Elevation',Recorded))
        for rec in self.houses:
            with self.subTest(house=rec['id']):
                spans.clear()
                mesh = self.shell(rec)
                tri = np.vstack(list(mesh.values())).reshape(-1,3,3)
                under = tri[upward(tri)<-1.e-7]
                self.assertTrue(spans)
                for start in range(0,len(spans),64):
                    a,b = np.asarray(spans[start:start+64]).transpose(1,0,2)
                    points = np.vstack([.8*a+.2*b,.5*(a+b),.2*a+.8*b])
                    error = np.abs(clearance(points,under)).min(axis=0)
                    self.assertLess(float(error.max()),.001)

    def test_one_roof_over_each_projecting_garage(self):
        for rec in self.houses:
            if rec['id'] not in ('203989792','203989793','754732313'):
                continue
            with self.subTest(house=rec['id']):
                mesh = self.shell(rec)
                tiles = np.asarray(mesh[bake.result['covering']]).reshape(-1,3,3)
                footprint = sh.Polygon(rec['outline'])
                expected = footprint.buffer(.35,join_style='mitre',mitre_limit=2)
                projected = np.abs(upward(tiles)).sum()/2
                self.assertAlmostEqual(projected,expected.area,places=4)
                # The grille should be bedded in the gable at both view distances.
                coords = np.array(bake.orient(footprint,1).exterior.coords)
                i = bake.GARAGE_GABLE[rec['id']]
                a,b = coords[i:i+2]
                side = (b-a)/np.linalg.norm(b-a)
                normal = np.array([side[1],-side[0]])
                for level in ('near','mid'):
                    pts = np.vstack(list(bake.cells[bake.key][level].values()))
                    xz = pts[:,[0,2]]-(a+b)*.5
                    vent = xz[(abs(xz@side)<.4) & (pts[:,1]>2.75)]@normal
                    self.assertLess(vent.min(),0.)
                    self.assertTrue(0.<vent.max()<.1)

    def test_patio_ledger_sits_under_eave(self):
        for rec in self.houses:
            if rec['id'] not in self.plans:
                continue
            with self.subTest(house=rec['id']):
                mesh = self.shell(rec)
                tri = np.vstack(list(mesh.values())).reshape(-1,3,3)
                # Down-facing window and door reveals also meet the outside wall.
                under = tri[(upward(tri)<-1.e-7) & (tri[:,:,1].min(axis=1)>2.4)]
                plan = self.plans[rec['id']]
                a,b = np.array(plan[:2])
                direction = (b-a)/np.linalg.norm(b-a)
                normal = np.array([direction[1],-direction[0]])
                # Include every candidate, even when a driveway would veto it.
                bake.drives.clear()
                start = len(mesh[bake.result['trim']])
                bake.covered_patio(bake.result,plan)
                added = np.array(mesh[bake.result['trim']][start:]).reshape(-1,3,3)
                roof = added[upward(added)>0.][0]
                self.assertLess(((roof[:,[0,2]]-a)@normal).min(),-.005)
                origin = roof[0,1]+bake.PATIO_PITCH*((roof[0,[0,2]]-a)@normal)
                for offset in (0.,.10,.32):
                    xy = np.linspace(a,b,13)+offset*normal
                    points = np.column_stack((xy[:,0],np.full(len(xy),origin-offset*bake.PATIO_PITCH),xy[:,1]))
                    gap = clearance(points,under)
                    if not offset:
                        self.assertTrue(np.isfinite(gap.min(axis=0)).all())
                    self.assertGreater(float(gap.min()),.014)


if __name__ == '__main__':
    unittest.main()
