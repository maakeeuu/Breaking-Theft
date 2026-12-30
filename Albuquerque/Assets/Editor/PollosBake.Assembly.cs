using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;
public static partial class PollosBake
{
    static bool IsMark(string n)=>Prefix(n,"QA_")||Prefix(n,"SFX_")||Prefix(n,"LAMP_")||Prefix(n,"SEAT_")||Prefix(n,"FACE_")||Prefix(n,"NPC_")||Prefix(n,"STORY_")||Prefix(n,"LOOK_LAMP_");
    static AudioSource Audio(Transform t,AudioClip clip,bool loop,float min,float max){
        var s=t.gameObject.AddComponent<AudioSource>();s.playOnAwake=false;s.loop=loop;s.clip=clip;s.spatialBlend=1;s.dopplerLevel=0;
        s.rolloffMode=AudioRolloffMode.Logarithmic;s.minDistance=min;s.maxDistance=max;s.volume=loop?0:.46f;s.priority=loop?210:165;return s;
    }
    static Light Fixture(Transform t){
        bool ext=Prefix(t.name,"LAMP_EXT"), back=Prefix(t.name,"LAMP_SVC");
        bool porch=Prefix(t.name,"LAMP_EXT_PORCH"), pendant=Prefix(t.name,"LAMP_DIN_Pendant");
        bool menu=t.name=="LAMP_DIN_MenuWash";
        var l=t.gameObject.AddComponent<Light>();l.type=LightType.Spot;
        var hd=t.gameObject.GetComponent<HDAdditionalLightData>();
        if(!hd)hd=t.gameObject.AddComponent<HDAdditionalLightData>();
        var p=t.localPosition;
        // Real practicals on perimeter/inter-room walls need occlusion. Small
        // centre table pools and sky/ceiling fills have tight local influence.
        bool edge=porch||back||(!pendant && !ext && (Mathf.Abs(p.x)>4f ||p.z<-2.9f||p.z>7.5f)) ||
                  (pendant && Mathf.Abs(p.x)>5.6f);
        hd.EnableShadows(edge&&!menu);hd.SetShadowResolutionOverride(true);hd.SetShadowResolution(256);
        hd.shadowUpdateMode=ShadowUpdateMode.OnEnable;hd.preserveCachedShadow=false;
        l.color=porch?new Color(.60f,.96f,.75f):ext?new Color(1,.87f,.67f):back?new Color(1f,.982f,.933f):new Color(1f,.95f,.84f);
        t.localRotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
        l.lightUnit=LightUnit.Candela;
        l.intensity=menu?0:porch?155:ext?105:back?190:pendant?58:176;
        l.range=porch?4.7f:ext?6.5f:back?4.7f:pendant?2.45f:4.7f;
        l.spotAngle=pendant?143:152;l.innerSpotAngle=pendant?113:128;
        l.shapeRadius=pendant?.17f:porch?.20f:.26f;
        l.enabled=false;return l;
    }
    static void AddDiffuseFill(Transform parent,List<Light> lights)
    {
        // Physically plausible local approximation to second-bounce irradiance.
        // Broad upward-facing washes are separated from directional practicals,
        // confined to room-size ranges, no huge shadowed point-light cubemaps.
        void Add(string id,Vector3 position,Vector3 direction,Color color,float cd,float range,float angle){
            var t=Mark(parent,id,position);
            t.localRotation=Quaternion.LookRotation(direction,Mathf.Abs(direction.y)>.9f?Vector3.forward:Vector3.up);
            var light=t.gameObject.AddComponent<Light>();light.type=LightType.Spot;
            var hd=t.gameObject.AddComponent<HDAdditionalLightData>();hd.EnableShadows(false);
            light.color=color;light.lightUnit=LightUnit.Candela;light.intensity=cd;
            light.range=range;light.spotAngle=angle;light.innerSpotAngle=angle*.84f;
            light.shapeRadius=.32f;light.enabled=false;lights.Add(light);
        }
        foreach(float x in new[]{-3.85f,3.85f})
            foreach(float z in new[]{-.9f,3.35f,6.85f})
                Add($"LAMP_DIN_Bounce_{(x<0?"L":"R")}_{z}",new Vector3(x,1.70f,z),Vector3.up,
                    new Color(1,.92f,.78f),55,3.05f,154);
        Add("LAMP_SVC_Bounce_W1",new Vector3(-3.7f,1.64f,11.67f),Vector3.up,new Color(1,.96f,.85f),68,2.85f,153);
        Add("LAMP_SVC_Bounce_W2",new Vector3(-3.7f,1.64f,15.77f),Vector3.up,new Color(1,.96f,.85f),68,2.85f,153);
        Add("LAMP_SVC_Bounce_E1",new Vector3(1.0f,1.64f,12.25f),Vector3.up,new Color(1,.96f,.85f),60,2.8f,153);
        Add("LAMP_SVC_Bounce_E2",new Vector3(.3f,1.64f,17.1f),Vector3.up,new Color(1,.96f,.85f),60,2.8f,153);
        Add("LAMP_SVC_Bounce_Office",new Vector3(4.96f,1.69f,16.0f),Vector3.up,new Color(1,.94f,.81f),58,2.22f,151);
        foreach(var x in new[]{-3.45f,3.45f})
            Add(x<0?"LAMP_EXT_PorchBounce_L":"LAMP_EXT_PorchBounce_R",new Vector3(x,1.17f,-5.18f),
                new Vector3(0,.15f,1),new Color(1,.86f,.69f),520,3.35f,133);
    }
    public static void BakeAndBuildQA(){Bake(); Production.BuildQA();}
    public static void BakeAndBuildRelease(){Bake(); Production.Build();}
    [MenuItem("ABQ/Landmarks/Bake Los Pollos")]
    public static void Bake(){
        Folder(Gen+"Meshes");Folder(Gen+"Materials");Folder("Assets/Resources/Landmarks");
        var files=Directory.GetFiles(Src,"*.fbx").OrderBy(x=>x,StringComparer.Ordinal).ToArray();
        foreach(var n in new[]{"Exterior","Interior","Service"})Check(files.Any(f=>Path.GetFileNameWithoutExtension(f)==n),"missing "+n+".fbx");
        var mats=LoadMaterials();var dst=new GameObject("LosPollos");var source=new GameObject("Baking inputs");
        try{
            var geom=Child(dst.transform,"Static geometry");var collisions=Child(dst.transform,"Collision");
            var doorsRoot=Child(dst.transform,"Doors");var panesRoot=Child(dst.transform,"Glazing");var anchors=Child(dst.transform,"Anchors");
            var lights=new List<Light>();var motors=new List<AudioSource>();var hinges=new List<ABQ.SaulOfficeDoor>();var catches=new List<AudioSource>();
            var marks=new Dictionary<string,Transform>(StringComparer.Ordinal);var coll=new Dictionary<string,BoxCollider>(StringComparer.Ordinal);
            var uniqueDoor=new HashSet<string>();var uniquePane=new HashSet<string>(); 
            var latch=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/SolMesa/Latch.wav");
            var fan=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Resources/SolMesa/Fan.wav");
            Check(latch&&fan,"existing local fan/latch clips unavailable");
            int tris=0,renderers=0,colCount=0; 
            foreach(var file in files){
                var path=file.Replace('\\','/');var fm=Path.GetFileNameWithoutExtension(path);
                var imported=AssetDatabase.LoadAssetAtPath<GameObject>(path);Check(imported,"invalid FBX "+path);
                var inst=Object.Instantiate(imported,source.transform,false);var all=inst.GetComponentsInChildren<Transform>(true);
                var correct=Correction(all);var rigs=new Dictionary<Transform,Rig>();
                Vector3 Pos(Transform n)=>correct.MultiplyPoint3x4(n.position);
                foreach(var n in all){
                    if(Prefix(n.name,"DOOR_")&&!n.GetComponent<MeshFilter>()){
                        var id=Id(n.name,5);Check(uniqueDoor.Add(id),"duplicate door "+id);
                        var tip=all.SingleOrDefault(p=>p.name=="TIP_"+id);Check(tip&&tip.IsChildOf(n),"missing matching TIP under door "+id);
                        var p=Mark(doorsRoot,n.name,Pos(n));var v=Pos(tip)-p.localPosition;
                        Check(Mathf.Abs(v.y)<.06f,"hinge/tip heights differ "+id);v.y=0;
                        Check(v.magnitude>.68f&&v.magnitude<1.6f,"door width outside range "+id+" "+v);
                        rigs.Add(n,new Rig{pivot=p,tip=Pos(tip),axis=v.normalized,width=v.magnitude});
                    }
                    if(!IsMark(n.name)||n.GetComponent<MeshFilter>())continue;
                    var m=Mark(anchors,n.name,Pos(n));Check(!marks.ContainsKey(n.name),"duplicate marker "+n.name);marks.Add(n.name,m);
                    if(Prefix(n.name,"LAMP_"))lights.Add(Fixture(m));
                    if(Prefix(n.name,"SFX_")){
                        bool refrigerator=n.name.IndexOf("FRIDGE",StringComparison.OrdinalIgnoreCase)>=0;
                        if(refrigerator||n.name.IndexOf("HOOD",StringComparison.OrdinalIgnoreCase)>=0){
                            var s=Audio(m,fan,true,refrigerator?1.1f:1.55f,refrigerator?8.2f:10.4f);
                            s.pitch=refrigerator?.67f:.94f;motors.Add(s);
                        }
                    }
                }
                var byPacket=new Dictionary<(Transform parent,string name,string mat),Geometry>();
                var epart=Child(geom,fm);var moving=new HashSet<Transform>();
                foreach(var mf in inst.GetComponentsInChildren<MeshFilter>(true)){
                    var srcMesh=mf.sharedMesh;if(!srcMesh)continue;
                    var n=mf.name;bool box=Prefix(n,"COL_"), mesh=Prefix(n,"COLM_"), pane=Prefix(n,"PANE_");
                    Rig rig=null;for(var p=mf.transform;p;p=p.parent)if(rigs.TryGetValue(p,out rig))break;
                    var to=correct*mf.transform.localToWorldMatrix;
                    if(rig!=null)to=Matrix4x4.Translate(-rig.pivot.localPosition)*to;
                    var parent=rig?.pivot??collisions;
                    if(box||mesh){
                        if(box){
                            var points=srcMesh.vertices.Select(to.MultiplyPoint3x4).ToArray();
                            var b=Box(parent.gameObject,n,points);Check(!coll.ContainsKey(n),"duplicate collision name "+n);coll.Add(n,b);
                            Query(b,n);
                            if(rig!=null)rig.corners.AddRange(points);
                        }else{
                            Check(rig==null,"dynamic triangle mesh "+n);var packet=new Geometry();
                            for(int sub=0;sub<srcMesh.subMeshCount;sub++)packet.Add(srcMesh,sub,to);
                            var baked=packet.Save(n+"_physics");var t=Child(parent,n);var phys=t.gameObject.AddComponent<MeshCollider>();
                            phys.sharedMesh=baked;var q=Child(t,"SHOT_"+n);q.gameObject.layer=ABQ.Revolver.TargetLayer;
                            var shot=q.gameObject.AddComponent<MeshCollider>();shot.sharedMesh=baked;shot.excludeLayers=~0;
                        }
                        colCount++;continue;
                    }
                    var rr=mf.GetComponent<MeshRenderer>();if(!rr)continue;
                    var slots=rr.sharedMaterials;Check(slots.Length==srcMesh.subMeshCount,"FBX missing material slots "+n);
                    if(pane){
                        Check(uniquePane.Add(n)&&slots.Length==1,"expected one clear window material and unique id: "+n);
                        Check(slots[0]&&mats.ContainsKey(slots[0].name),"window material unmapped: "+n);
                        var m=mats[slots[0].name];Check(m.GetFloat("_SurfaceType")>.5f,"window must have transparent material "+n);
                        var packet=new Geometry();packet.Add(srcMesh,0,to);
                        var view=View(rig?.pivot??panesRoot,n,packet,m);
                        // Rectangular window panes are axis-aligned in the site or in
                        // the unrotated closed leaf's local frame. With bevelled
                        // edges the enclosing thin AABB still matches the sightline.
                        var b=packet.bounds;float thin=Mathf.Min(b.size.x,b.size.z);
                        Check(b.size.y>.07f&&Mathf.Max(b.size.x,b.size.z)>.07f&&thin<.12f,"pane is not a thin upright slab "+n+" "+b.size);
                        var physical=Child(rig?.pivot??panesRoot,"MOV_"+n).gameObject.AddComponent<BoxCollider>();physical.center=b.center;
                        physical.size=new Vector3(Mathf.Max(.014f,b.size.x),Mathf.Max(.014f,b.size.y),Mathf.Max(.014f,b.size.z));
                        var q=Query(physical,n);q.gameObject.AddComponent<ABQ.SaulOfficePane>().Configure(q,view,physical,Array.Empty<MeshRenderer>());
                        if(rig!=null)rig.corners.AddRange(new[]{b.min,b.max});
                        tris+=packet.tris.Count/3;renderers++;continue;
                    }
                    for(int i=0;i<slots.Length;i++){
                        if(srcMesh.GetIndexCount(i)==0)continue;
                        Check(slots[i]&&mats.ContainsKey(slots[i].name),fm+"/"+n+": unmapped material "+slots[i]?.name);
                        var mat=slots[i].name;var at=to.MultiplyPoint3x4(srcMesh.bounds.center);
                        // Give room/cell batches independent frustum bounds and cull small
                        // props before silhouettes; moving leaves never join a static packet.
                        string cell=rig!=null?rig.pivot.name:fm+"_"+Mathf.FloorToInt(at.x/8)+"_"+Mathf.FloorToInt(at.z/8);
                        string name=cell+"_"+mat;var k=(rig?.pivot??epart,name,mat);
                        if(!byPacket.TryGetValue(k,out var data))byPacket.Add(k,data=new Geometry());data.Add(srcMesh,i,to);
                        if(rig!=null)moving.Add(rig.pivot);
                    }
                }
                foreach(var kv in byPacket){
                    var (p,n,m)=kv.Key;var g=kv.Value;if(g.tris.Count==0)continue;
                    var r=View(p,n,g,mats[m]);tris+=g.tris.Count/3;renderers++;
                }
                // Groups evaluated by region/visual footprint, not per prop. Hide complete
                // interiors only at significant distance; retain the building's silhouette.
                if(epart.childCount>0){
                    var rs=epart.GetComponentsInChildren<Renderer>(true);
                    var lod=epart.gameObject.AddComponent<LODGroup>();lod.SetLODs(new[]{new LOD(fm.StartsWith("Exterior")?.003f:.038f,rs)});lod.RecalculateBounds();
                }
                foreach(var kv in rigs){
                    var rig=kv.Value;var id=Id(kv.Key.name,5);Check(moving.Contains(rig.pivot)&&rig.corners.Count>0,"empty moving door "+id);
                    var normal=Vector3.Cross(Vector3.up,rig.axis);float half=rig.corners.Max(p=>Mathf.Abs(Vector3.Dot(p,normal)));
                    Check(half<.16f&&half>.003f,"unexpected door thickness "+id+" "+half);
                    var hinge=rig.pivot.gameObject.AddComponent<ABQ.SaulOfficeDoor>();hinge.Configure(id,rig.axis,rig.width,Mathf.Max(.015f,half),90);
                    hinges.Add(hinge);var sonic=Mark(rig.pivot,"Latch",rig.axis*(rig.width-.12f)+Vector3.up*1.03f);
                    catches.Add(Audio(sonic,latch,false,1f,13f));
                }
                Object.DestroyImmediate(inst);
            }
            foreach(var l in lights) if(marks.TryGetValue("LOOK_"+l.name,out var target))
            {
                var v=target.position-l.transform.position;
                Check(v.sqrMagnitude>.04f, "invalid light aim "+l.name);
                l.transform.rotation=Quaternion.LookRotation(v.normalized);
            }
            AddDiffuseFill(anchors,lights);
            // Only two principal practicals update moving-character shadows at
            // gameplay cadence. All local shadow maps are bounded to 256 px and
            // every fixture is disabled away from the restaurant.
            foreach(var zone in new[]{"LAMP_DIN_","LAMP_SVC_"})
            {
                var key=lights.Where(l=>Prefix(l.name,zone)&&!l.name.Contains("_Bounce_")&&l.intensity>0).OrderBy(l=>(l.transform.localPosition-new Vector3(1,2.7f,9.3f)).sqrMagnitude).FirstOrDefault();
                if(key){var hd=key.GetComponent<HDAdditionalLightData>();hd.EnableShadows(true);hd.shadowUpdateMode=ShadowUpdateMode.EveryFrame;}
            }
            int seats=0;
            foreach(var kv in marks.Where(v=>Prefix(v.Key,"SEAT_"))){
                string id=Id(kv.Key,5);
                Check(marks.TryGetValue("FACE_"+id,out var f)&&coll.TryGetValue("COL_SEAT_"+id,out _),"missing seat face or proxy "+id);
                var b=coll["COL_SEAT_"+id];var centre=kv.Value.position;var forward=Vector3.ProjectOnPlane(f.position-centre,Vector3.up).normalized;
                Check(forward.sqrMagnitude>.99f,"degenerate seat "+id);
                var inv=b.transform.InverseTransformDirection(forward);
                float depth=Mathf.Abs(inv.x)*b.size.x+Mathf.Abs(inv.y)*b.size.y+Mathf.Abs(inv.z)*b.size.z;
                Check(depth>.17f&&depth<1.6f,"invalid seat proxy depth "+id);
                b.gameObject.AddComponent<ABQ.PollosSeat>().Configure(centre,forward,depth);seats++;
            }
            Check(hinges.Count>=4&&uniquePane.Count>=12&&seats>0&&colCount>=20,"incomplete architectural integration");
            Check(motors.Count>0&&lights.Count>0,"missing practical lights or equipment anchors");
            var litSurfaces=dst.GetComponentsInChildren<MeshRenderer>().Where(r=>r.sharedMaterial&&ABQ.PollosAmbience.IsPracticalSurface(r.sharedMaterial.name)).Cast<Renderer>().ToArray();
            dst.AddComponent<ABQ.PollosAmbience>().Configure(lights.ToArray(),motors.ToArray(),catches.ToArray(),hinges.ToArray(),litSurfaces);
            BuildLocalNavigation(dst,marks);
            var saved=PrefabUtility.SaveAsPrefabAsset(dst,Prefab);Check(saved,"could not save "+Prefab);AssetDatabase.SaveAssets();
            Debug.Log($"POLLOS BAKE OK {tris} triangles; {renderers} renderers ({files.Length} FBX parts), {colCount} physical solids, {uniquePane.Count} independent panes, {hinges.Count} physical leaves, {seats} seats, {lights.Count} local luminaires and {motors.Count} equipment loops.");
        }finally{Object.DestroyImmediate(dst);Object.DestroyImmediate(source);}
    }
}
