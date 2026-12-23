"""Offline equivalence/work-count fixtures, not a Unity frame-time benchmark."""
import itertools
import math
from pathlib import Path
import random
import unittest

GAME = Path(__file__).resolve().parents[1] / "Albuquerque/Assets/Game"
WIDTH, SPAN = .143, .206


def aperture(centres, fixtures, guarded):
    queries = cooldown = 0
    contacts = []
    for (x,z,angle), solids in zip(centres,fixtures):
        def distance(px,pz,box):
            ax,az,bx,bz,_=box
            return math.hypot(max(0.,ax-px,px-bx),max(0.,az-pz,pz-bz))
        def pressure(sign):
            px,pz=x+math.cos(angle)*SPAN*sign,z+math.sin(angle)*SPAN*sign
            # Keep original hit-buffer truncation, including ignored panel slots.
            hits=[box for box in solids if distance(px,pz,box)<=WIDTH][:8]
            nearest=min([WIDTH]+[distance(px,pz,b) for b in hits if not b[-1]])
            return min(1.,(WIDTH-nearest)/.071)
        if guarded and not cooldown:
            queries+=1
            if not any(distance(x,z,b)<=SPAN+WIDTH+.01 for b in solids):
                contacts.append(0.)
                continue
            cooldown=7
        elif cooldown:
            cooldown-=1
        queries+=2
        a,b=pressure(1),pressure(-1)
        if a or b: cooldown=7
        contacts.append(a-b)
    return contacts,queries


def choice(items,key,lazy):
    # dr is squared distance; closest limits visible markers, best limits actual reachable pickups.
    best,closest=(math.inf if lazy else key),2.65**2
    checks=not lazy
    pickup=marker=None
    for i,(dr,reachable,visible) in enumerate(items):
        if dr>=closest or (pickup is not None and dr>=best): continue
        if lazy and not checks and dr<=2.5:
            best,checks=key,True
        if dr>=best or dr>2.5 or not reachable:
            if visible: marker,closest=i,dr
        else: pickup,best=i,dr
    return (pickup,pickup if pickup is not None else marker),int(checks)


class InteractionQueries(unittest.TestCase):
    def test_jamb_symmetry_dense_buffers_rotations_and_new_obstacle_immediately(self):
        src=(GAME/'Passage.cs').read_text()
        self.assertIn('ShoulderWidth=.143f, ShoulderOffset=.206f',src)
        self.assertIn('Physics.CheckSphere(center,ShoulderOffset+ShoulderWidth+.01f,1,QueryTriggerInteraction.Ignore)',src)
        self.assertIn('Physics.OverlapSphereNonAlloc(point,width,contacts,1,QueryTriggerInteraction.Ignore)',src)
        self.assertIn('if(pushSign==0 && travel.x==0f && travel.z==0f)return false;',src)
        self.assertIn('if(r>0 || l>0)detailFrames=7;',src)
        rng=random.Random(743)
        frames=[(0,0,rng.uniform(-math.pi,math.pi)) for _ in range(250)]
        fixtures=[]
        for i in range(len(frames)):
            fixtures.append([(x,z,x+.1,z+.13,(j%4)==0) for j in range(i%23)
                             for x,z in [(rng.uniform(-.45,.45),rng.uniform(-.45,.45))]])
        self.assertEqual(aperture(frames,fixtures,False)[0],aperture(frames,fixtures,True)[0])
        frames=[(0,0,0)]*120
        free=[[]]*120
        # The very first frame after a new obstruction must register full pressure.
        wall=[[(SPAN-.01,-.05,SPAN+.01,.05,False)]]*60
        self.assertEqual(aperture(frames,free,False)[1],240)
        self.assertEqual(aperture(frames,free,True)[1],120)
        old,_=aperture(frames,free[:60]+wall,False)
        new,cost=aperture(frames,free[:60]+wall,True)
        self.assertEqual(old,new)
        self.assertEqual((new[59],new[60],cost),(0,1,181))
        # Equal pressure on both shoulders cancels exactly, including ignored doors.
        symmetric=[(-.3,-.05,-.2,.05,False),(.2,-.05,.3,.05,False),(-.5,-.5,.5,.5,True)]
        self.assertEqual(aperture(frames,[symmetric]*120,True)[0],[0.]*120)

    def test_cash_priority_and_markers_preserve_ties_visibility_and_order(self):
        src=(GAME/'CashCarry.cs').read_text()
        self.assertIn('if(!checkedKeys && distance<=2.5f){best=walk.Keys.PickupDistance;checkedKeys=true;}',src)
        rng=random.Random(127)
        for _ in range(500):
            items=[(rng.choice((.1,.9,2.5,2.51,7.,7.1,14.)),rng.randrange(2),rng.randrange(2))
                   for _ in range(rng.randrange(1,18))]
            for key in (.1,.9,math.inf):
                self.assertEqual(choice(items,key,False)[0],choice(items,key,True)[0])
        self.assertEqual(choice([(2.51,False,True),(123,True,True)],.1,True)[1],0)

    def test_occupied_placement_skips_los_and_footprint_with_same_result(self):
        keys=(GAME/'HouseKeys.cs').read_text()
        part=keys[keys.index('float height=floor?'):keys.index('bool Spot(Vector3')]
        self.assertLess(part.index('NearRing(hit.point)'),part.index('!ClearPath(hit.point)'))
        self.assertLess(part.index('!walk.Cash.Clear(hit.point)'),part.index('foreach (var corner'))
        self.assertIn('corners,false,false,out var hit)',keys)
        self.assertIn('corners,floor,true,out var hit)',(GAME/'CashCarry.cs').read_text())
        def place(occupied,water,within,los,corners,early):
            n=1  # valid centre hit with upward-facing normal
            if not within or (early and (water or occupied)): return False,n
            n+=1  # LOS
            if not los or water: return False,n
            for foot in corners:
                n+=1
                if not foot: return False,n
            return not occupied,n
        for vals in itertools.product((False,True),repeat=8):
            args=(*vals[:4],vals[4:])
            self.assertEqual(place(*args,False)[0],place(*args,True)[0])
        self.assertEqual(place(True,False,True,True,[True]*4,False),(False,6))
        self.assertEqual(place(True,False,True,True,[True]*4,True),(False,1))


if __name__=="__main__":
    unittest.main()
