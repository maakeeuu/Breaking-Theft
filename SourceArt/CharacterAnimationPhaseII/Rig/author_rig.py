"""Blender 5.3 headless. Rebuilds the authored visual intervention, not the source FBX.
Run from any directory: blender -b -t 1 --factory-startup --python-exit-code 17 --python author_rig.py
Edited native sources: blender -b .../Walter-PhaseII.blend --python author_rig.py -- bake-only Walter
then repeat for Jesse. No network, external motion, existing prefab replacement, or old FBX write."""
from pathlib import Path
import bpy, math, sys, struct, gzip, json, hashlib
import numpy as np
from mathutils import Vector
D=Path(__file__).resolve().parent
R=D.parents[2]
A=R/'Albuquerque/Assets'
RES=A/'Interface/Resources/NM/AnatomyPhaseII.json'
DATA=A/'Editor/RigAnatomyWeights.bytes'
CACHE=R.parent/'QA/AnimationPhaseII/RigBakeCache'
OLD=['WW_'+n for n in ('Hips','Spine','Chest','Neck','Head','ArmL','ElbowL','HandL','ArmR','ElbowR','HandR','ThighL','KneeL','FootL','ThighR','KneeR','FootR')]
B=[]; audit={}
def bone(n,par,target,kind,frac,w,j=None):
    B.append(dict(name='DEF_'+n,parent=par,driver=target,kind=kind,blend=frac,w=list(w),j=list(w if j is None else j)))
for n,par,t,frac,z in [('LowerLumbar','Hips','Spine',.51,.992),('UpperLumbar','Spine','Chest',.34,1.150),('LowerThorax','Spine','Chest',.72,1.230),('UpperThorax','Chest','Neck',.44,1.390)]:
    bone(n,'WW_'+par,'WW_'+t,'spine',frac,(0,0,z))
bone('Jaw','WW_Head','','jaw',0,(0,-.015,1.655),(0,-.012,1.627))
digits=['Thumb','Index','Middle','Ring','Little']
handpaths={}
for s,sign in [('L',1),('R',-1)]:
    bone('Clavicle'+s,'WW_Chest','WW_Arm'+s,'clavicle',.34,(sign*.039,-.014,1.420))
    bone('ForearmTwist'+s,'WW_Elbow'+s,'WW_Hand'+s,'twist',.48,(sign*.246,.002,1.013))
    bone('ElbowVolume'+s,'WW_Elbow'+s,'WW_Arm'+s,'joint',.50,(sign*.2347,.0371,1.171))
    bone('KneeVolume'+s,'WW_Knee'+s,'WW_Thigh'+s,'joint',.49,(sign*.1099,-.0193,.505))
    bone('Toe'+s,'WW_Foot'+s,'','toe',0,(sign*.157,-.119,.043))
    for ix,d in enumerate(digits):
        paths=[]
        for a in ('Walter','Jesse'):
            # Finger centreline samples: indexed separately per actual skin. Walter
            # has thicker hand and more anterior fingers; the two are not retargeted
            # onto an identical palm. Positions in native FBX neutral coordinates.
            if ix==0:
                if a=='Jesse':pts=[[.251,-.048,.854],[.241,-.068,.832],[.235,-.075,.806],[.231,-.073,.784]]
                else:pts=[[.254,-.047,.852],[.242,-.064,.834],[.233,-.076,.810],[.226,-.077,.788]]
            else:
                i=ix-1
                if a=='Jesse':
                    h,l=[(83,80),(87,87),(84,82),(77,68)][i];base=np.array([.259-.0014*i,-.056+.020*i,.887-h*.001])
                    pts=[list(base+np.array([-k*(1+.115*i)*.001,(.7*i-1)*j*.00059,-l*t*.001])) for j,(k,t) in enumerate([(0,0),(4,.39),(16,.76),(32,.96)])]
                else:
                    y=-.065+.0194*i;z=[.803,.809,.804,.800][i];l=[.079,.088,.081,.065][i];x=.267-.0054*i
                    pts=[[x-v,y-(.004*u),z-l*u] for v,u in [(0,0),(.006,.39),(.018,.73),(.032,.98)]]
            p=np.array(pts);p[:,0]*=sign;paths.append(p)
            handpaths[a,s,d]=p
        for k in range(3):
            bone(d+str(k+1)+s,'WW_Hand'+s if k==0 else 'DEF_'+d+str(k)+s,'','digit',0,paths[0][k],paths[1][k])
ids=OLD+[b['name'] for b in B]; ix={n:i for i,n in enumerate(ids)}
def smooth(a,b,x):
    t=np.clip((x-a)/(b-a),0,1);return t*t*(3-2*t)
def ga(x,w):return np.exp(-.5*(x/w)**2)
def pos(o):
    x=np.empty((len(o.data.vertices),3),np.float32);o.data.vertices.foreach_get('co',x.ravel());return x
def inputw(o,names):
    n=len(o.data.vertices);q=np.zeros((n,len(names)),np.float32)
    lookup={g.index:names.index(g.name) for g in o.vertex_groups if g.name in names}
    for v in o.data.vertices:
        for x in v.groups:
            if x.group in lookup:q[v.index,lookup[x.group]]=x.weight
    return q
def data_for(o,actor,ar):
    # All data here uses the actual undeformed skin points (on original topology).
    p=pos(o); x,y,z=p.T; u=np.abs(x)
    w=inputw(o,OLD);n=len(w);v=np.zeros((n,len(ids)),np.float32);v[:,:len(OLD)]=w
    def move(src,dst,frac):
        a,b=ix[src],ix[dst];amount=v[:,a]*np.clip(frac,0,1)
        v[:,a]-=amount;v[:,b]+=amount
    # Serial deformation field through the trunk, preserving original total
    # trunk influence on each point. The pre-existing arm/hip compartment remains.
    trunk=['WW_Hips','WW_Spine','WW_Chest'];total=sum(v[:,ix[i]] for i in trunk)
    for i in trunk:v[:,ix[i]]=0
    chain=['WW_Hips','DEF_LowerLumbar','WW_Spine','DEF_UpperLumbar','DEF_LowerThorax','WW_Chest','DEF_UpperThorax']
    zkey=[.925,.992,1.0723,1.15,1.23,1.2988,1.390]
    for i,k in enumerate(chain):
        l=1 if i==0 else smooth(zkey[i-1],zkey[i],z)
        r=1 if i==len(chain)-1 else 1-smooth(zkey[i],zkey[i+1],z)
        v[:,ix[k]]+=total*l*r
    source_groups={g.name for g in o.vertex_groups}
    if not ('WW_Spine' in source_groups or 'WW_Chest' in source_groups):
        # Jeans and the rigid belt sit on the pelvis; never pull the waistband
        # into the flexible torso merely because it extends above the hips.
        for k in chain:v[:,ix[k]]=w[:,OLD.index(k)] if k in OLD else 0
    else:
        for sem,helper in [('WW_Hips','DEF_LowerLumbar'),('WW_Spine','DEF_UpperLumbar'),('WW_Chest','DEF_LowerThorax')]:
            if sem not in source_groups:move(sem,helper,1.)
    for s,sg in [('L',1),('R',-1)]:
        side=(x*sg>0);g=side*ga(z-1.417,.068)*smooth(.043,.16,u)*(1-smooth(.175,.275,u))
        for t in ['WW_Chest','DEF_UpperThorax','WW_Arm'+s]:move(t,'DEF_Clavicle'+s,g*.79)
        ej=side*ga(z-1.171,.047)*smooth(.14,.20,u);kj=side*ga(z-.505,.052)
        # Rebuild a bounded transition across the true joint exactly once. The
        # native edge/volume calibration used these two actors' own 3D surfaces
        # at 55, 92 and 110 degrees. Endpoints fade to the precise old weight.
        for upper,lower,target,pz,bound,mix in [
                ('Arm','Elbow','ElbowVolume',1.171,.15,.20 if actor=='Walter' else .70),
                ('Thigh','Knee','KneeVolume',.505,.18,.85 if actor=='Walter' else .20)]:
            up='WW_'+upper+s;lw='WW_'+lower+s
            if up not in source_groups or lw not in source_groups:continue
            ui,li,ti=ix[up],ix[lw],ix['DEF_'+target+s]
            mass=v[:,ui]+v[:,li];old=np.divide(v[:,li],mass,out=np.zeros_like(mass),where=mass>1.e-7)
            zone=side*(1-smooth(bound-.045,bound,abs(z-pz)))
            geo=smooth(pz+.085,pz-.085,z);bendy=old+(geo-old)*(mix*zone)
            half=.90*ga(z-pz,.055)*zone
            v[:,ti]+=mass*half;v[:,ui]=mass*(1-half)*(1-bendy);v[:,li]=mass*(1-half)*bendy
        move('WW_Elbow'+s,'DEF_ForearmTwist'+s,side*.80*ga(z-.999,.096))
        move('WW_Foot'+s,'DEF_Toe'+s,side*smooth(.074,.170,-y)*(1-smooth(.095,.16,z)))
        sel=np.flatnonzero(side*(w[:,ix['WW_Hand'+s]]>.1)*(z<.865)*(u>.17))
        if not len(sel):continue
        hp=p[sel];dist=[];along=[]
        for d in digits:
            path=handpaths[actor,s,d]; ds=[];ts=[]
            for k in range(3):
                vec=path[k+1]-path[k]; t=np.clip((hp-path[k])@vec/(vec@vec),0,1)
                ds.append(np.linalg.norm(hp-(path[k]+t[:,None]*vec),axis=1));ts.append(k+t)
            ds=np.array(ds).T;ts=np.array(ts).T;k=np.argmin(ds,axis=1);ri=np.arange(len(hp))
            dist.append(ds[ri,k]);along.append(ts[ri,k])
        dist=np.array(dist).T;along=np.array(along).T;who=np.argmin(dist,axis=1)
        for di,d in enumerate(digits):
            path=handpaths[actor,s,d];k=(who==di);s0=sel[k];q=along[k,di]
            # Hand/finger web receives smooth transition near MCP; no blending
            # between adjacent shafts, which must close independently.
            weight=(1-smooth(.010 if di==0 else .009,.026 if di==0 else .021,dist[k,di]))*smooth(path[0,2]+.012,path[0,2]-.009,hp[k,2])
            old=v[s0,ix['WW_Hand'+s]];a=weight*old
            v[s0,ix['WW_Hand'+s]]-=a
            y1=smooth(.74,1.22,q);y2=smooth(1.76,2.18,q)
            for k,bw in enumerate((1-y1,y1*(1-y2),y2)):
                v[s0,ix['DEF_'+d+str(k+1)+s]]+=a*bw
    # Lower mandible only: upper face/eyes, ear, glasses, scalp, upper lip stay rigid with head.
    if o.name in ('Cranium','Facial hair') or ('Face' in o.name or 'Expression' in o.name):
        lip=1.622 if actor=='Walter' else 1.594
        g=(1-smooth(lip-.008,lip+.001,z))*smooth(lip-.090,lip-.046,z)*smooth(.045,.093,-y)*(1-smooth(.054,.078,u))
        move('WW_Head','DEF_Jaw',.92*g)
    # Top-four after blending; deterministic stable tie order. No normalization
    # relaxation, vanishing weights, hidden fifth influence, or new rigidbody.
    largest=np.argsort(-v,axis=1,kind='stable')[:,:4]; nw=np.take_along_axis(v,largest,axis=1)
    nw/=np.maximum(1e-8,nw.sum(1,keepdims=True));mask=((largest>=len(OLD))&(nw>.00025)).any(1)
    if not mask.any():return
    rows=np.flatnonzero(mask); vl=largest[rows];wt=nw[rows]; wt[wt<.00025]=0;wt/=wt.sum(1,keepdims=True)
    for g in o.vertex_groups:g.remove(rows.tolist())
    groups={g.name:g for g in o.vertex_groups}
    for rr,vi in enumerate(rows):
        for bi,a in zip(vl[rr],wt[rr]):
            if a<=0:continue
            key=ids[bi]
            if key not in groups:groups[key]=o.vertex_groups.new(name=key)
            groups[key].add([int(vi)],float(a),'REPLACE')
def disk_actor(actor):
    ar=next(x for x in bpy.context.scene.objects if x.type=='ARMATURE')
    rows=[];stats={};extras=[]
    for o in sorted((o for o in bpy.context.scene.objects if o.type=='MESH'),key=lambda o:o.name):
        if not any(g.name.startswith('DEF_') for g in o.vertex_groups):continue
        q=inputw(o,ids);p=pos(o);extra=[i for i in range(len(OLD),len(ids)) if q[:,i].max()>.0001]
        mask=q[:,extra].sum(1)>.0001
        if not mask.any():continue
        v=np.flatnonzero(mask);p=p[v]*np.array([-1,1,1]);q=q[v]
        # Weld only identically captured native coordinates, retaining one
        # precise source point for all Unity UV and tangent splits.
        _,unique=np.unique(np.rint(p*1e7).astype(np.int32),axis=0,return_index=True);p=p[unique];q=q[unique]
        best=np.argsort(-q,axis=1,kind='stable')[:,:4]; w=np.take_along_axis(q,best,axis=1);w/=w.sum(1,keepdims=True)
        b=np.rint(w*65535).astype(np.int32);b[:,0]+=65535-b.sum(1)
        arr=np.empty(len(p),dtype=[('p','<f4',(3,)),('id','u1',(4,)),('w','<u2',(4,))]);arr['p']=p;arr['id']=best;arr['w']=b
        rows.append((o.name,arr.tobytes()));extras.append(dict(actor=actor,name=o.name,extra=[ids[i] for i in extra]))
        stats[o.name]=dict(vertices=len(o.data.vertices),edited=int(mask.sum()),mapped=len(p),coverage={ids[i]:int((q[:,i]>.001).sum()) for i in extra})
    token=lambda s:bytes([len(s.encode())])+s.encode()
    CACHE.mkdir(parents=True,exist_ok=True)
    bind_heads={b['name']:list(ar.matrix_world@ar.data.bones[b['name']].head_local) for b in B}
    with gzip.GzipFile(filename=str(CACHE/(actor+'.weights.gz')) ,mode='wb',mtime=0) as f:
        f.write(struct.pack('<I',len(rows)))
        for n,b in rows:f.write(token(actor)+token(n)+struct.pack('<I',len(b)//24)+b)
    (D/(actor+'-weights.json')).write_text(json.dumps(dict(surfaces=extras,stats=stats,bind_heads=bind_heads),ensure_ascii=False,indent=2),encoding='utf8')
    print('PHASE2_VERTEX_COUNTS',actor,{n:s['edited'] for n,s in stats.items()})
def copy_acting(actor):
    src=R/'SourceArt/CharacterPerformance/CharacterActing.blend'
    basis={o.name:o for o in bpy.context.scene.objects if o.type=='MESH'}
    with bpy.data.libraries.load(str(src),link=False) as (available,objects):
        objects.objects=[n for n in available.objects if n in basis]
    for from_o in objects.objects:
        if from_o is None or from_o.get('acting_owner')!=actor or not from_o.data.shape_keys:continue
        original=next((k for k in basis if from_o.name==k or from_o.name==k+'.001'),None)
        if original is None:continue
        to=basis[original]; count=len(to.data.vertices)
        if count!=len(from_o.data.vertices) or np.max(np.abs(pos(from_o)-pos(to)))>1.e-6:raise RuntimeError('morph topology '+original)
        if not to.data.shape_keys:to.shape_key_add(name='Basis',from_mix=False)
        for key in from_o.data.shape_keys.key_blocks:
            if not key.name.startswith('Act'):continue
            dst=to.shape_key_add(name=key.name,from_mix=False);dst.value=0.;coords=np.zeros(3*count,dtype=np.float32)
            key.data.foreach_get('co',coords);dst.data.foreach_set('co',coords)
    for tmp in objects.objects:
        if tmp is not None:bpy.data.objects.remove(tmp,do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)
def build(actor):
    bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(A/'Actor'/(actor+'.fbx')))
    ar=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
    assert set(OLD)==set(b.name for b in ar.data.bones)
    bpy.context.view_layer.objects.active=ar;ar.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
    for b in B:
        p=Vector(b['w' if actor=='Walter' else 'j']);e=ar.data.edit_bones.new(b['name'])
        e.head=p;e.tail=p+Vector((0,.027,0));e.parent=ar.data.edit_bones[b['parent']];e.use_connect=False
        if b['kind']=='digit':
            s=b['name'][-1];di=next(d for d in digits if d in b['name']);k=int(b['name'][-2])-1
            e.tail=Vector(handpaths[actor,s,di][k+1])
    bpy.ops.object.mode_set(mode='OBJECT')
    for o in bpy.context.scene.objects:
        if o.type=='MESH':data_for(o,actor,ar)
    copy_acting(actor)
    bpy.context.preferences.filepaths.save_version=0
    # Keep neutral proportions, all original geometry, materials and existing native shapes.
    # Images are external source assets, not duplicated into each native archive.
    bpy.ops.wm.save_as_mainfile(filepath=str(D/(actor+'-PhaseII.blend')),compress=True)
    if '--native-only' not in sys.argv:disk_actor(actor)
def combine():
    if not all((D/(a+'-weights.json')).exists() and (CACHE/(a+'.weights.gz')).exists() for a in ('Walter','Jesse')):return
    surfaces=[];chunks=[]
    for a in ('Walter','Jesse'):
        v=json.loads((D/(a+'-weights.json')).read_text(encoding='utf8'));surfaces+=v['surfaces']
        for b in B:b['w' if a=='Walter' else 'j']=v['bind_heads'][b['name']]
        with gzip.open(CACHE/(a+'.weights.gz'),'rb') as fp:chunks.append(fp.read())
    with gzip.GzipFile(filename=str(DATA),mode='wb',mtime=0) as f:
        f.write(b'BTAR'+struct.pack('<I',1)+bytes([len(ids)]))
        for n in ids:f.write(bytes([len(n)])+n.encode())
        f.write(struct.pack('<I',len(surfaces)))
        for c in chunks:f.write(c[4:])
    RES.write_text(json.dumps(dict(bones=B,surfaces=surfaces),separators=(',',':'),ensure_ascii=False),encoding='utf8')
    print('PHASE2_PACK',len(B),len(surfaces),DATA.stat().st_size)
if __name__=='__main__':
    if 'bake-only' in sys.argv:disk_actor(sys.argv[-1])
    elif '--one' in sys.argv:build(sys.argv[-1])
    else:
        for a in ('Walter','Jesse'):build(a)
    if '--native-only' not in sys.argv:combine()