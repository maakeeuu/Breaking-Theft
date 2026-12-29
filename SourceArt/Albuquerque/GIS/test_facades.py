"""Offline tests for inferred approaches and the actual opening geometry."""
import unittest

import numpy as np
from shapely import Polygon, box, union_all

from facade_details import Joinery, approach, bay_sizes
from reveals import SIZES


class FacadeLayout(unittest.TestCase):
    def setUp(self):
        self.origin = np.array([21., -67.])
        self.side = np.array([.6, .8])
        self.normal = np.array([.8, -.6])

    def test_only_a_distinct_strip_moves_the_stoop(self):
        rows = np.array([(u,v) for u in (1,3,5,7,9,11) for v in (1,3,5)])
        p = self.origin + np.outer(rows[:,0],self.side) + np.outer(rows[:,1],self.normal)
        def find(high):
            returns = np.column_stack((p,np.where(high,155,100)))
            return approach(returns,self.origin,self.side,self.normal,0,12,.64)
        self.assertIsNone(find(rows[:,0]>0))              # uniform gravel
        self.assertIsNone(find(rows[:,0]==1))             # side access
        self.assertIsNone(find(rows[:,1]==3))             # line across facade
        self.assertIsNone(find((rows[:,0]==5)&(rows[:,1]==1)))
        position, record = find(rows[:,0]==5)
        self.assertAlmostEqual(position,5)
        self.assertEqual(record,dict(samples=3,contrast=55))

    def test_returns_fit_unequal_piers_on_both_storeys(self):
        for light in ('slider','grille','picture','paired','vertical','posts','thermal','storm'):
            for upper in (False,True):
                for aspect in (-1,0,1):
                    for width in (1.60,2.25,4.52,6.4,8.65,14.4,24):
                        bays = bay_sizes(width,{'streetLight':light},not aspect,upper,3,aspect)
                        edge = 0.
                        for pos,style,tall,scale,sill,h in bays:
                            half = (.61 if tall else .85)*scale
                            self.assertGreater(half,.23)
                            self.assertGreaterEqual(pos-half-edge,.259)
                            self.assertLessEqual(pos+half,width-.259)
                            self.assertGreater(sill,0)
                            self.assertLess(sill+(1.6 if tall else 1.22)*h,2.75)
                            edge=pos+half
                        self.assertGreater(edge,0.)

    def test_near_and_mid_inserts_fill_the_reveals(self):
        for band in ('near','mid'):
            for variant in ('twin','framed','flush','storm','thermal','casement','vertical'):
                faces=[]
                def emit(level,material,*quad):
                    self.assertEqual(level,band)
                    xyz=np.array(quad)
                    self.assertTrue(np.all(np.isfinite(xyz)))
                    for a,b,c in ((0,1,2),(0,2,3)):
                        normal=np.cross(xyz[b]-xyz[a],xyz[c]-xyz[a])
                        self.assertGreater(np.linalg.norm(normal),1e-6)
                    plane=(xyz[:,[0,2]]-self.origin)@self.side
                    poly=Polygon(np.column_stack((plane,xyz[:,1])))
                    if poly.area>1e-8:
                        faces.append(poly)
                item=Joinery(emit,self.origin,self.side,self.normal,0,band)
                if variant in ('twin','framed','flush'):
                    half,lo,hi,_=SIZES['garage']
                    item.garage('cream','trim',variant)
                else:
                    half,_,_,_=SIZES['window']
                    lo,hi=0,1.148
                    item.window(variant,'trim',2*half,hi)
                self.assertLess(box(-half,lo,half,hi).difference(union_all(faces)).area,1e-8)
