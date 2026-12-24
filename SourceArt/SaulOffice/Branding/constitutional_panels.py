"""Five period parchment prints; shared atlas, accurate wall geometry and normal."""
import math
def create_constitution_panels(mesh):
    # Side and rear segment endpoints exactly match author_props.py Office_FacetedBackdrop.
    segments=[((-5.29,6.85),(-3.30,8.92)),
              ((-3.30,8.92),(-1.10,8.92)),
              ((-1.10,8.92),(1.10,8.92)),
              ((1.10,8.92),(3.30,8.92)),
              ((3.30,8.92),(5.29,6.85))]
    result=[]
    z0,z1=1.105,2.865
    for i,(p,q) in enumerate(segments):
        dx,dy=q[0]-p[0],q[1]-p[1]
        length=math.hypot(dx,dy);ux,uy=dx/length,dy/length
        # Wall front is -0.0375 local Y. The authored print remains exactly 25mm toward the room.
        nx,ny=uy,-ux
        inset=.026;offset=.0625
        a=(p[0]+ux*inset+nx*offset,p[1]+uy*inset+ny*offset)
        b=(q[0]-ux*inset+nx*offset,q[1]-uy*inset+ny*offset)
        # 16px gutter within each 1024x682 tile. Keep all perimeter rules in the visible print.
        x=(i%2)*1024;y=(i//2)*682
        u0,u1=(x+8)/2048,(x+1016)/2048
        v0,v1=1-(y+674)/2048,1-(y+8)/2048
        ob=mesh('Private study | Constitution panel %d%s'%(i+1,' We the People' if i==2 else ''),
                [(a[0],a[1],z0),(b[0],b[1],z0),(b[0],b[1],z1),(a[0],a[1],z1)],[(0,1,2,3)],
                'SGB_Parchment',[(u0,v0),(u1,v0),(u1,v1),(u0,v1)])
        assert ob.data.polygons[0].normal.x*nx+ob.data.polygons[0].normal.y*ny>.999
        result.append(ob)
    return result
