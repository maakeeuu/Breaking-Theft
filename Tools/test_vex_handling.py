"""Model checks for the exact arcade/realistic steering blend; live route -abqTest -abqCar -abqHandling."""
from pathlib import Path
import math
import re
import unittest

GAME=Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Game'
DYN=(GAME/'CarDynamics.cs').read_text()
PROBE=(GAME/'CarHandlingProbe.cs').read_text()
def num(name):
    return float(re.search(r'\b'+name+r'=([\d.]+)f',DYN)[1])
BEGIN,FULL,ROAD,HELP,TURN,COUNTER,CENTRE,LOCK=map(num,(
    'HandlingBegin','HandlingFull','RoadGrip','AssistedGrip',
    'TurnResponse','CounterResponse','CentreResponse','HighwayLockScale'))
WB=num('Wheelbase')
def clamp(x,lo,hi):return max(lo,min(hi,x))
def assist(v,*,hand=False,unattended=False,old=False):
    if hand or unattended or old: return 0.
    p=clamp((abs(v)-BEGIN)/(FULL-BEGIN),0.,1.)
    return p*p*(3.-2.*p)

class Rig:
    def __init__(self,v,*,hand=False,unattended=False,old=False,damage=1.,flats=0.,bias=0.):
        self.v=v;self.hand=hand;self.unattended=unattended
        self.help=assist(v,hand=hand,unattended=unattended,old=old)
        self.damage=damage;self.flats=flats;self.bias=bias
        self.steer=self.rate=self.heading=self.peak=self.distance=0.
    def step(self,command,h):
        a=self.help
        response=4.7+CENTRE*a if command==0 else 6.3+COUNTER*a if self.steer*command<0 else 3.0+TURN*a
        self.steer+=clamp(command-self.steer,-h*response,h*response)
        angle=34/(1+.0056*self.v*self.v)*(.80+.2*self.damage)
        driver_lock=angle*(1+(LOCK-1)*a)
        wheel=self.steer*(.72+.28*abs(self.steer))*driver_lock+self.bias*angle
        demand=self.v*math.tan(math.radians(wheel))/WB
        grip=(11.2 if self.hand else ROAD+(HELP-ROAD)*a)/max(1,abs(self.v))
        grip*=1-.045*self.flats
        want=clamp(demand*(1.39 if self.hand else 1),-grip,grip)
        self.rate+=(want-self.rate)*(1-math.exp(-h*(6 if self.hand else 14)))
        self.heading+=math.degrees(self.rate)*h
        self.peak=max(self.peak,abs(self.rate*self.v))
        self.distance+=abs(self.v)*h
    def hold(self,command,t,frame=1/60):
        start=self.heading
        frames=round(t/frame)
        h=frame/math.ceil(frame*120)
        for _ in range(frames):
            for _ in range(math.ceil(frame*120)):
                self.step(command,h)
        return self.heading-start

class Handling(unittest.TestCase):
    def test_progressive_arcade_limit(self):
        old=0.
        for n in range(501):
            v=n/10
            a=assist(v)
            self.assertGreaterEqual(a,old)
            self.assertTrue(0<=a<=1)
            old=a
        self.assertEqual(assist(7.8),0.)
        self.assertEqual(assist(25),1.)
        self.assertGreater(HELP/9.81,1)
        self.assertTrue(1.45<HELP/9.81<1.90)
        self.assertTrue(0.82<LOCK<1.)
        self.assertTrue(29.<25*25/HELP<45.)
        self.assertGreater(50*50/HELP,125.)
    def test_90_kph_better_turn_and_progressive_centre(self):
        for frame in (1/30,1/60,1/120):
            old=Rig(25,old=True);new=Rig(25)
            legacy=old.hold(1,1,frame);corner=new.hold(1,1,frame)
            self.assertTrue(33<corner<43,corner)
            self.assertGreater(corner/legacy,1.75)
            self.assertLessEqual(new.peak,HELP+.001)
            unwind=new.hold(0,1,frame)
            neutral=new.hold(0,1,frame)
            self.assertTrue(2<unwind<13,unwind)
            self.assertLess(abs(neutral),.01)
            self.assertLess(new.hold(-1,1,frame),-33)
            self.assertAlmostEqual(new.distance,100,places=7)
    def test_full_quarter_turn_and_recovery(self):
        for v,(lo,hi) in ((60/3.6,(1.2,2.25)),(90/3.6,(1.75,3.0))):
            for tick in (1/30,1/60,1/120):
                rig=Rig(v);t=0
                while rig.heading<83 and t<4:
                    rig.hold(1,tick,tick)
                    t+=tick
                self.assertTrue(lo<t<hi,(v,t))
                arc_radius=rig.distance/math.radians(rig.heading)
                self.assertTrue((13 if v<20 else 28)<arc_radius<(27 if v<20 else 53))
                unwind=rig.hold(0,1,tick)
                self.assertTrue(86<rig.heading<106,(v,rig.heading))
                self.assertTrue(1<unwind<18)
                self.assertLess(abs(rig.hold(0,1,tick)),.01)
                self.assertLessEqual(rig.peak,HELP+.001)
    def test_short_taps_and_countersteer_never_snap(self):
        for v in (10,15,25,40,50):
            rig=Rig(v)
            heading=rig.hold(1,.125,1/120)
            self.assertTrue(0<heading<5.5,(v,heading))
            rig.hold(-1,.50,1/120)
            self.assertLess(rig.rate,0)
            self.assertLessEqual(rig.peak,ROAD+(HELP-ROAD)*rig.help+.001)
    def test_low_speed_reverse_handbrake_and_coast_unchanged(self):
        for speed,opts in ((4,{}),(7.8,{}),(-7.8,{}),(25,{'hand':True}),(25,{'unattended':True})):
            old=Rig(speed,old=True,**opts);new=Rig(speed,**opts)
            for cmd in (1,0,-1,0):
                self.assertEqual(old.hold(cmd,.75),new.hold(cmd,.75))
                self.assertEqual(old.rate,new.rate)
    def test_tyres_and_damage_retained(self):
        clean=Rig(25);flat=Rig(25,flats=4)
        clean.hold(1,1);flat.hold(1,1)
        self.assertLess(flat.heading,clean.heading)
        self.assertAlmostEqual(flat.peak/clean.peak,.82,places=2)
        old=Rig(25,old=True,damage=.68,bias=.026)
        new=Rig(25,damage=.68,bias=.026)
        self.assertEqual(old.hold(0,1),new.hold(0,1))
        self.assertGreater(new.heading,0)
    def test_runtime_contract_preserves_motion_and_existing_systems(self):
        for required in ('if(unattended)resist+=UnattendedRollingDrag+UnattendedAeroDrag*v*v;',
            'if(model.Tires.Total>0)resist+=.19f*model.Tires.Total;',
            'if(model.Tires.Total>0)grip*=1f-.045f*model.Tires.Total;',
            'if(bias!=0)wheelAngle+=bias*lockAngle*Mathf.Deg2Rad;',
            'turnRate=Mathf.Lerp(turnRate,yaw,yawBlend);','Mathf.Exp(-h*(hand?6:14))',
            'speed=Mathf.Min(ForwardLimit,Mathf.MoveTowards(speed,0,h*(resist+8.45f*brake+(Handbrake?6.6f:0))));',
            'street.BlocksCar(model.Hulls,model.Wheelbase,model.HalfTrack,Position,rotation,point,next,out var hitPoint,out var hitNormal,out var hitVehicle)'):
            self.assertIn(required,DYN)
        for prohibited in ('SetPositionAndRotation(','.Speed=','.Heading=','Impact(','TryDetachPart('):
            self.assertNotIn(prohibited,PROBE.replace('==','Eq'))
        self.assertIn('InputVector=new Vector2(side,pedal)',PROBE)
        self.assertIn('InputVector=Vector2.up',PROBE)
        self.assertIn('InputVector=Vector2.zero',PROBE)
        self.assertIn('Hold(Vector2.down,.65f)',PROBE)

if __name__=='__main__':unittest.main()
