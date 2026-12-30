"""Architectural interior paint and millwork fitted to the structural wall at its measured INWARD face.
No image sources, new proxies, pane meshes, structural wall duplicates or changes to the route."""
def finish_skin():
    groups.pop('Dining architecture__Wainscot',None)
    group('Dining architecture__Wainscot');move(0,0,0)
    for sign in (-1,1):box('RubberMat',sign*6.016,-4.11,F+.004,.97,1.12,.008)
    # A finish field is a single-sided inward-facing patch; never a second solid wall.
    def span(axis,wall,lo,hi,normal,holes=(),bands=True):
        if hi<=lo:return
        layers=(('Kick',F,F+.095,.009),('BlueWall',F+.095,.768,.009),('RedCap',.768,.854,.013),('Plaster',.854,C,.004)) if bands else (('Plaster',F,C,.004),)
        def panel(m,a,b,bot,top,offset):
            if b-a<.0005 or top-bot<.0005:return
            def point(p,z):return (wall+offset*normal,p,z) if axis=='x' else (p,wall+offset*normal,z)
            poly=[point(a,bot),point(b,bot),point(b,top),point(a,top)]
            if (axis=='x' and normal<0) or (axis=='y' and normal>0):poly.reverse()
            face(m,poly)
        for tag,z0,z1,offset in layers:
            segs=sorted({lo,hi,*[max(lo,min(hi,a)) for a,b,_,_ in holes],*[max(lo,min(hi,b)) for a,b,_,_ in holes]})
            for a,b in zip(segs,segs[1:]):
                intervals=[(z0,z1)];p=(a+b)*.5
                for l,r,bot,top in holes:
                    if l<p<r:
                        intervals=[(m,n) for s,t in intervals for m,n in ((s,min(t,bot)),(max(s,top),t)) if n>m+1.e-6]
                for bot,top in intervals:panel(tag,a,b,bot,top,offset)
        # Real interior trim does not cross the pane or hang in air: picture-frame paint and inset reveal.
        for l,r,b,t in holes:
            if b<F+.2:continue
            w=.027
            panel('RedCap',l-w,l,b-w,t+w,.007);panel('RedCap',r,r+w,b-w,t+w,.007)
            panel('RedCap',l,r,b-w,b,.007);panel('RedCap',l,r,t,t+w,.007)
            # Four thin open U-ish returns lie 2.5mm INSIDE doorway edge to avoid coplanarity with rough-reveal quads.
            # Opening remains entirely clear except a 2.5 mm coating on each edge. No independent shot/blocking colliders.
            dep0=.004*normal;dep1=-.047*normal
            def p(q,off,z):return (wall+off,q,z) if axis=='x' else (q,wall+off,z)
            u,v=l+.0025,r-.0025
            vbot,vtop=b+.0025,t-.0025
            for edges,target in [([p(u,dep0,b),p(u,dep1,b),p(u,dep1,t),p(u,dep0,t)],Vector((0,1,0) if axis=='x' else (1,0,0))),
                                  ([p(v,dep0,b),p(v,dep1,b),p(v,dep1,t),p(v,dep0,t)],Vector((0,-1,0) if axis=='x' else (-1,0,0))),
                                  ([p(l,dep0,vbot),p(r,dep0,vbot),p(r,dep1,vbot),p(l,dep1,vbot)],Vector((0,0,1))),
                                  ([p(l,dep0,vtop),p(r,dep0,vtop),p(r,dep1,vtop),p(l,dep1,vtop)],Vector((0,0,-1)))]:
                A,B,D=map(Vector,edges[:3]);face('Plaster',edges if (B-A).cross(D-A).dot(target)>0 else list(reversed(edges)))
    def windows(centers,w):return [(a-w/2,a+w/2,.90,2.34) for a in centers]
    for s in (-1,1):
        # Main rectangle actual inside shell = ±(7.245 - .180).
        span('x',s*7.065,-4.82,6.78,-s,windows([-.65,.5,1.65,2.80],.78))
        span('x',s*7.065,6.78,9.30,-s,(),False)
        # The inboard and outboard return walls of the two recessed entrances.
        span('x',s*5.380,-4.820,-3.300,s,[(-4.74,-3.72,F,F+2.12)])
        span('x',s*1.520,-4.820,-3.300,-s,windows([-4.225],.61))
        u,v=sorted((s*5.38,s*7.065));span('y',-4.820,u,v,1)
        u,v=sorted((s*1.52,s*5.38));span('y',-3.300,u,v,1,windows(sorted((s*2.62,s*4.32)),.894))
    span('y',-4.820,-1.52,1.52,1,windows([-.85,.85],.894))
    # Sign and outlets mounted flush against the new inward face; do not obstruct window or entry.
    m=groups['Dining architecture__EntryMedallion'];m[0][:]=[(x-.044,y,z) for x,y,z in m[0]]
    m=groups['Dining architecture__FastenersAndOutlets'];m[0][:]=[(x+(.019 if x>0 else -.019),y,z) for x,y,z in m[0]]
    move(0,0,0)
