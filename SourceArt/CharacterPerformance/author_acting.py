"""Original localized character sculpts, driven from neutral meshes of the project's two game FBXs.
Blender 5.3: -b --factory-startup --python author_acting.py
To bake artist edits: -b CharacterActing.blend --python author_acting.py -- bake-only
Never writes an original character FBX, .blend or importer settings. No outside performance capture.
"""
from pathlib import Path
import bpy, math, sys, struct, gzip, numpy as np
from mathutils.bvhtree import BVHTree
root=Path(__file__).resolve().parents[2]
src=root/'Albuquerque/Assets/Actor'; out=root/'Albuquerque/Assets/Editor/CharacterActing.bytes'
sdir=Path(__file__).resolve().parent
def smooth(x):
    t=np.clip(x,0,1); return t*t*(3-2*t)
def ga(x,w): return np.exp(-(.99*x/w)**2)
def points(o):
    a=np.empty(3*len(o.data.vertices),dtype=np.float32);o.data.vertices.foreach_get('co',a);return a.reshape(-1,3)
def add(o,name,d):
    m=o.data
    if not m.shape_keys:o.shape_key_add(name='Basis',from_mix=False)
    k=o.shape_key_add(name=name,from_mix=False)
    d[np.linalg.norm(d,axis=1)<.000018]=0
    k.data.foreach_set('co',(points(o)+d).astype(np.float32).ravel())
def surface(tree,x,z):
    return tree.ray_cast((float(x),-.35,float(z)),(0,1,0))[0]
def sculpt(o,head,model):
    p=points(o);x,y,z=(p[:,k]*1000 for k in range(3));dx=np.abs(x);sg=np.where(x<0.,-1.,1.)
    def d(): return np.zeros(p.shape,dtype=np.float32)
    def put(n,q): add(o,n,q*.001)
    if o.name=='JP_Hood':
        # The two original cords and their stops hang in front of the hoodie body below the fixed collar.
        w=smooth((1388.-z)/130.)*smooth((-y-132.)/21.)*smooth((116.-dx)/14.)
        for direction,name in ((-1,'ActCordL'),(1,'ActCordR')):
            a=d(); a[:,0]=direction*(4.7+sg*.7)*w; a[:,1]=-1.3*w*w
            a[:,2]=.44*w*w; put(name,a)
        return
    ww=(model=='Walter');hair=o.name=='Facial hair' or 'Expression' in o.name
    eye=1691.8 if ww else 1659.
    lip=1622. if ww else 1594.
    brow=1704. if ww else 1670.
    mask=smooth((-y-(75. if ww else 60.))/20.)
    if ww:
        # Neutral eye measured from WW_Iris/Pupil/Glint and Complexion fiducials.
        # Compress the painted sclera AND skin toward the same slightly curved lid margin.
        # Every displaced vertex is reprojected to its original depth above the neutral
        # cheek/orbit surface; glints and pigment therefore never detach from the face.
        centre=33.; u=(dx-centre)/16.7
        fade=smooth((1.09-np.abs(u))/.26)*mask
        ellipse=np.sqrt(np.clip(1.-u*u,0.,1.))
        mid=eye+.7*u; seam=mid-1.6*ellipse
        low=mid-4.9*ellipse-.38; high=mid+5.25*ellipse+.38
        end=mid+13.5*ellipse+1.6; start=mid-11.*ellipse-1.6
        dst=np.where(z<low,(seam-low)*smooth((z-start)/np.maximum(.15,low-start)),
                     np.where(z<=high,seam+.035*(z-seam)-z,
                              (seam-high)*smooth((end-z)/np.maximum(.15,end-high))))
        isEye=np.zeros(len(p),dtype=bool)
        if hair:
            for poly in o.data.polygons:
                if poly.material_index<3:isEye[list(poly.vertices)]=True
            fade*=isEye
        for sign,name in ((0,'ActClose'),(-1,'ActLeft'),(1,'ActRight')):
            a=d()
            if sign:
                # Small conjugate saccade. The cutaneous outer and inner eye corners remain fixed.
                a[:,0]=sign*1.65*fade*smooth((7.5-np.abs(z-mid))/2.8)
            else: a[:,2]=dst*fade
            for i in np.flatnonzero((np.abs(a[:,0])+np.abs(a[:,2]))>.018):
                v0=surface(head,p[i,0],p[i,2])
                v1=surface(head,p[i,0]+a[i,0]*.001,p[i,2]+a[i,2]*.001)
                if v0 is not None and v1 is not None: a[i,1]=(v1.y-v0.y)*1000
                # Iris and highlights settle behind the closed margin, not on its visible front.
                if not sign and hair:a[i,1]+=1.7*fade[i]
            put(name,a)
        # Brow tension and a subtle alar response, not a surrogate flapping jaw.
        g=ga(dx-24.,14.)*ga(z-brow,6.1)*mask
        a=d();a[:,0]=-sg*1.45*g;a[:,2]=-1.55*g;put('ActFocus',a)
        a=d(); g=ga(dx-12.,4.7)*ga(z-1654.,5.2)*mask
        a[:,0]=sg*.75*g;a[:,1]=-.45*g;a[:,2]=.25*g;put('ActBreath',a)
    # Constrained lip compression + cheek at the corners, independently of single-brow lift.
    g=ga(dx,21.)*ga(z-lip,6.8)*mask
    corner=ga(dx-23.,6.3)*ga(z-(lip+.8),5.4)*mask
    a=d();a[:,2]=-np.clip((z-lip)*.16,-.95,.95)*g+.35*corner
    a[:,1]=-1.05*g;a[:,0]=sg*(.62+sg*.13)*corner;put('ActPress',a)
    side=(1. if ww else -1.)*x
    g=ga(side-29.,14.7)*ga(z-brow,6.)*mask
    a=d(); a[:,2]=2.15*g; a[:,1]=-.44*g
    g=ga(side-23.,6.7)*ga(z-lip,5.)*mask
    a[:,2]+=.68*g;a[:,0]+=(1. if ww else -1.)*.37*g;put('ActAsk',a)
def source():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    keep=[]
    for model,names in [('Walter',('Cranium','Facial hair')),('Jesse',('JP • Face','JP • Expression','JP_Hood'))]:
        bpy.ops.import_scene.fbx(filepath=str(src/(model+'.fbx')))
        keepnames=set(names)
        head=None
        if model=='Walter':
            m=bpy.data.objects['Cranium'].data
            head=BVHTree.FromPolygons([v.co for v in m.vertices],[p.vertices for p in m.polygons])
        for o in [bpy.data.objects[n] for n in names]:
            o['acting_owner']=model;sculpt(o,head,model);keep.append(o)
            mat=o.matrix_world.copy();o.parent=None;o.matrix_world=mat
            for mod in list(o.modifiers):o.modifiers.remove(mod)
            # Original neutral shape and expressions remain available to the animator.
        for o in list(bpy.data.objects):
            if o not in keep:bpy.data.objects.remove(o,do_unlink=True)
    # Studio separation via object display translation only, not a vertex-space transform.
    for o in keep:o.location.x += -.23 if o['acting_owner']=='Walter' else .23
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(sdir/'CharacterActing.blend'),compress=True)
def bake():
    entries=[]
    for o in bpy.data.objects:
        if not o.get('acting_owner'):continue
        p=points(o)
        for k in o.data.shape_keys.key_blocks:
            if not k.name.startswith('Act'):continue
            co=np.empty_like(p);k.data.foreach_get('co',co.ravel());delta=co-p
            v= np.flatnonzero(np.max(np.abs(delta),axis=1)>.000017)
            if not len(v):continue
            # Unity FBX local coordinates match existing hand-grip import: (-x, y, z).
            mirror=np.array([-1,1,1]);xyz=(p[v]*mirror).astype('<f4')
            # Seams duplicated in the native object map to the same neutral position.
            _,u=np.unique(xyz,axis=0,return_index=True);xyz=xyz[u]
            mic=np.rint(delta[v[u]]*mirror*1e6).astype('<i2')
            marks=np.zeros(len(u),dtype=[('rest','<f4',(3,)),('mu','<i2',(3,))])
            marks['rest']=xyz;marks['mu']=mic
            assert np.max(np.abs(mic)) < 8500
            entries.append((o['acting_owner'],o.name,k.name,marks.tobytes(),len(u)))
            print('ACT',o.name,k.name,len(u),'max_mm',round(np.max(np.abs(mic))*.001,2))
    with out.open('wb') as raw,gzip.GzipFile(filename='',fileobj=raw,mode='wb',mtime=0) as f:
        f.write(b'BTAC'+struct.pack('<ii',1,len(entries)))
        for owner,obj,key,buf,n in entries:
            for st in (owner,obj,key):
                b=st.encode('utf-8');f.write(bytes([len(b)])+b)
            f.write(struct.pack('<i',n)+buf)
    print('ACTING_BAKED',len(entries),out.stat().st_size)
if 'bake-only' not in sys.argv:source()
bake()
