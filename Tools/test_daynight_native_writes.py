"""Compare the old shared guard to the independent exact guards for a whole clock sweep."""
import math
from pathlib import Path
import unittest

ASSETS=Path(__file__).resolve().parents[1]/'Albuquerque/Assets'

def ramp(a,b,x):
    r=min(1.,max(0.,(x-a)/(b-a)))
    return r*r*(3.-2.*r)

def lighting(minutes):
    f=(minutes+1080)%1440; day=f<960
    s=math.sin(math.pi*(f/960 if day else 1+(f-960)/480))
    direct=ramp(-.055,.38,s)+.14*ramp(-.18,0,s)*(1-ramp(0,.39,s))
    gold=ramp(-.18,0,s)*(1-ramp(0,.39,s)); mix=ramp(-.14,.025,s)
    warm=(1,.714,.424);cool=(.58,.72,1)
    tint=tuple(c+(1+(w-1)*gold-c)*mix for c,w in zip(cool,warm))
    lamps=1-ramp(-.022,.21,s)
    kc=tuple(a+(b-a)*ramp(0,.82,s) for a,b in zip((1,.46,.19),(1,.935,.843))) if day else cool
    ki=ramp(0,.12,s)*(255+1180*max(0,s)) if day else ramp(0,.19,-s)*(4+6*max(0,-s))
    return direct,tint,lamps,kc,ki

def exercise(times):
    before=[None]*5;after=[None]*5; shared=None; exact=[None]*5
    old_writes=new_writes=0
    # 22 authored lights and seven fixtures in this revision. Key colour and intensity
    # each cost one native setter. MPBs and rotations unchanged and excluded.
    weights=(22,22,7,1,1)
    for minute in times:
        values=lighting(minute)
        if values[:3]!=shared:
            shared=values[:3];before[:3]=shared;old_writes+=sum(weights[:3])
        before[3:]=values[3:];old_writes+=2
        for k,value in enumerate(values):
            if value!=exact[k]:
                after[k]=exact[k]=value;new_writes+=weights[k]
        if before!=after:raise AssertionError((minute,before,after))
    return old_writes,new_writes

class NativeWrites(unittest.TestCase):
    def test_values_identical_clock_sweep_and_time_jumps(self):
        before,after=exercise(i/12 for i in range(1440*12))
        self.assertLess(after,before)
        self.assertLess(exercise([1439,0,0,745,388,1150,600,600,1,1080]*31)[1],
                        exercise([1439,0,0,745,388,1150,600,600,1,1080]*31)[0])
    def test_guards_bind_each_native_property_to_its_actual_input(self):
        s=(ASSETS/'Game/DayNight.cs').read_text()
        for code in ('if(!hasKeyColor || !keyColor.Equals(appliedKeyColor))',
                     'if(keyIntensity!=appliedKeyIntensity)','if(directChanged) light.intensity=',
                     'if(tintChanged) light.color=','if(lampsChanged)','key.transform.rotation='):
            self.assertIn(code,s)
        self.assertNotIn('Approximately(',s) # no tolerances or light quantization
