"""Production wardrobe swatches and padded work vest. Run in Blender 5.3, background.
Art direction: New Mexico catalogue workwear circa 2008. No runtime paint pass.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from yardage import *
from mathutils.bvhtree import BVHTree
from mathutils.geometry import barycentric_transform

def cotton(kit):
    # Shared weave microsurface, different woven yarns, not flat roughness.
    def unbleached(src,suffix):
        image=bpy.data.images.load(str(ART/('CO_'+src+'.jpg')))
        image.colorspace_settings.name='Non-Color'
        w,h=image.size
        pixels=np.empty(w*h*4,np.float32)
        image.pixels.foreach_get(pixels)
        tone=pixels.reshape(h,w,4)[:,:,:3]@np.array([.213,.715,.072])
        value=213+(tone/np.maximum(np.mean(tone),.05)-1)*272
        return png('Cut'+suffix,rgba(np.repeat(value[:,:,None],3,axis=2)))
    twill=unbleached('Twill','Twill')
    hide=unbleached('Hide','Hide')
    lines=[('Overcast','AFC4D2','344E6D','E7EDF0','oxford',.78),
           (*BOLTS[6],.644),(*BOLTS[13],.63),
           ('Birch','C9B89C','635C49','E3D6B6','stripe',.82),
           (*BOLTS[12],.505),('Canvas','BC9F76','383D37','E3C590','gingham',.625)]
    for k,(key,a,b,c,kind,scale) in enumerate(lines):
        im,height=fabric(key,a,b,c,kind)
        if k==0:normal,mask=write_surface('CutCotton',height,.223+height*.069,.975,0,.62)
        kit.material(key,'FFFFFF',0,.19,tex=png('Cut'+key,im),normal=normal,mask=mask,scale=scale,bump=.73)
        kit.material(key+'Trim',b,0,.23,tex=twill,scale=.64,normal=normal,mask=mask,bump=.54)
    # Captured wrinkle luminance on the player's original seam and pocket UVs.
    # Preserve the normal and roughness channels through every dye change.
    def gray(key,bands,power=.91):
        image=bpy.data.images.load(str(ASSETS/'Actor'/key)+'.png')
        image.colorspace_settings.name='Non-Color'
        w,h=image.size
        pixels=np.empty(w*h*4,np.float32)
        image.pixels.foreach_get(pixels)
        col=pixels.reshape(h,w,4)[:,:,:3]
        val=np.max(col,axis=2)
        if bands:
            yellow=(col[:,:,0]>.25)&(col[:,:,2]<col[:,:,0]*.544)
            raw=np.where(yellow,val/.917,val/.209)
            raw=np.where((val<.397)&(col[:,:,2]<col[:,:,0]*.65),val/.8,raw)
        else:
            raw=np.minimum(val/.152,1.58)
        # Diffuse detail highlights retain headroom above the mid-tone.
        value=np.minimum(1,raw**power*.836)
        tone=np.floor(255*value+.5).astype(np.uint8)
        return png('Cut'+key,rgba(np.repeat(tone[:,:,None],3,axis=2)))
    canvas=gray('JPAtlas',True,.82)
    jeans=gray('JPJeans',False,.775)
    for name,color in [('Ink','393C40'),('Pine','4B634E'),('Alumni','923724'),('Port','294A63'),
                       ('Oat','E5D9C1'),('Turquoise','287470'),('Dusk','533345'),('Lining','262224')]:
        kit.material(name,color,0,.292,tex=canvas,normal='Actor/JPAtlas_Normal.png',
                     mask='Actor/JPAtlas_Mask.png',bump=.912)
    for name,color in [('Indigo','385278'),('Smoke','37353C'),('Khaki','AA9067'),('Stone','899DB0')]:
        kit.material('Jean'+name,color,0,.259,tex=jeans,normal='Actor/JPJeans_Normal.png',bump=1.07)
        kit.material('Trouser'+name,color,0,.249,tex=twill,
                     normal='Art/StreetLife/CO_Twill_Normal.jpg',mask='Art/StreetLife/CO_Twill_Mask.png',
                     bump=.76,scale=.586)
    for name,color in [('Chestnut','B67850'),('Coal','322C28'),('Barley','E9C382'),('Wine','944039'),
                       ('Cream','FFECDA'),('Suede','737770')]:
        source='Art/StreetLife/CO_Hide'
        kit.material('Leather'+name,color,0,.35,tex=hide,normal=source+'_Normal.jpg',
                     mask=source+'_Mask.png',scale=1.445,bump=.586)
    for name,c in [('Ecru','CEB788'),('Soot','343238'),('Copper','AD7950'),('Ivory','EAE2CB'),
                   ('Marine','293A4A'),('Red','8A3525'),('Olive','464834')]:
        kit.material('Yarn'+name,c,0,.19,tex=twill,scale=.75,normal=normal,bump=.7)

def quilting(kit):
    # Two narrow tapes surround the centre zip. The distributed pocket and
    # yoke pattern is authored in the same UV chart as the panel pressure.
    u,v=np.meshgrid(arr(1536),arr(768))
    rng=np.random.default_rng(6254)
    h=rng.normal(size=u.shape).astype('f')*.043
    noise=h*1.21
    wx=np.cos(2*pi*u*319);wy=np.cos(2*pi*v*178)
    h+=.097*wx*wy
    x=np.abs(u-.5)*1.12
    z=.96+v*.63
    row=np.abs((z-1.024+.044)%.088-.044)
    wrap=fade((.0028-row)*601)
    ht=fade((z-1.399-.026*np.cos(12.566*u))/.002)
    edge=fade((.018-x)/.0027)
    h+=.37*ht-1.25*wrap+.89*edge
    for name,dye,shoulder in [('Aspen','594937','322C28'),('Ridgeline','394C54','293335')]:
        img=np.full(h.shape+(3,),rgb(dye),np.float32)
        rise=h.copy()
        met=np.zeros_like(h)
        def shade(t,col,d=0):
            q=fade(t)
            img[:]=img*(1-q[:,:,None])+rgb(col)*q[:,:,None]
            rise[:]+=d*q
        shade(ht,shoulder)
        shade(edge,'27241F')
        shade((.0041-x)*1040,'917D58',.315)
        tooth=fade((.0026-x)*1933)*fade(np.cos(2*pi*v*154+np.sign(u-.5)) * 2)
        shade(tooth,'C3B18D',1.012)
        met+=.79*tooth
        shade(wrap*.757,shoulder)
        seam=fade((.00086-abs(row-.0031))*1683)*fade(.57+np.cos(u*2*pi*289))
        shade(seam*.52,'C5AE87',.47)
        for q in (.0114,.014):
            shade(fade((.0009-abs(x-q))*1615)*fade(.44+np.cos(v*2*pi*166))*.719,'B8976D',.515)
        # Slash pockets and a compact, two-colour woven mountain label.
        d=distance(x,z,[(.071,1.1),(.122,1.235)])
        shade(fade((.015-d)*608),shoulder,1.44)
        shade(fade((.0055-d)*945),'1F1E19',-1.38)
        shade(fade((.0026-d)*1397)*(.48+.48*np.cos(2*pi*v*182)),'7C6A46',.816)
        px=u-.595
        on=(abs(px)<.033)&(abs(z-1.366)<.016)
        shade(on,'222B2C',1.62)
        shade((on & (abs(z-1.366)>.013)),'B78047',.52)
        crest=distance(px,z, [(-.022,1.36),(-.012,1.37),(-.008,1.366),(0,1.375),(.014,1.362),(.017,1.364),(.023,1.36)])
        shade(crest<.0019,'D7BA83',.52)
        shade(np.hypot((px-.014)*1.12,z-1.371)<.003,'DC803D',.42)
        falloff=.91+.094*np.sin(pi*row/.044)-.052*wrap+.011*wx*wy+noise
        if name=='Aspen':
            normal,mask=write_surface('CutVest',rise,.305+met*.218+.032*noise,.976-.16*wrap,met,.78)
        textile(kit,name,png('Cut'+name,rgba(img*falloff[:,:,None])),normal,mask,.91)

def source(kit,name,objects):
    path=PROJECT/'SourceArt/CharacterAnimationPhaseII/Rig'/(name+'-PhaseII.blend')
    with bpy.data.libraries.load(str(path),link=False) as (src,dst):
        dst.objects=objects
    rig=dst.objects[0].parent
    kit.scene.collection.objects.link(rig)
    rig.animation_data_clear()
    rig.data.pose_position='REST'
    for ob in dst.objects:
        kit.scene.collection.objects.link(ob)
    bpy.context.view_layer.update()
    return rig,dst.objects

def vest(kit):
    rig,(shirt,)=source(kit,'Walter',['Shirt body'])
    src=shirt.data
    src.calc_loop_triangles()
    faces=[tuple(f.vertices) for f in src.loop_triangles]
    coords=[vert.co.copy() for vert in src.vertices]
    bvh=BVHTree.FromPolygons(coords,faces,all_triangles=True)
    # The body cuts change at the lumbar line, chest, armhole and collar.
    # Trace the rest-pose shirt outwards, not over the forearms or the hands.
    def radial(a,z):
        d=V((sin(a),-cos(a),0))
        start=V((0,-.013,min(1.502,max(z,1.083))))
        hit=bvh.ray_cast(start,d,.36)
        limits=np.interp(z,[1.02,1.12,1.26,1.39,1.45,1.526],[.212,.212,.189,.201,.198,.177])
        deep=np.interp(z,[1.02,1.13,1.239,1.39,1.47,1.54],[.166,.164,.153,.151,.133,.105])
        ellipse=1/sqrt((d.x/limits)**2+(d.y/deep)**2)
        r=min(ellipse+.009,max(ellipse-.012,hit[3]+.008 if hit[0] is not None else ellipse))
        return r
    def sample(a,z):
        r=sum(radial(a+t,z)*w for t,w in ((0,.45),(-.097,.275),(.097,.275)))
        r+=.009+.009*(.5-.5*cos(2*pi*(z-1.024)/.088))**.45
        r+=.0013*sin(47*a+z*13)+.0016*sin(19*a+z*31)
        if z>1.468:r*=1-.275*((z-1.468)/.091)**1.435
        if abs(a)<.09:r+=.0045*(.5+.5*cos(a*pi/.09))
        return V((sin(a)*r,-.013-cos(a)*r,z))
    height=[.991,.997,1.003]
    for k in range(7):
        z=1.024+.088*k
        height.extend(z+w for w in (-.009,-.002,0,.002,.013,.028,.047,.067) if z+w<=1.485)
    height.extend((1.493,1.501,1.507,1.512,1.517,1.524,1.533,1.538,1.542,1.546))
    height=sorted(set(height))
    angles=[(i/144-.5)*2*pi for i in range(145)]
    g=Part()
    rows=[]
    # Draft the yoke against the actual shoulder instead of closing a tube
    # onto the torso. Seams meet along identical loops on front and back.
    def shoulder(x,y):
        hit=bvh.ray_cast((x,y,1.635),(0,0,-1),.213)[0]
        if hit is None:raise ValueError(('yoke',x,y))
        return hit.z+.0125
    def top(a):
        i=round(abs(a)*72/pi)
        back=i>36
        i=min(i,72-i)
        sign=math.copysign(1,a)
        if i>=32:
            return sample(a,1.264+.015*(36-i)**2/16)
        def strap(k):
            t=(k-13)/11
            x=sign*(.081+.075*t)
            y=(.061-.007*t) if back else (-.083+.013*t)
            return V((x,y,shoulder(x,y)))
        if i in range(13,25):return strap(i)
        if i<13:
            t=i/13
            p=strap(13)
            depth=(.109 if back else -.166)
            z=1.5 if back else 1.409
            return V((p.x*t,mix(depth,p.y,t**1.93),mix(z,p.z,t**1.356)))
        p=strap(24)
        q=sample(math.copysign((40 if back else 32)*pi/72,a),1.279)
        t=(i-24)/8
        return V((mix(p.x,q.x,t**.826),mix(p.y,q.y,t**2.03),mix(p.z,q.z,t**.865)))
    cap=[top(a) for a in angles]
    for z in height:
        row=[]
        for a,p in zip(angles,cap):
            t=unit((z-1.237)/.309)
            q=min(1.237,z)+t*(p.z-1.237)
            pos=sample(a,min(q,1.455))
            pos.z=q
            if t:
                w=t**3
                pos=V((mix(pos.x,p.x,w),mix(pos.y,p.y,w),q))
                # Trace from outside across the front/back near the armholes.
                # This keeps the shirt inside the shell through the high arc.
                if q>1.349 and abs(pos.x)<.173:
                    sign=math.copysign(1,pos.y)
                    hit=bvh.ray_cast((pos.x,sign*.205,q),(0,-sign,0),.21)[0]
                    if hit and abs(hit.y)>.024:
                        bend=unit((q-1.349)/.073)*unit((1-t)*11)
                        pos.y+=sign*max(0,(hit.y-pos.y)*sign+.012)*bend
            row.append((pos,(.5+a/(2*pi),(q-.96)/.63)))
        rows.append(row)
    for sign in (-1,1):
        arch=[]
        for t in steps(22):
            edge=[]
            for idx in range(13,25):
                front,uv=rows[-1][72+sign*idx]
                rear,rev=rows[-1][72+sign*(72-idx)]
                v=front.lerp(rear,t)
                v.x+=sign*sin(t*pi)*.006
                v.z=shoulder(v.x,v.y)+sin(t*pi)*.002
                edge.append((v,(uv[0],(v.z-.96)/.63)))
            arch.append(edge)
        patch(g,'Aspen',arch,sign<0)
        # Hem folds into the arm and neck openings. Do not double the faces
        # under the joined shoulder strip.
        for k in (0,-1):
            fold=[[row[k] for row in arch]]
            for d in (.002,.0115,.017):
                fold.append([(p-Z*d+X*sign*min(.0025,d)*(1 if k==0 else -1),(u,v-.011*d/.017))for p,(u,v) in fold[0]])
            patch(g,'Aspen',fold,(k==0)==(sign<0))
    def facing(section,upper):
        inside=[]
        for p,(u,v) in section:
            inside.append((V((p.x*.898,p.y*.858,p.z+(-.013 if upper else .004))),(u,v-.019)))
        patch(g,'Aspen',[section,inside] if upper else [inside,section])
    for lo,hi in [(0,13),(24,48),(59,85),(96,120),(131,144)]:
        facing(rows[-1][lo:hi+1],True)
    facing(rows[0],False)
    patch(g,'Aspen',rows)
    mesh=g.mesh_for(kit,'Canyon vest')
    import bmesh
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=.000045)
    bm.to_mesh(mesh);bm.free()
    for f in mesh.polygons:f.use_smooth=True
    v=bpy.data.objects.new('Canyon vest',mesh)
    kit.scene.collection.objects.link(v)
    v.parent=rig
    v.modifiers.new('Rest seam weights','ARMATURE').object=rig
    for group in shirt.vertex_groups:v.vertex_groups.new(name=group.name)
    for pt in mesh.vertices:
        x,y,z=pt.co
        # The vest follows the torso, never a nearest wrist or bent sleeve.
        ref=V((max(-.143,min(.143,x)),y,max(1.077,z)))
        p,_,tri,_=bvh.find_nearest(ref)
        ids=faces[tri]
        coeff=barycentric_transform(p,*(coords[i] for i in ids),V((1,0,0)),V((0,1,0)),V((0,0,1)))
        influence={}
        for idx,w in zip(ids,coeff):
            for a in src.vertices[idx].groups:
                name=shirt.vertex_groups[a.group].name
                if any(t in name for t in ('Elbow','Forearm','Hand','Arm')):continue
                influence[a.group]=influence.get(a.group,0)+w*a.weight
        inf=sorted([(j,w) for j,w in influence.items() if w>.0005],key=lambda t:-t[1])[:4]
        if not inf:inf=[(v.vertex_groups['WW_Chest' if z>1.25 else 'WW_Spine'].index,1)]
        total=sum(pair[1] for pair in inf)
        for group,weight in inf:v.vertex_groups[group].add([pt.index],weight/total,'REPLACE')
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=rig
    rig.select_set(True);v.select_set(True)
    bpy.ops.export_scene.fbx(filepath=str(DATA/'FieldVest.fbx'),use_selection=True,
        object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_ALL',mesh_smooth_type='FACE',
        add_leaf_bones=False,use_mesh_modifiers=False,use_armature_deform_only=False,bake_anim=False,
        use_custom_props=False,axis_forward='-Z',axis_up='Y',path_mode='STRIP')
    # Keep the original material assignment out of the FBX. Include a shirt
    # fitting guide in Blender to check the silhouette and arm clearance.
    shirt.data.materials.clear()
    shirt.data.materials.append(kit.materials['Overcast'])
    rig.hide_set(True)
    print('Vest',len(mesh.vertices),len(mesh.polygons),'faces')

def main():
    kit=Kit('Fabrics')
    cotton(kit)
    quilting(kit)
    vest(kit)
    kit.save(file_arg())

if __name__=='__main__':main()
