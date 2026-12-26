"""Independent paint decals clipped to the actual six left-hand Saul storefront panes.
The original artwork and its projected UV coordinates remain unchanged.
PANE_SAUL_Lnn_LOW/TOP are authored in ArchitectureBuild.py, paired by PRINT_ prefix.
"""
def create_storefront_prints(mesh):
    # Source plane and UV transform from the original artist-approved window lettering.
    ox0,ox1=-5.65,-.87
    oz0,oz1=1.02,2.38
    y=-5.5549
    # Hero shop: left bank from -5.89 to door left jamb -0.696. Exact same pane inset as the geometry.
    l,r=-5.89,-1.26*.5-.066
    rows=[('LOW',.74+.046,2.31-.037),('TOP',2.31+.037,2.92-.037)]
    result=[]
    for i in range(3):
        gx0=l+(r-l)*i/3+.035
        gx1=l+(r-l)*(i+1)/3-.035
        for row,gz0,gz1 in rows:
            x0,x1=max(ox0,gx0),min(ox1,gx1)
            z0,z1=max(oz0,gz0),min(oz1,gz1)
            if x1<=x0 or z1<=z0:continue
            u0,u1=(x0-ox0)/(ox1-ox0),(x1-ox0)/(ox1-ox0)
            v0,v1=(z0-oz0)/(oz1-oz0),(z1-oz0)/(oz1-oz0)
            name='PRINT_SAUL_L%02d_%s'%(i+1,row)
            ob=mesh(name,[(x0,y,z0),(x1,y,z0),(x1,y,z1),(x0,y,z1)],[(0,1,2,3)],
                'SGB_WindowPrint',[(u0,v0),(u1,v0),(u1,v1),(u0,v1)])
            assert ob.data.polygons[0].normal.y < -.999
            ob['pane_owner']=name.replace('PRINT_','PANE_',1)
            result.append(ob)
    assert len(result)==6
    return result
