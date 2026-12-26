using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

// A1A-only editor bake: local authored FBX packets become a single Resources prefab.
public static class A1ACarWashBake
{
    const string Src = "Assets/Art/A1ACarWash/";
    const string Gen = Src + "Baked/";
    const string Pre = "Assets/Resources/Landmarks/A1ACarWash.prefab";
    static readonly string[] Names = { "Architecture", "A1ABranding", "Environment", "Interior" };
    [Serializable] sealed class Catalog { public int version; public Entry[] materials; }
    [Serializable] sealed class Entry
    {
        public string name, baseColor, baseMap, normalMap, maskMap, surface, emissionColor;
        public float metallic, smoothness, normalScale, tileX, tileY, alpha, alphaCutoff, emissionIntensity;
    }
    static void Require(bool ok, string error) { if (!ok) throw new InvalidDataException("A1A car wash: " + error); }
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
        var data = JsonUtility.FromJson<Catalog>(File.ReadAllText(Src+"A1AMaterialCatalog.json"));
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
            // If a printed luminous sign has a coloured texture, preserve
            // that colour rather than giving the entire decal white emission.
            if(e.emissionIntensity>0 && !string.IsNullOrEmpty(e.baseMap) && mat.HasProperty("_EmissiveColorMap"))
                mat.SetTexture("_EmissiveColorMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Src+e.baseMap));
            HDMaterial.ValidateMaterial(mat);
            if(fresh) AssetDatabase.CreateAsset(mat,file); else EditorUtility.SetDirty(mat);
            lib.Add(e.name,mat);
        }
        // The modeled tunnel batten housings share enamel with the walls.
        // Make an emissive derivative ONLY for their actual bottom lens faces,
        // never the wall material. Visibility follows the local fixture lights.
        Require(lib.ContainsKey("CW_WhiteEnamel"),"missing tunnel lens enamel");
        const string lensName="CW_TunnelLens";
        string lensFile=Gen+"Materials/"+lensName+".mat";
        var lens=AssetDatabase.LoadAssetAtPath<Material>(lensFile);
        bool newLens=!lens;
        if(newLens)lens=new Material(lib["CW_WhiteEnamel"]);else lens.CopyPropertiesFromMaterial(lib["CW_WhiteEnamel"]);
        lens.name=lensName;
        lens.SetColor("_EmissiveColor",new Color(.86f,.93f,1f)*35f);
        lens.SetFloat("_UseEmissiveIntensity",0);
        HDMaterial.ValidateMaterial(lens);
        if(newLens)AssetDatabase.CreateAsset(lens,lensFile);else EditorUtility.SetDirty(lens);
        lib.Add(lensName,lens);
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

    static Vector3 Horizontal(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
    static MeshRenderer RenderPacket(Geometry geo,string name,Transform parent,Material mat,ref int tris)
    {
        var part=new GameObject(name);part.transform.SetParent(parent,false);
        var mesh=geo.Save(name);part.AddComponent<MeshFilter>().sharedMesh=mesh;
        var rr=part.AddComponent<MeshRenderer>();rr.sharedMaterial=mat;tris+=geo.tris.Count/3;
        rr.shadowCastingMode=mat.GetFloat("_SurfaceType")>.5f?ShadowCastingMode.Off:ShadowCastingMode.On;
        rr.lightProbeUsage=LightProbeUsage.Off;
        return rr;
    }
    static void AddFixture(GameObject parent,string name,Vector3 p)
    {
        var go=new GameObject(name);go.transform.SetParent(parent.transform,false);go.transform.localPosition=p;
        bool canopy=name.Contains("CANOPY"), wash=name.Contains("WASH")||name.Contains("TUNNEL"),
            sign=name.Contains("SIGN"), lobby=name.Contains("LOBBY")||name.Contains("OFFICE");
        var light=go.AddComponent<Light>();
        // Named lights are anchored to the actual fixture meshes. Only local
        // small-range lights; no changes to world day/night, camera or quality.
        light.type=canopy||wash||sign?LightType.Spot:LightType.Point;
        light.color=wash?new Color(.86f,.93f,1f):new Color(1f,.92f,.82f);
        light.lightUnit=LightUnit.Candela;light.intensity=sign?35f:wash?650f:canopy?115f:155f;
        light.range=sign?2.8f:lobby?5.8f:wash?6.6f:5.0f;light.shadows=LightShadows.None;
        if(light.type==LightType.Spot)
        {
            go.transform.localRotation=Quaternion.LookRotation(Vector3.down,Vector3.forward);
            light.spotAngle=wash?112f:108f;light.innerSpotAngle=wash?72f:68f;
        }
        if(!go.TryGetComponent<HDAdditionalLightData>(out _))go.AddComponent<HDAdditionalLightData>();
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
        foreach(string id in new[]{"A1A_PUBLIC_ENTRY","A1A_STAFF"})
            Require(result.Values.Count(r=>r.id==id)==1,"missing required movable door "+id);
        return result;
    }
    static DoorRig InDoor(Transform node,Dictionary<Transform,DoorRig> doors)
    {
        for(var p=node;p;p=p.parent)if(doors.TryGetValue(p,out var rig))return rig;
        return null;
    }
    static void CompleteDoor(DoorRig rig)
    {
        Require(rig.corners.Count>=8,"missing moving physical leaf "+rig.id);
        Bounds envelope=new Bounds(rig.corners[0],Vector3.zero);
        foreach(var point in rig.corners)envelope.Encapsulate(point);
        // Both door leaves are authored parallel to the car wash's local axes.
        // Derive the actual closed segment from the leaf's collision, rather
        // than assume a global left/right hinge or use a renderer bounding box.
        bool x=envelope.size.x>envelope.size.z;
        var along=x?Vector3.right*Mathf.Sign(envelope.center.x):Vector3.forward*Mathf.Sign(envelope.center.z);
        var normal=Vector3.Cross(Vector3.up,along);
        float width=rig.corners.Max(p=>Vector3.Dot(p,along));
        float thickness=rig.corners.Max(p=>Mathf.Abs(Vector3.Dot(p,normal)));
        Require(width>.85f && width<1.6f && thickness<.18f,"invalid closed leaf dimensions "+rig.id+": "+width+", "+thickness);
        rig.root.AddComponent<ABQ.SaulOfficeDoor>().Configure(rig.id,along,width,Mathf.Max(.015f,thickness),rig.swing);
        Debug.Log($"A1A DOOR {rig.id}: hinge {rig.pivot}, width {width:F3}, open yaw {rig.swing:F1}, closed initially");
    }
    sealed class PanePacket
    {
        internal readonly Geometry geo=new();
        internal string layer,material;
        internal DoorRig door;
    }
    sealed class LodPackets
    {
        internal readonly List<Renderer> core=new(), detail=new();
    }
    [MenuItem("ABQ/Landmarks/Bake A1A car wash")]
    public static void Bake()
    {
        Folder(Gen+"Meshes"); Folder(Gen+"Materials"); Folder("Assets/Resources/Landmarks");
        var mats=Materials();
        var src=new GameObject("A1A baking inputs");var dst=new GameObject("A1ACarWash");
        try
        {
            var sourceNodes=new List<GameObject>();
            foreach(var name in Names)
            {
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Src+name+".fbx");
                Require(asset, "Missing Blender export: "+name+".fbx");
                var instance=Object.Instantiate(asset,src.transform,false);instance.name=name;sourceNodes.Add(instance);
            }
            var marker=sourceNodes[0].GetComponentsInChildren<Transform>(true);
            Vector3 Loc(string name)
            {
                var t=marker.SingleOrDefault(a=>a.name==name);Require(t,"Missing "+name);return t.position;
            }
            var front=Loc("A1A_FrontMarker");var right=Loc("A1A_RightMarker");
            var depth=Loc("A1A_DepthMarker");var up=Loc("A1A_UpMarker");
            var yaw=Quaternion.Euler(0,Vector3.SignedAngle(Horizontal(right),Vector3.right,Vector3.up),0);
            var correct=Matrix4x4.Scale(new Vector3(1,1,(yaw*depth).z<0?-1:1))*Matrix4x4.Rotate(yaw);
            var f=correct.MultiplyPoint3x4(front);var r=correct.MultiplyPoint3x4(right);
            var d=correct.MultiplyPoint3x4(depth);var u=correct.MultiplyPoint3x4(up);
            Require(Vector3.Distance(r,new Vector3(4,.1f,0))<.08f && Vector3.Distance(d,new Vector3(0,.1f,4))<.08f &&
                Vector3.Distance(u,Vector3.up*3)<.03f && Mathf.Abs(f.x+24.5f)<.08f && Mathf.Abs(f.z)<.06f,
                $"FBX basis/metres wrong: corrected facade={f} right={r} depth={d} up={u}");
            var coll=new GameObject("Collision");coll.transform.SetParent(dst.transform,false);
            var moving=new GameObject("Doors");moving.transform.SetParent(dst.transform,false);
            var doors=Doors(sourceNodes,moving,correct);
            var batches=new Dictionary<(string layer,string key,string mat),Geometry>();
            var panes=new Dictionary<string,PanePacket>(StringComparer.Ordinal);
            var physicalPanes=new Dictionary<string,BoxCollider>(StringComparer.Ordinal);
            var shotPanes=new Dictionary<string,BoxCollider>(StringComparer.Ordinal);
            int physicalCount=0, queryCount=0;
            foreach(var layer in sourceNodes)
            {
                foreach(var mf in layer.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(!mf.sharedMesh)continue;
                    var mesh=mf.sharedMesh;var to=correct*mf.transform.localToWorldMatrix;string obj=mf.name;
                    var door=InDoor(mf.transform,doors);
                    if(door!=null)to=Matrix4x4.Translate(-door.pivot)*to;
                    if(obj.StartsWith("COL_",StringComparison.OrdinalIgnoreCase))
                    {
                        var corners=mesh.vertices.Select(v=>to.MultiplyPoint3x4(v)).ToArray();
                        var physical=Box(door!=null?door.root:coll,obj,corners);physicalCount++;if(door!=null)door.corners.AddRange(corners);
                        var query=ShotBox(physical,"SHOT_"+obj.Substring(4));queryCount++;
                        if(obj.StartsWith("COL_PANE_A1A_",StringComparison.Ordinal))
                        {
                            string paneId=obj.Substring(9);
                            physicalPanes.Add(paneId,physical);
                            shotPanes.Add(paneId,query);
                        }
                        continue;
                    }
                    var renderer=mf.GetComponent<MeshRenderer>();if(!renderer)continue;
                    var slots=renderer.sharedMaterials;
                    Require(slots.Length==mesh.subMeshCount,$"{obj} has mismatched material slots.");
                    bool isPane=obj.StartsWith("PANE_A1A_",StringComparison.Ordinal);
                    if(isPane)Require(slots.Length==1,"one independent pane must have one glass renderer: "+obj);
                    for(int i=0;i<slots.Length;i++)
                    {
                        var mat=slots[i];Require(mat,$"{obj}: missing source material in slot {i}");
                        string id=mat.name;Require(mats.ContainsKey(id),$"{layer.name}/{obj}: unmapped Blender slot '{id}'");
                        if(layer.name=="Architecture" && obj.StartsWith("A58_Tunnel_Light_Housings",StringComparison.Ordinal) && id=="CW_WhiteEnamel")id="CW_TunnelLens";
                        if(isPane)
                        {
                            Require(mats[id].GetFloat("_SurfaceType")>.5f,"nontransparent pane "+obj);
                            var packet=new PanePacket{layer=layer.name,material=id,door=door};
                            packet.geo.Add(mesh,i,to);
                            Require(packet.geo.tris.Count>0,"empty pane "+obj);
                            panes.Add(obj.Substring(5),packet);
                            continue;
                        }
                        if(door!=null)
                        {
                            Require(mats[id].GetFloat("_SurfaceType")<.5f,"unowned transparent door section "+obj);
                            if(!door.frame.TryGetValue(id,out var packet)){packet=new();door.frame.Add(id,packet);}
                            packet.Add(mesh,i,to);continue;
                        }
                        // Every actual architectural glass aperture must be
                        // deliberately authored/independent. Interior bottles and
                        // small decorative transparent props are not apertures.
                        Require(layer.name!="Architecture" || mats[id].GetFloat("_SurfaceType")<.5f,
                            "unowned architectural glazing "+obj+" (split and name as PANE_A1A_...)");
                        bool close=obj.StartsWith("Detail_",StringComparison.OrdinalIgnoreCase);
                        string key=close?"Trim":"Core";
                        // Glass receives smaller spatial packets: tall west
                        // end windows, lobby sides and equipment transparency
                        // can sort correctly against interior surfaces.
                        if(mats[id].GetFloat("_SurfaceType")>.5f)
                        {
                            var at=to.MultiplyPoint3x4(mesh.bounds.center);
                            key+="_Glass_"+Mathf.RoundToInt(at.x/5)+"_"+Mathf.RoundToInt(at.z/5);
                        }
                        var token=(layer.name,key,id);
                        if(!batches.TryGetValue(token,out var geo)){geo=new Geometry();batches.Add(token,geo);}
                        geo.Add(mesh,i,to);
                    }
                }
            }
            var lods=new Dictionary<string,LodPackets>();
            int triCount=0;Bounds total=new Bounds();bool first=true;
            foreach(var pair in batches.OrderBy(p=>p.Key.layer).ThenBy(p=>p.Key.key).ThenBy(p=>p.Key.mat))
            {
                var (layer,key,mat)=pair.Key;var geo=pair.Value;if(geo.tris.Count==0)continue;
                var parent=dst.transform.Find(layer);if(!parent){parent=new GameObject(layer).transform;parent.SetParent(dst.transform,false);}
                var name=layer+"_"+key+"_"+mat;
                var view=RenderPacket(geo,name,parent,mats[mat],ref triCount);
                if(first){first=false;total=geo.bounds;}else total.Encapsulate(geo.bounds);
                if(!lods.TryGetValue(layer,out var rs)){rs=new LodPackets();lods[layer]=rs;}
                (key.StartsWith("Trim")?rs.detail:rs.core).Add(view);
            }
            Require(doors.Count==2,"expected the public entry and staff hinged doors");
            foreach(var door in doors.Values)
            {
                Require(door.frame.Count>0,"missing independent visual leaf "+door.id);
                foreach(var pair in door.frame)
                {
                    RenderPacket(pair.Value,"DOOR_"+door.id+"_"+pair.Key,door.root.transform,mats[pair.Key],ref triCount);
                    var bound=pair.Value.bounds;bound.center+=door.pivot;total.Encapsulate(bound);
                }
                CompleteDoor(door);
            }
            Require(panes.Count==160 && panes.Count==physicalPanes.Count && panes.Keys.All(physicalPanes.ContainsKey),
                "A1A independent mesh/physical/shot pane correspondence");
            Physics.SyncTransforms();
            foreach(var pair in panes.OrderBy(p=>p.Key))
            {
                string id=pair.Key;var packet=pair.Value;var geo=packet.geo;
                var parent=packet.door!=null?packet.door.root.transform:dst.transform.Find(packet.layer);
                Require(parent,"missing pane assembly "+packet.layer);
                var physical=physicalPanes[id];var query=shotPanes[id];
                bool entryLeaf=id=="A1A_PUBLIC_ENTRY_LEAF";
                Require(entryLeaf==(packet.door!=null),"unexpected dynamic/static pane ownership "+id);
                Require(physical.transform.parent==(packet.door!=null?packet.door.root.transform:coll.transform)
                    && query.transform.parent==physical.transform,"pane physical/shot proxy must share its visual hinge "+id);
                if(entryLeaf)Require(packet.door.id=="A1A_PUBLIC_ENTRY","the public glass must follow the entry leaf");
                var view=RenderPacket(geo,"PANE_"+id,parent,mats[packet.material],ref triCount);
                float thin=Mathf.Min(physical.size.x,Mathf.Min(physical.size.y,physical.size.z));
                Require(thin<=.10f,"non-pane-sized physical proxy "+id);
                // Face and movement proxy occupy the same authored opening,
                // not an unrelated or shared bounding slab.
                var visual=geo.bounds;visual.Expand(.03f);
                Require(visual.Contains(physical.transform.localPosition),"pane proxy not centred on its own glass "+id);
                query.gameObject.AddComponent<ABQ.SaulOfficePane>()
                    .Configure(query,view,physical,Array.Empty<MeshRenderer>());
                // Keep a moving leaf out of the static Architecture LOD group:
                // the pane, opaque frame and both proxies share its actual hinge.
                // Broken glass remains disabled through every later swing.
                var bound=geo.bounds;
                if(packet.door!=null)bound.center+=packet.door.pivot;
                else lods[packet.layer].core.Add(view);
                if(first){first=false;total=bound;}else total.Encapsulate(bound);
            }
            // Real near/far LOD selection with shared core packets rather
            // than duplicated full meshes. The large roof, glass-end outline,
            // portals, canopy silhouette and signs remain in the far level.
            foreach(var pair in lods)
            {
                var go=dst.transform.Find(pair.Key).gameObject;var lod=go.AddComponent<LODGroup>();
                var core=pair.Value.core.ToArray();var detail=pair.Value.detail.ToArray();
                float far=pair.Key=="Interior"?.045f:.007f;
                Require(core.Length>0,"empty core assembly "+pair.Key);
                if(detail.Length==0)lod.SetLODs(new[]{new LOD(far,core)});
                else lod.SetLODs(new[]{new LOD(pair.Key=="Interior"?.12f:.065f,core.Concat(detail).ToArray()),new LOD(far,core)});
                lod.RecalculateBounds();
            }
            int fixtures=0,archLobby=0,archTunnel=0,actualLobby=0;
            foreach(var layer in sourceNodes)
                foreach(var t in layer.GetComponentsInChildren<Transform>(true))
                {
                    if(!t.name.StartsWith("LIGHT_A1A_",StringComparison.Ordinal))continue;
                    bool lobby=t.name.StartsWith("LIGHT_A1A_LOBBY_",StringComparison.Ordinal);
                    bool service=t.name.StartsWith("LIGHT_A1A_LOBBY_SERVICE_",StringComparison.Ordinal);
                    bool tunnel=t.name.StartsWith("LIGHT_A1A_TUNNEL_",StringComparison.Ordinal);
                    if(layer.name=="Architecture")
                    {
                        if(lobby){archLobby++;continue;} // below-ceiling props own lobby light pools
                        if(tunnel)archTunnel++;
                    }
                    else if(t.name.StartsWith("LIGHT_A1A_WASH_",StringComparison.Ordinal))continue; // duplicate truss fixtures
                    else if(lobby && !service)actualLobby++;
                    // Spread the canopy light pools and lobby service fill
                    // across the actual fixtures, without one real Light per
                    // small housing. This keeps local overlap low on RX580.
                    string suffix=t.name.Substring(t.name.LastIndexOf('_')+1);
                    bool indexed=int.TryParse(suffix,out int ix);
                    if(indexed && (service||t.name.StartsWith("LIGHT_A1A_CANOPY_HIP_",StringComparison.Ordinal)
                            ||t.name.StartsWith("LIGHT_A1A_CANOPY_NorthService_",StringComparison.Ordinal)) && ix%2!=0)continue;
                    AddFixture(dst,t.name,correct.MultiplyPoint3x4(t.position));fixtures++;
                }
            Require(archLobby==3 && archTunnel==8 && actualLobby==4,"missing exact authored lobby/tunnel fixture markers");
            Require(!first && total.size.x>49 && total.size.z>15 && total.max.y>7 && total.max.y<20 &&
                total.min.x>=-38.10f && total.max.x<=38.10f && total.min.z>=-19.10f && total.max.z<=21.10f,
                "unexpected landmark bounds "+total);
            // The documented S4 dry verge is visual-only just beyond the north
            // curb. All vehicle/visitor collision remains strictly inside the
            // previous parcel envelope; other visual bounds are unchanged.
            Physics.SyncTransforms();
            var outsideLot=dst.GetComponentsInChildren<Collider>().Where(c=>c.gameObject.layer==0&&
                (c.bounds.min.x< -38.10f||c.bounds.max.x>38.10f||c.bounds.min.z< -19.10f||c.bounds.max.z>19.10f)).ToArray();
            Require(outsideLot.Length==0,"physical proxy extends beyond the original lot: "+string.Join(", ",outsideLot.Select(c=>c.name)));
            Require(physicalCount>=12 && lods.Count==Names.Length && triCount>5000,
                "missing authored drawing or physical layers");
            var saved=PrefabUtility.SaveAsPrefabAsset(dst,Pre);
            Require(saved,"could not save A1A prefab");AssetDatabase.SaveAssets();
            Debug.Log($"A1A BAKE OK: {triCount} triangles, {batches.Count} static render batches, {panes.Count} individual breakable panes, {doors.Count} initially closed hinged doors, {physicalCount} physical boxes, {queryCount} independent shot proxies, {lods.Count} LOD groups, {fixtures} local fixtures; west facade {f}, bounds {total}.");
        }
        finally { Object.DestroyImmediate(dst);Object.DestroyImmediate(src); }
    }
    public static void BuildWindows()
    {
        Bake(); Production.Build();
    }
}
