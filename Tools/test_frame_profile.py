import json
import sys
import unittest
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
import compare_frame_profile as cp


def mock(build,i,unavailable=None):
    e=dict.fromkeys(cp.ENV,1)
    e.update(schema=1,frames=240,quality=1,buildGuid=build,run=f'{build}-{i}')
    rows=['ABQ PERF ENV '+json.dumps(e)]
    for v in cp.VIEWS:
        xyz=dict(x=1,y=2,z=3)
        rows+=['ABQ PERF POSE '+json.dumps(dict(view=v,eye=xyz,actor=xyz,forward={'x':0,'y':0,'z':1},fov=62,gc0Collections=0))]
        for m in cp.METRICS:
            s=dict(view=v,metric=m,n=240,mean=12+i,p50=12+i,p95=18+i)
            if unavailable==m: s.update(n=0,mean=0,p50=0,p95=0)
            rows+=['ABQ PERF SERIES '+json.dumps(s)]
    return '\n'.join(rows+['ABQ PERF COMPLETE pass=True'])


class Profile(unittest.TestCase):
    def make(self):
        return [[cp.parse(mock(b,i,unavailable='gpu_ms' if b=='b' else None)) for i in range(3)] for b in 'ab']
    def test_paired_medians_and_unsupported(self):
        base,after=self.make()
        rows=cp.compare(base,after)
        self.assertIn(('Exterior','wall_ms','mean',13,13),rows)
        self.assertIn(('Interior','gpu_ms','p95',None,None),rows)
        self.assertIn(('PatioDoor','gc0_collections','count',0,0),rows)
    def test_mismatch_and_duplicates_rejected(self):
        for kind in ('device','dxr','run','pose','buildGuid'):
            a,b=self.make()
            if kind=='pose': b[0][1]['Interior']['eye']['x']+=1
            elif kind in ('run','buildGuid'): b[0][0][kind]=a[0][0][kind]
            else: b[0][0][kind]='different'
            with self.subTest(kind=kind), self.assertRaises(ValueError): cp.compare(a,b)
    def test_failed_or_short_run(self):
        for log in (mock('a',1).replace('pass=True','pass=False'),mock('a',1).replace('"n": 240','"n": 23')):
            with self.assertRaises(ValueError): cp.parse(log)
    def test_correct_instrumentation_boundaries(self):
        p=(Path(__file__).resolve().parents[1]/'Albuquerque/Assets/Game/FrameProfileProbe.cs').read_text()
        body=p.split('for(int i=0;i<ProfileFrames;i++)',1)[1].split('pose.gc0Collections',1)[0]
        self.assertNotIn('new ',body)
        self.assertNotIn('Debug.Log',body)
        self.assertNotIn('Shot(',body)
        self.assertIn('if(d.Name!=engineName || d.UnitType!=unit)continue;',p)
        self.assertIn('if(dxr && !menu.rayTracingAvailable)',p)
        self.assertIn('finally',p)
        self.assertNotIn('PlayerPrefs',p)

if __name__=='__main__': unittest.main()
