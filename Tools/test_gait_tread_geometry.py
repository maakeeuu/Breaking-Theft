"""Compare the four shipped stair proxy transforms against the authored *visible* treads.
No Unity imports, scene changes or third-party dependencies. Runtime is tested separately.
"""
import math
import re
import unittest
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
PREFAB = ROOT / 'Albuquerque/Assets/Resources/Landmarks/JesseHouse.prefab'
AUTHOR = ROOT / 'SourceArt/JesseHouse/author_jesse_interior.py'

def vadd(a,b): return tuple(x+y for x,y in zip(a,b))
def vmul(a,k): return tuple(x*k for x in a)
def dot(a,b): return sum(x*y for x,y in zip(a,b))
def unit(a): return vmul(a,1/math.sqrt(dot(a,a)))
def cross(a,b): return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def rotate(q,v):
    # The independent author data uses Blender X/Y/Z; imported Unity uses X/Z/Y.
    u=q[:3]
    return vadd(v,vadd(vmul(cross(u,v),2*q[3]),vmul(cross(u,cross(u,v)),2)))
def vals(block,key):
    return [float(s) for s in re.search(r'  '+key+r': \{([^}]+)\}',block).group(1).replace(' ','').split(',') for s in [s.split(':')[1]]]

class Steps(unittest.TestCase):
    def test_visible_treads_match_transformed_physical_ramps(self):
        src=AUTHOR.read_text(encoding='utf-8')
        floors={k:float(v) for k,v in re.findall(r'\b([GLUB])=([-\d.]+)',src)}
        flights=re.findall(r"^stairflight\('([^']+)',([-\d.]+),([-\d.]+),([-\d.]+),([-\d.]+),([GLUB]),([GLUB]),'([XY])',(\d+),",src,re.M)
        self.assertEqual(len(flights),4)
        parts=re.split(r'^--- !u!',PREFAB.read_text(encoding='utf-8'),flags=re.M)
        by_id={}
        for part in parts[1:]:
            m=re.match(r'(\d+) &(-?\d+)\n',part)
            if m: by_id[m[2]]=(m[1],part)
        used=0
        for name,x0,x1,y0,y1,z0,z1,axis,n in flights:
            group=next(p for kind,p in by_id.values() if kind=='1' and ('  m_Name: COL_Stair_'+name+'_Ramp\n') in p)
            components=[by_id[r] for r in re.findall(r'  - component: \{fileID: (-?\d+)\}',group)]
            t=next(p for k,p in components if k=='4'); b=next(p for k,p in components if k=='65')
            dims=vals(b,'m_Size');pos=vals(t,'m_LocalPosition'); q=vals(t,'m_LocalRotation')
            axes=[rotate(q,v) for v in [(1,0,0),(0,1,0),(0,0,1)]]
            def extent(d): return sum(abs(dot(d,a))*s*.5 for a,s in zip(axes,dims))
            norm=axes[dims.index(min(dims))]
            if norm[1]<0:norm=vmul(norm,-1)
            incline=unit(vadd((0,1,0),vmul(norm,-norm[1])))
            top_mid=vadd(pos,vmul(norm,extent(norm)))
            bottom=vadd(top_mid,vmul(incline,-extent(incline)))
            end=vadd(top_mid,vmul(incline,extent(incline)))
            x0,x1,y0,y1=map(float,(x0,x1,y0,y1)); lo=floors[z0]; hi=floors[z1]; n=int(n)
            start=(x0,lo,(y0+y1)/2) if axis=='X' else ((x0+x1)/2,lo,y0)
            finish=(x1,hi,(y0+y1)/2) if axis=='X' else ((x0+x1)/2,hi,y1)
            for imported,authored in zip(bottom+end,start+finish):self.assertAlmostEqual(imported,authored,places=3,msg=name)
            for j in range(n):
                visible=lo+(hi-lo)*(j+1)/n
                derived=bottom[1]+(end[1]-bottom[1])*(j+1)/n
                self.assertLess(abs(visible-derived),.0001,name+' tread '+str(j))
            used+=n
        self.assertEqual(used,41)
if __name__=='__main__':unittest.main()
