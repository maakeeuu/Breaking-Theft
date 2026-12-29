"""Offline tests for inferred approaches and the actual opening geometry."""
import json
from itertools import groupby
from pathlib import Path
import unittest

import numpy as np
from shapely import LineString, Point, Polygon, box, union_all
from shapely.geometry.polygon import orient

from facade_details import Joinery, approach, bay_sizes
from reveals import SIZES


def residential_returns():
    """Unobstructed layout inputs before party-wall and roof filtering."""
    district = Path(__file__).resolve().parents[1]/'District'
    def load(name):
        return json.loads((district/(name+'.json')).read_bytes())

    models = {e['id']:e for e in load('WorldCells')['buildings']}
    uppers = load('UpperRoofs')
    for rec in load('BuildingRegistry'):
        model = models[rec['id']]
        if model['profile']!='Ranch' or not 45<=rec['area']<560 or rec['use']=='business':
            continue
        for upper in range(model['levels']):
            ring = uppers[rec['id']]['outline'] if upper else None
            poly = orient(Polygon(ring or rec['outline']),1)
            pts = np.array(poly.exterior.coords)
            for x,y in zip(pts,pts[1:]):
                length = np.linalg.norm(y-x)
                if length<2.12:
                    continue
                right = (y-x)/length
                normal = np.array([right[1],-right[0]])
                if normal@model['facing']>.64 or poly.contains(Point((x+y)*.5+normal*.45)):
                    continue
                if not upper and 'entry' in model and LineString([x,y]).distance(Point(model['entry']))<.03:
                    continue
                if model['levels']==2:
                    u = uppers[rec['id']]
                    slab = min(u['apron'],u['eave']-2.22) if u['outline'] else 2.92
                    wall = u['eave']-slab if upper else slab
                else:
                    wall = max(2.58,min(7.5,rec['roof'].get('eave',2.8)))
                yield length-.52,model,False,bool(upper),wall,float(right@model['facing'])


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
            for variant in ('twin','framed','flush','storm','thermal','casement','vertical',
                            'sash','picture','paired','awning','posts'):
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

    def test_long_residential_returns_do_not_repeat_three_identical_openings(self):
        walls=0
        for args in residential_returns():
            rows=list(bay_sizes(*args))
            if len(rows)<3:
                continue
            walls+=1
            # Compare actual widths, sill heights and window heights. A
            # change in colour or mullion style alone cannot pass this test.
            openings=[]
            for _,_,tall,scale,sill,h in rows:
                half,low,high,_ = SIZES['windowTall' if tall else 'window']
                openings.append((round(2*half*scale,2),round(sill+low*h,2),round((high-low)*h,2)))
            for _,run in groupby(openings):
                self.assertLess(len(list(run)),3,(args[1]['id'],openings))
        self.assertGreater(walls,600)

    def test_shade_responds_to_exposure_and_keeps_closed_glass(self):
        def drop(direction,band):
            parts=[]
            side = self.side*direction
            normal = self.normal*direction
            item=Joinery(lambda _,m,*q:parts.append((m,np.array(q))),self.origin,side,normal,0,band)
            item.window('sash','wood',1.31,1.08)
            self.assertEqual(sum(m=='glass' for m,q in parts),6)
            self.assertEqual(len(parts),24)
            cloth,=[q for m,q in parts if m=='trim']
            depth=(cloth[:,[0,2]]-self.origin)@normal
            self.assertTrue(np.all((depth>-.110)&(depth<-.03)))
            return 1.08-min(cloth[:,1])
        for band in ('near','mid'):
            self.assertGreater(drop(1,band),drop(-1,band))
