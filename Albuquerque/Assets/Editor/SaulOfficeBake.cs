using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

// Editor-time bake only: the player loads one static prefab, not four runtime FBX scenes.
public static class SaulOfficeBake
{
    const string Src = "Assets/Art/SaulOffice/";
    const string Gen = Src + "Baked/";
    const string Pre = "Assets/Resources/Landmarks/SaulOffice.prefab";
    static readonly string[] Names = { "Architecture", "SaulBranding", "Environment", "Interior" };
    [Serializable] sealed class Catalog { public int version; public Entry[] materials; }
    [Serializable] sealed class Entry
    {
        public string name, baseColor, baseMap, normalMap, maskMap, surface, emissionColor;
        public float metallic, smoothness, normalScale, tileX, tileY, alpha, alphaCutoff, emissionIntensity;
    }
    static void Require(bool ok, string error) { if (!ok) throw new InvalidDataException("Saul office: " + error); }
    static void Folder(string path)
    {
        path = path.TrimEnd('/');
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = path.Substring(0,path.LastIndexOf('/')); Folder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
    static Color ColorOf(string hex)
    {
        Require(ColorUtility.TryParseHtmlString(hex, out var col),"invalid sRGB colour " + hex);
        return col;
    }
    static Dictionary<string,Material> Materials()
    {
        var data = JsonUtility.FromJson<Catalog>(File.ReadAllText(Src+"SaulMaterialCatalog.json"));
        Require(data!=null && data.version==1 && data.materials!=null,"missing/incompatible material manifest.");
        var shader=Shader.Find("HDRP/Lit"); Require(shader,"HDRP/Lit missing");
        var lib=new Dictionary<string,Material>(StringComparer.Ordinal);
        foreach (var e in data.materials)
        {
            Require(e.name!=null && e.name.All(c=>char.IsLetterOrDigit(c)||c=='_'),"invalid material name: "+e.name);
            string file=Gen+"Materials/"+e.name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(file);
            bool fresh=!mat;
            if(fresh) mat=new Material(shader);
            mat.name=e.name; mat.shader=shader; mat.enableInstancing=true;
            bool glass=e.surface=="glass", cut=e.surface=="cutout";
            var tint=ColorOf(e.baseColor); tint.a=e.alpha;
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Metallic",e.metallic); mat.SetFloat("_Smoothness",e.smoothness);
            mat.SetFloat("_NormalScale",e.normalScale); mat.SetFloat("_SurfaceType",glass?1:0);
            mat.SetFloat("_BlendMode",0); mat.SetFloat("_DoubleSidedEnable",glass || cut ? 1:0);
            mat.SetFloat("_AlphaCutoffEnable",cut?1:0); mat.SetFloat("_AlphaCutoff",e.alphaCutoff);
            mat.SetFloat("_TransparentFogEnable",1); mat.SetFloat("_RefractionModel",0);
            mat.SetFloat("_ZWrite",glass?0:1); mat.SetFloat("_TransparentZWrite",0);
            mat.renderQueue=glass?(int)RenderQueue.Transparent:cut?(int)RenderQueue.AlphaTest:(int)RenderQueue.Geometry;
            foreach(var pair in new[]{("_BaseColorMap",e.baseMap),("_NormalMap",e.normalMap),("_MaskMap",e.maskMap)})
            {
                var tex=string.IsNullOrEmpty(pair.Item2)?null:AssetDatabase.LoadAssetAtPath<Texture2D>(Src+pair.Item2);
                Require(string.IsNullOrEmpty(pair.Item2)||tex, $"missing {e.name} texture {pair.Item2}");
                mat.SetTexture(pair.Item1,tex);
            }
            mat.SetTextureScale("_BaseColorMap", new Vector2(e.tileX,e.tileY));
            var emission=ColorOf(e.emissionColor)*e.emissionIntensity;
            mat.SetColor("_EmissiveColor", emission); mat.SetColor("_EmissiveColorLDR",ColorOf(e.emissionColor));
            mat.SetFloat("_EmissiveIntensity",e.emissionIntensity); mat.SetFloat("_UseEmissiveIntensity",0);
            // Preserve the artist-authored colored tubes of the localized
            // OPEN sign rather than turning the cutout into a white emissive.
            if(e.name=="SGB_OpenPrint" && !string.IsNullOrEmpty(e.baseMap))
                mat.SetTexture("_EmissiveColorMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Src+e.baseMap));
            HDMaterial.ValidateMaterial(mat);
            if(fresh) AssetDatabase.CreateAsset(mat,file); else EditorUtility.SetDirty(mat);
            lib.Add(e.name,mat);
        }
        return lib;
    }
    sealed class Geometry
    {
        internal readonly List<Vector3> pos=new(),norm=new();
        internal readonly List<Vector4> tang=new();
        internal readonly List<Vector2> uv=new();
        internal readonly List<int> tris=new();
        internal Bounds bounds;
        internal void Add(Mesh src,int sub,Matrix4x4 to)
        {
            var v=src.vertices; var n=src.normals; var u=src.uv; var t=src.tangents;
            var transNorm=to.inverse.transpose;
            var map=new Dictionary<int,int>();
            var indices=src.GetTriangles(sub);
            bool flip=to.determinant<0;
            int Write(int i)
            {
                if(map.TryGetValue(i,out int id))return id;
                id=pos.Count; map[i]=id;
                var p=to.MultiplyPoint3x4(v[i]); pos.Add(p);
                if(id==0)bounds=new Bounds(p,Vector3.zero);else bounds.Encapsulate(p);
                norm.Add(n.Length==v.Length?transNorm.MultiplyVector(n[i]).normalized:Vector3.up);
                uv.Add(u.Length==v.Length?u[i]:default);
                Vector4 tangent = t.Length==v.Length?t[i]:new Vector4(1,0,0,1);
                Vector3 dir=to.MultiplyVector((Vector3)tangent).normalized;
                tang.Add(new Vector4(dir.x,dir.y,dir.z,tangent.w*(flip?-1:1)));
                return id;
            }
            for(int i=0;i<indices.Length;i+=3)
            {
                tris.Add(Write(indices[i])); tris.Add(Write(indices[i+(flip?2:1)])); tris.Add(Write(indices[i+(flip?1:2)]));
            }
        }
        internal Mesh Save(string name)
        {
            var mesh=new Mesh{name=name,indexFormat=pos.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(pos);mesh.SetNormals(norm);mesh.SetTangents(tang);mesh.SetUVs(0,uv);
            mesh.SetTriangles(tris,0);mesh.bounds=bounds;
            string file=Gen+"Meshes/"+name+".asset";
            var old=AssetDatabase.LoadAssetAtPath<Mesh>(file);
            if(old){ EditorUtility.CopySerialized(mesh,old); EditorUtility.SetDirty(old); Object.DestroyImmediate(mesh); mesh=old;}
            else AssetDatabase.CreateAsset(mesh,file);
            return mesh;
        }
    }
    static BoxCollider Box(GameObject parent,string name,Vector3[] points)
    {
        var p=new List<Vector3>(8);
        foreach(var v in points)if(!p.Any(w=>(v-w).sqrMagnitude<0.00000001f))p.Add(v);
        Require(p.Count==8, $"{name}: expected one six-faced box, got {p.Count} distinct corners");
        var o=p[0]; var d=p.Skip(1).Select(c=>c-o).ToArray();
        for(int i=0;i<d.Length;i++)for(int j=i+1;j<d.Length;j++)for(int k=j+1;k<d.Length;k++)
        {
            var vx=d[i];var vy=d[j];var vz=d[k];
            var x=vx.normalized;var y=vy.normalized;var z=vz.normalized;
            if(Mathf.Abs(Vector3.Dot(x,y))>.002f||Mathf.Abs(Vector3.Dot(x,z))>.002f||Mathf.Abs(Vector3.Dot(y,z))>.002f)continue;
            var goal=o+vx+vy+vz;
            if(!p.Any(w=>(w-goal).sqrMagnitude<.000001f))continue;
            var box=new GameObject(name);box.transform.SetParent(parent.transform,false);
            box.transform.SetLocalPositionAndRotation(o+(vx+vy+vz)*.5f,Quaternion.LookRotation(z,y));
            var collider=box.AddComponent<BoxCollider>();collider.size=new Vector3(vx.magnitude,vy.magnitude,vz.magnitude);
            return collider;
        }
        throw new InvalidDataException("Can't derive an oriented box: "+name);
    }
    static BoxCollider ShotBox(BoxCollider physical, string label)
    {
        var queryObject=new GameObject(label);
        queryObject.layer=ABQ.Revolver.TargetLayer;
        queryObject.transform.SetParent(physical.transform,false);
        var query=queryObject.AddComponent<BoxCollider>();
        query.center=physical.center;query.size=physical.size;
        // Layer 30 is the existing revolver query mask. Never make this
        // duplicate a second physical barrier for walking, cars or ragdolls.
        query.excludeLayers=~0;
        return query;
    }
    sealed class DoorRig
    {
        internal string id;
        internal Transform input;
        internal GameObject root;
        internal Vector3 pivot;
        internal float swing;
        internal readonly List<Vector3> corners=new();
        internal readonly Dictionary<string,Geometry> frame=new();
    }
    static Vector3 Horizontal(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
    static Dictionary<Transform,DoorRig> Doors(IEnumerable<GameObject> inputs,GameObject parent,Matrix4x4 correction)
    {
        var result=new Dictionary<Transform,DoorRig>();
        foreach(var assembly in inputs)
        {
            var nodes=assembly.GetComponentsInChildren<Transform>(true);
            foreach(var h in nodes.Where(t=>t.name.StartsWith("HINGE_",StringComparison.Ordinal)))
            {
                string id=h.name.Substring(6);
                var input=nodes.SingleOrDefault(t=>t.name=="DOOR_"+id);
                var swing=nodes.SingleOrDefault(t=>t.name=="SWING_"+id);
                Require(input && swing && h.IsChildOf(input) && swing.IsChildOf(input),"invalid door hierarchy "+id);
                var pivot=correction.MultiplyPoint3x4(h.position);
                Require(Vector3.Distance(pivot,correction.MultiplyPoint3x4(input.position))<.035f
                    && Vector3.Distance(pivot,correction.MultiplyPoint3x4(swing.position))<.035f,"hinge/leaf/swing pivot mismatch "+id);
                // FBX may preserve axis-conversion transforms on nodes. Measure
                // the author's two local orientations in corrected Unity space.
                Vector3 side=Vector3.right;
                if(Horizontal(correction.MultiplyVector(h.TransformDirection(side))).sqrMagnitude<.25f)side=Vector3.forward;
                var a=Horizontal(correction.MultiplyVector(h.TransformDirection(side)));
                var b=Horizontal(correction.MultiplyVector(swing.TransformDirection(side)));
                float turn=Vector3.SignedAngle(a,b,Vector3.up);
                Require(Mathf.Abs(turn)>75 && Mathf.Abs(turn)<108,"invalid authored swing "+id+": "+turn);
                var root=new GameObject("DOOR_"+id);root.transform.SetParent(parent.transform,false);root.transform.localPosition=pivot;
                result.Add(input,new DoorRig{id=id,input=input,root=root,pivot=pivot,swing=turn});
            }
        }
        foreach(string id in new[]{"SAUL_ENTRY","SAUL_STUDY","SAUL_SECRETARY"})
            Require(result.Values.Count(r=>r.id==id)==1,"missing required movable door "+id);
        return result;
    }
    static DoorRig InDoor(Transform node,Dictionary<Transform,DoorRig> doors)
    {
        for(var p=node;p;p=p.parent)if(doors.TryGetValue(p,out var rig))return rig;
        return null;
    }
    static MeshRenderer RenderPacket(Geometry geo,string name,Transform parent,Material mat,ref int tris)
    {
        var part=new GameObject(name);part.transform.SetParent(parent,false);
        var mesh=geo.Save(name);part.AddComponent<MeshFilter>().sharedMesh=mesh;
        var rr=part.AddComponent<MeshRenderer>();rr.sharedMaterial=mat;tris+=geo.tris.Count/3;
        rr.shadowCastingMode=mat.GetFloat("_SurfaceType")>.5f?ShadowCastingMode.Off:ShadowCastingMode.On;
        rr.lightProbeUsage=LightProbeUsage.Off;
        return rr;
    }
    static void CompleteDoor(DoorRig rig)
    {
        Require(rig.corners.Count>=8,"missing moving physical leaf "+rig.id);
        Bounds envelope=new Bounds(rig.corners[0],Vector3.zero);
        foreach(var point in rig.corners)envelope.Encapsulate(point);
        // All three doors are authored parallel to the office's local axes.
        // Derive the actual closed segment from the leaf's collision, rather
        // than assume a global left/right hinge or use a renderer bounding box.
        bool x=envelope.size.x>envelope.size.z;
        var along=x?Vector3.right*Mathf.Sign(envelope.center.x):Vector3.forward*Mathf.Sign(envelope.center.z);
        var normal=Vector3.Cross(Vector3.up,along);
        float width=rig.corners.Max(p=>Vector3.Dot(p,along));
        float thickness=rig.corners.Max(p=>Mathf.Abs(Vector3.Dot(p,normal)));
        Require(width>.85f && width<1.6f && thickness<.18f,"invalid closed leaf dimensions "+rig.id+": "+width+", "+thickness);
        rig.root.AddComponent<ABQ.SaulOfficeDoor>().Configure(rig.id,along,width,Mathf.Max(.015f,thickness),rig.swing);
        Debug.Log($"SAUL DOOR {rig.id}: hinge {rig.pivot}, width {width:F3}, open yaw {rig.swing:F1}, closed initially");
    }
    static void Practical(GameObject parent,string name,Vector3 position,Color colour,float range,float candela)
    {
        var go=new GameObject(name);go.transform.SetParent(parent.transform,false);go.transform.localPosition=position;
        var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=colour;
        light.lightUnit=LightUnit.Candela;light.intensity=candela;light.range=range;light.shadows=LightShadows.None;
        if(!go.TryGetComponent<HDAdditionalLightData>(out _))go.AddComponent<HDAdditionalLightData>();
    }
    static void Spot(GameObject parent,string name,Vector3 position,Vector3 direction,Color color,float candela,float range,float angle)
    {
        var go=new GameObject(name);go.transform.SetParent(parent.transform,false);
        // Only lights tied to fixtures authored inside/on this landmark.
        go.transform.SetLocalPositionAndRotation(position,Quaternion.LookRotation(direction,Vector3.forward));
        var light=go.AddComponent<Light>();light.type=LightType.Spot;light.color=color;
        light.lightUnit=LightUnit.Candela;light.intensity=candela;light.range=range;
        light.spotAngle=angle;light.innerSpotAngle=angle*.60f;light.shadows=LightShadows.None;
        if(!go.TryGetComponent<HDAdditionalLightData>(out _))go.AddComponent<HDAdditionalLightData>();
    }
    [MenuItem("ABQ/Landmarks/Bake Saul office")]
    public static void Bake()
    {
        Folder(Gen+"Meshes"); Folder(Gen+"Materials"); Folder("Assets/Resources/Landmarks");
        var mats=Materials();
        var src=new GameObject("Baking inputs");var dst=new GameObject("SaulOffice");
        try
        {
            var sourceNodes=new List<GameObject>();
            foreach(var name in Names)
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Src+name+".fbx");
                Require(asset, "Missing Blender export: "+name+".fbx");
                var instance=Object.Instantiate(asset,src.transform,false); instance.name=name;sourceNodes.Add(instance);
            }
            var marker=sourceNodes[0].GetComponentsInChildren<Transform>(true);
            Vector3 Loc(string name) { var t=marker.SingleOrDefault(a=>a.name==name); Require(t,"Missing "+name);return t.position; }
            var front=Loc("SAUL_FrontMarker");var right=Loc("SAUL_RightMarker");
            var yaw=Quaternion.Euler(0,Vector3.SignedAngle(Vector3.ProjectOnPlane(front,Vector3.up),Vector3.back,Vector3.up),0);
            var correct=Matrix4x4.Scale(new Vector3((yaw*right).x<0?-1:1,1,1))*Matrix4x4.Rotate(yaw);
            var f=correct.MultiplyPoint3x4(front);var r=correct.MultiplyPoint3x4(right);
            Require(Vector3.Distance(correct.MultiplyPoint3x4(Loc("SAUL_UpMarker")),Vector3.up*3)<.03f,"upright landmark marker");
            Require(Vector3.Distance(f,new Vector3(0,.1f,-5.5f))<.05f && Vector3.Distance(r,new Vector3(4,.1f,0))<.12f,
                $"FBX basis/metres wrong: corrected front={f} right={r}");
            var coll=new GameObject("Collision");coll.transform.SetParent(dst.transform,false);
            var doorRoot=new GameObject("Doors");doorRoot.transform.SetParent(dst.transform,false);
            var glazing=new GameObject("Glazing");glazing.transform.SetParent(dst.transform,false);
            var doors=Doors(sourceNodes,doorRoot,correct);
            var batches=new Dictionary<(string layer,string key,string mat),Geometry>();
            var panes=new Dictionary<string, MeshRenderer>();
            var markings=new Dictionary<string, List<MeshRenderer>>();
            var physicalPanes=new Dictionary<string,BoxCollider>();
            var queryPanes=new Dictionary<string,BoxCollider>();
            int triCount=0, physicalCount=0, queryCount=0;
            foreach(var layer in sourceNodes)
            {
                foreach(var mf in layer.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mesh=mf.sharedMesh;if(!mesh)continue;
                    var to=correct*mf.transform.localToWorldMatrix;string obj=mf.name;
                    var door=InDoor(mf.transform,doors);
                    // The brand artist's entry decal resides in its own FBX,
                    // not the architectural hierarchy. Parent it under the same
                    // authored hinge as the glass, preserving its closed pose.
                    if(obj=="PRINT_SAUL_ENTRY_LEAF" || obj=="DOORPRINT_SAUL_ENTRY")
                    {
                        var entry=doors.Values.Single(rig=>rig.id=="SAUL_ENTRY");
                        Require(door==null || door==entry,"wrong hinge for entrance lettering");
                        door=entry;
                    }
                    if(door!=null)to=Matrix4x4.Translate(-door.pivot)*to;
                    if(obj.StartsWith("COL_",StringComparison.OrdinalIgnoreCase))
                    {
                        var corners=mesh.vertices.Select(v=>to.MultiplyPoint3x4(v)).ToArray();
                        var physical=Box(door!=null?door.root:coll,obj,corners);physicalCount++;
                        if(door!=null)door.corners.AddRange(corners);
                        if(obj.StartsWith("COL_PANE_",StringComparison.Ordinal))
                        {
                            string id=obj.Substring(9);
                            Require(!physicalPanes.ContainsKey(id),"duplicate pane physics "+id);
                            physicalPanes.Add(id,physical);
                            queryPanes.Add(id,ShotBox(physical,"SHOT_PANE_"+id));
                        }
                        else ShotBox(physical,"SHOT_"+obj.Substring(4));
                        queryCount++;continue;
                    }
                    var renderer=mf.GetComponent<MeshRenderer>();if(!renderer)continue;
                    var slots=renderer.sharedMaterials;
                    Require(slots.Length==mesh.subMeshCount,$"{obj} has mismatched material slots.");
                    bool isPane=obj.StartsWith("PANE_",StringComparison.Ordinal);
                    bool isPrint=obj.StartsWith("PRINT_",StringComparison.Ordinal);
                    if(isPane || isPrint)Require(slots.Length==1,"one independent pane/print must use exactly one render slot: "+obj);
                    for(int i=0;i<slots.Length;i++)
                    {
                        var mat=slots[i];Require(mat,$"{obj}: missing source material in slot {i}");
                        string id=mat.name;Require(mats.ContainsKey(id),$"{layer.name}/{obj}: unmapped Blender slot '{id}'");
                        if(isPane || isPrint)
                        {
                            var packet=new Geometry();packet.Add(mesh,i,to);
                            Require(packet.tris.Count>0,"empty pane/print "+obj);
                            var view=RenderPacket(packet,obj,door!=null?door.root.transform:glazing.transform,mats[id],ref triCount);
                            if(isPane)
                            {
                                Require(mats[id].GetFloat("_SurfaceType")>.5f,"pane is not transparent "+obj);
                                panes.Add(obj.Substring(5),view);
                            }
                            else
                            {
                                string paneId=obj.Substring(6);
                                if(!markings.TryGetValue(paneId,out var labels)){labels=new();markings.Add(paneId,labels);}
                                labels.Add(view);
                            }
                            continue;
                        }
                        if(door!=null)
                        {
                            if(!door.frame.TryGetValue(id,out var packet)){packet=new();door.frame.Add(id,packet);}
                            packet.Add(mesh,i,to); continue;
                        }
                        bool close=obj.StartsWith("Detail_",StringComparison.OrdinalIgnoreCase);
                        if(layer.name=="Architecture" && obj.Length>=3 && obj[0]=='A' && int.TryParse(obj.Substring(1,2),out int idnum))
                            close |= idnum==13||idnum==14||idnum==19||idnum==22||idnum==23||idnum==27||idnum==31||idnum==33||idnum==34||idnum==40||idnum==43;
                        string key=close?"Trim":"Core";
                        // Remaining decorative glass, e.g. bottles, stays in
                        // its original visual packet, not a window target.
                        if(mats[id].GetFloat("_SurfaceType")>.5f)key+="_Glass"+Mathf.RoundToInt(to.MultiplyPoint3x4(mesh.bounds.center).x/4);
                        var token=(layer.name,key,id);
                        if(!batches.TryGetValue(token,out var geo)){geo=new Geometry();batches.Add(token,geo);}
                        geo.Add(mesh,i,to);
                    }
                }
            }
            foreach(var door in doors.Values)
            {
                Require(door.frame.Count>0,"missing independent visual leaf "+door.id);
                foreach(var pair in door.frame)
                    RenderPacket(pair.Value,"DOOR_"+door.id+"_"+pair.Key,door.root.transform,mats[pair.Key],ref triCount);
                CompleteDoor(door);
            }
            Require(panes.Count==39 && panes.Count==physicalPanes.Count && panes.Keys.All(physicalPanes.ContainsKey),"glass proxy/mesh correspondence");
            string[] expectedPrint={"SAUL_ENTRY_LEAF","SAUL_R02_LOW","SAUL_R03_LOW","SAUL_R04_LOW","SAUL_R05_LOW"};
            Require(markings.Count==expectedPrint.Length && expectedPrint.All(id=>markings.ContainsKey(id) && panes.ContainsKey(id)),
                "window lettering does not map to the five authored individual panes");
            foreach(var pair in panes)
            {
                string id=pair.Key;
                var view=pair.Value;var physical=physicalPanes[id];var query=queryPanes[id];
                Require(view.transform.IsChildOf(doorRoot.transform)==physical.transform.IsChildOf(doorRoot.transform),
                    "window collider and artwork not on same type of moving/static assembly "+id);
                Require(!view.transform.IsChildOf(doorRoot.transform) || view.transform.parent==physical.transform.parent,
                    "moving pane and collider different hinges "+id);
                var labels=markings.TryGetValue(id,out var prints)?prints.ToArray():Array.Empty<MeshRenderer>();
                Require(id!="SAUL_ENTRY_LEAF" || labels.Length==1 && labels[0].transform.parent==view.transform.parent,
                    "entrance glass lettering must move on the same hinge");
                query.gameObject.AddComponent<ABQ.SaulOfficePane>().Configure(query,view,physical,labels);
            }
            var lods=new Dictionary<string,List<Renderer>>();
            foreach(var pair in batches.OrderBy(p=>p.Key.layer).ThenBy(p=>p.Key.key).ThenBy(p=>p.Key.mat))
            {
                var (layer,key,mat)=pair.Key;var geo=pair.Value;if(geo.tris.Count==0)continue;
                string group=layer+(key.StartsWith("Trim")?"_Detail":"");
                var parent=dst.transform.Find(group);if(!parent){parent=new GameObject(group).transform;parent.SetParent(dst.transform,false);}
                var name=layer+"_"+key+"_"+mat;
                var part=new GameObject(name);part.transform.SetParent(parent,false);
                var mesh=geo.Save(name);part.AddComponent<MeshFilter>().sharedMesh=mesh;
                var rr=part.AddComponent<MeshRenderer>();rr.sharedMaterial=mats[mat];triCount+=geo.tris.Count/3;
                rr.shadowCastingMode=mats[mat].GetFloat("_SurfaceType")>.5f?ShadowCastingMode.Off:ShadowCastingMode.On;
                rr.lightProbeUsage=LightProbeUsage.Off;
                if(!lods.TryGetValue(group,out var rs)){rs=new List<Renderer>();lods[group]=rs;}rs.Add(rr);
            }
            // Relative screen-height cutoffs: signs/silhouette survive at driving range, rooms/fasteners need not.
            foreach(var pair in lods)
            {
                var go=dst.transform.Find(pair.Key).gameObject;var lod=go.AddComponent<LODGroup>();
                float threshold=pair.Key.EndsWith("_Detail")?.06f:pair.Key=="Interior"?.07f:.008f;
                lod.SetLODs(new[]{new LOD(threshold,pair.Value.ToArray())});lod.RecalculateBounds();
            }
            // Shadowless local fixture pools, with short ranges. No sky,
            // camera exposure, FSR/DLSS, or quality settings are touched.
            int receptionLamp=0;
            foreach(var station in new[]{new Vector3(-2.70f,3.35f,-2.14f),new Vector3(2.10f,3.35f,-2.14f),new Vector3(-2.65f,3.35f,.72f)})
                Practical(dst,"Reception practical "+(++receptionLamp),station,new Color(1f,.93f,.83f),4.6f,118f);
            foreach(float x in new[]{-2.25f,0f,2.25f})
                Spot(dst,"Private office track "+x,new Vector3(x,3.18f,4.95f),(Vector3.down+Vector3.forward*.28f).normalized,
                    new Color(1f,.89f,.76f),165f,5.3f,108f);
            Practical(dst,"Secretary warm practical",new Vector3(4.76f,3.35f,-1.85f),new Color(1f,.9f,.80f),3.1f,115f);
            var downlights=marker.Where(t=>t.name.StartsWith("LIGHT_SAUL_DOWN_",StringComparison.Ordinal)).OrderBy(t=>t.name).ToArray();
            Require(downlights.Length==4,"expected four actual canopy fixtures");
            foreach(var mark in downlights)
                Spot(dst,mark.name,correct.MultiplyPoint3x4(mark.position),Vector3.down,new Color(1f,.91f,.80f),145f,5.1f,108f);
            // Four housings on the authored signage model; these exact
            // positions were supplied by the signage artist (metres).
            int lamp=0;
            foreach(float x in new[]{-1.6f,-.2f,1.25f,2.7f})
            {
                var station=new Vector3(x,4.18f,-5.85f);
                var target=new Vector3(x,4.62f,-5.67f);
                Spot(dst,"Saul sign spot "+(++lamp),station,(target-station).normalized,new Color(1f,.92f,.82f),22f,1.8f,76f);
            }
            Require(physicalCount>=49,"missing authored collision boxes");
            Require(lods.Count>=4 && triCount>1000,"missing drawing layers");
            var saved=PrefabUtility.SaveAsPrefabAsset(dst,Pre);
            Require(saved,"could not save prefab");AssetDatabase.SaveAssets();
            Debug.Log($"SAUL BAKE OK: {triCount} triangles, {batches.Count} static render batches, {physicalCount} physical boxes, {queryCount} independent shot proxies, {panes.Count} individual panes, {doors.Count} closed doors; basis front {f}, right {r}.");
        }
        finally { Object.DestroyImmediate(dst);Object.DestroyImmediate(src); }
    }
    public static void BuildWindows()
    {
        Bake(); Production.Build();
    }
}
