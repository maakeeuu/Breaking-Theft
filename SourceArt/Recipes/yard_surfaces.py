"""Procedural, tileable opacity and ripple fields for the outdoor materials."""
def outdoor_maps():
    def bake(name,pixels):
        res=pixels.shape[0]
        field=bpy.data.images.new(name,width=res,height=res,alpha=True,is_data=True)
        field.colorspace_settings.name='Non-Color'
        field.alpha_mode='STRAIGHT'
        field.pixels.foreach_set(np.ascontiguousarray(pixels,dtype='f').ravel())
        field.filepath_raw=str(art/name)
        field.file_format='PNG'
        field.save()
        bpy.data.images.remove(field)

    rng=np.random.default_rng(308)
    # Multiple wave trains with integer frequencies have identical values
    # and derivatives on opposite edges. Store tangent-space normals.
    n=512
    y,x=np.mgrid[0:n,0:n]*(2*pi/n)
    dx=np.zeros_like(x)
    dy=np.zeros_like(y)
    for i in range(72):
        fx,fy=rng.integers(-19,20),rng.integers(3,27)
        wave=np.cos(x*fx+y*fy+rng.uniform(0,2*pi))*.0022/(.7+(fx*fx+fy*fy)/527)
        dx+=fx*wave
        dy+=fy*wave
    norm=np.sqrt(1+dx*dx+dy*dy)
    bake('Pool_Normal.png',np.stack([.5-.5*dx/norm,.5-.5*dy/norm,.5+.5/norm,np.ones_like(x)],axis=-1))

    # Motifs of overlapping pointed leaflets. Vary pigment and tilt on
    # either side of the midrib. Alpha coverage survives Unity mipmaps.
    pixels=np.zeros((n,n,4),dtype='f')
    pixels[:,:,:3]=.4
    j,i=np.mgrid[-34:35,-34:35]
    for _ in range(520):
        cx,cy=rng.integers(0,n,2)
        base=rng.uniform(0,2*pi)
        for side in (-1,1):
            t=base+side*rng.uniform(.25,.94)
            u,v=i*cos(t)+j*sin(t),-i*sin(t)+j*cos(t)
            width=rng.uniform(4.5,10)
            length=rng.uniform(15,31)
            v+=u*u*.004
            limit=width*(1-np.abs(u/length)**1.43)
            select=np.abs(v)<limit
            a=(cy+j[select]+int(length*sin(t)))%n
            b=(cx+i[select]+int(length*cos(t)))%n
            shade=rng.uniform(.31,.89)+.075*np.sign(v[select])+.10*u[select]/length
            shade+=.09*(np.abs(v[select])<.7)
            pixels[a,b,:3]=np.clip(shade[:,None]*[1.,1.,.88],0,1)
            pixels[a,b,3]=1
    bake('Canopy.png',pixels)
outdoor_maps()
