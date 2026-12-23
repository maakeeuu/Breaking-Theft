"""The ordinary scene must remain unbaked; audit the narrow opt-in occluder list."""
import hashlib
import json
from pathlib import Path
import re
import unittest

from house_openings import ARCHIVE, PATCH, groups

ROOT=Path(__file__).resolve().parents[1]
ASSETS=ROOT/'Albuquerque/Assets'
WALLS={"Eggshell":216,"Shell__Eggshell":608,"Kitchen__Eggshell":48}

def patches_for(mesh,payload):
    # Match the checked/native importer rule for the one affected structural wall;
    # all glass, moving leaves and colliders are deliberately absent from the model.
    v,t=mesh; chosen={}
    points=payload["old"]; more=payload["add"]; faces=payload["tris"]
    for k in range(0,len(points),8):
        goal=points[k:k+8]
        candidates=[i for i,rec in enumerate(v) if max(abs(x-y) for x,y in zip(rec,goal))<2e-5]
        if len(candidates)!=1: raise AssertionError("wall source drift")
        chosen[candidates[0]]=k//32
    kept=[f for f in t if not(all(i in chosen for i in f) and len({chosen[i] for i in f})==1)]
    if len(kept)!=len(t)-4: raise AssertionError("unmatched wall faces")
    return (v+[tuple(more[i:i+8]) for i in range(0,len(more),8)],
            kept+[tuple(len(v)+k for k in faces[i:i+3]) for i in range(0,len(faces),3)])

def solid_at(mesh,x,y,z0,z1):
    for tri in mesh[1]:
        a,b,c=[mesh[0][i] for i in tri]
        ab=(b[0]-a[0],b[1]-a[1]);ac=(c[0]-a[0],c[1]-a[1])
        det=ab[0]*ac[1]-ab[1]*ac[0]
        if abs(det)<1e-10:continue
        d=(x-a[0],y-a[1]);u=(d[0]*ac[1]-d[1]*ac[0])/det;v=(ab[0]*d[1]-ab[1]*d[0])/det
        if min(u,v,1-u-v)>=-1e-6 and min(z0,z1)<=a[2]+u*(b[2]-a[2])+v*(c[2]-a[2])<=max(z0,z1):
            return True
    return False

class IndoorTrial(unittest.TestCase):
    def test_pinned_structural_groups_never_close_transparent_apertures(self):
        src=(ASSETS/'Editor/HouseOcclusionTrial.cs').read_text()
        self.assertIn(hashlib.sha256(ARCHIVE.read_bytes()).hexdigest(),src)
        self.assertIn(hashlib.sha256(PATCH.read_text().encode()).hexdigest(),src)
        data={n:(v,t) for n,v,t in groups(WALLS)}
        fix=next(g for g in json.loads(PATCH.read_text())['groups'] if g['name']=='Shell__Eggshell')
        data['Shell__Eggshell']=patches_for(data['Shell__Eggshell'],fix)
        self.assertEqual({n:len(t) for n,(_,t) in data.items()},WALLS)
        self.assertEqual(dict((n,int(c)) for n,c in re.findall(r'\{"([^"]+)",(\d+)\}',src)),WALLS)
        # Shared axis through the back windows; actual (open) doorways in the corridor;
        # beside a true wall as a nontrivial control. Native visibility still requires GPU images.
        for x,y,z0,z1 in ((17.94,2.50,6.65,7.25),(12.08,1.48,6.55,7.22),(15.4,1.48,6.55,7.22),
                           (8.47,1.66,6.55,7.23),(4.73,1.33,6.52,7.25),(12.48,1.86,-3.35,-2.61),
                           (16.43,1.899,-3.35,-2.61),(.49,1.3,-5.22,-4.65),
                           (4.56,1.4,.91,1.24),(12.465,1.6,2.44,2.76)):
            self.assertFalse(any(solid_at(mesh,x,y,z0,z1) for mesh in data.values()),(x,y,z0,z1))
        self.assertTrue(solid_at(data['Shell__Eggshell'],17.94,2.15,6.65,7.25))
    def test_no_production_activation_or_global_quality_switches(self):
        source=(ASSETS/'Editor/HouseOcclusionTrial.cs').read_text()
        scene=(ASSETS/'WhiteResidence.unity').read_text()
        production=(ASSETS/'Editor/Production.cs').read_text()
        guard=(ASSETS/'Game/HousePvsTrialView.cs').read_text()
        guid=re.search(r'guid: (\w+)',(ASSETS/'Game/HousePvsTrialView.cs.meta').read_text())[1]
        self.assertNotIn(guid,scene)
        self.assertIn('m_OcclusionCullingData: {fileID: 0}',scene[:1600])
        self.assertNotIn('OcclusionTrial',production)
        self.assertIn('flags & ~both',source)
        self.assertIn('go.name,out int triangles',source)
        self.assertIn('AssetDatabase.CopyAsset(Production.MainScene,SceneCopy)',source)
        self.assertIn('umbraDataSize',source)
        for txt in (source,guard):
            for bad in ('renderer.enabled=','forceRenderingOff','SetActive(','QualitySettings.',
                        'shadowCastingMode=ShadowCastingMode.Off','rayTracingMode=','RuntimeInitializeOnLoadMethod'):
                self.assertNotIn(bad,txt)
        self.assertIn('"-abqPvsTrial"',source);self.assertIn('"-abqPvsOn"',guard)
        self.assertIn('requested && usable.Contains(view.transform.position)',guard)
