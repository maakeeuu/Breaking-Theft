using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

public static class ElCaminoBake
{
    const string Src="Assets/Art/JesseElCamino/";
    const string Materials=Src+"Baked/Materials/";
    const string Prefab="Assets/Resources/NM/ElCamino.prefab";
    static readonly string[] WheelNames={"JEC_Wheel_FL","JEC_Wheel_FR","JEC_Wheel_RL","JEC_Wheel_RR"};
    static readonly string[] GlassNames={"JEC_Glass_Windshield","JEC_Glass_Passenger","JEC_Glass_Driver","JEC_Glass_Rear","JEC_Glass_Quarter_L","JEC_Glass_Quarter_R"};
    static readonly string[] MovingParts={"JEC_DriverDoor","JEC_PassengerDoor","SM_EC_Hood","SM_EC_Bumper_Front","SM_EC_Bumper_Rear","SM_EC_Mirror_L","SM_EC_Mirror_R"};
    static readonly string[] Anchors={"JEC_SteeringWheel","JEC_DriverSeat","JEC_DriverEye","JEC_SteeringGrip_L","JEC_SteeringGrip_R","JEC_PedalGas","JEC_PedalBrake","JEC_FootRest","JEC_Ignition","JEC_IgnitionKey","JEC_DoorPull","JEC_SpeedNeedle","JEC_TachNeedle","JEC_DriverThreshold","JEC_HoodSteam_L","JEC_HoodSteam_R"};
    static readonly string[] LampNames={"JEC_Light_Head_L","JEC_Light_Head_R","JEC_Light_Amber_Front_L","JEC_Light_Amber_Front_R","JEC_Light_Amber_Marker_L","JEC_Light_Amber_Marker_R","JEC_Light_Brake_L","JEC_Light_Brake_R","JEC_Light_Reverse_L","JEC_Light_Reverse_R","JEC_Light_RearMarker_L","JEC_Light_RearMarker_R"};

    [Serializable] sealed class Catalog{public int version;public Entry[] materials;public GeometryContract geometry;}
    [Serializable] sealed class GeometryContract{public PacketCounts Body,Details;}
    [Serializable] sealed class PacketCounts{public int meshCount,triangleCount;public string modelSha256,sourceReport;}
    [Serializable] sealed class Entry
    {
        public string name,baseColor,surface,baseMap,normalMap,maskMap,emissionColor;
        public float metallic,smoothness,alpha,normalScale,alphaCutoff,tileX,tileY,emissionIntensity,coatWeight;
    }

    static void Require(bool ok,string error)
    {
        if(!ok)throw new InvalidDataException("Jesse El Camino: "+error);
    }

    static void Folder(string path)
    {
        path=path.TrimEnd('/');
        if(AssetDatabase.IsValidFolder(path))return;
        string parent=path.Substring(0,path.LastIndexOf('/'));
        Folder(parent);
        AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
    }

    static Color ColorOf(string hex)
    {
        Require(ColorUtility.TryParseHtmlString(hex,out var color),"invalid sRGB material color "+hex);
        return color;
    }

    static Catalog ReadCatalog()
    {
        var catalog=JsonUtility.FromJson<Catalog>(File.ReadAllText(Src+"ElCaminoMaterialCatalog.json"));
        Require(catalog!=null && catalog.version==1 && catalog.materials!=null && catalog.materials.Length>0,"missing authored material catalog");
        Require(catalog.geometry!=null&&catalog.geometry.Body!=null&&catalog.geometry.Details!=null,"missing independent authored geometry counts");
        return catalog;
    }

    static Dictionary<string,Material> BuildMaterials(Catalog catalog)
    {
        var shader=Shader.Find("HDRP/Lit");Require(shader,"HDRP/Lit unavailable");
        Folder(Materials);
        var lib=new Dictionary<string,Material>(StringComparer.Ordinal);
        foreach(var entry in catalog.materials)
        {
            Require(!string.IsNullOrEmpty(entry.name)&&entry.name.All(c=>char.IsLetterOrDigit(c)||c=='_')&&!lib.ContainsKey(entry.name),"duplicate or invalid material name: "+entry.name);
            string path=Materials+entry.name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            bool fresh=!mat;
            if(fresh)mat=new Material(shader);
            mat.shader=shader;mat.name=entry.name;mat.enableInstancing=true;
            bool glass=entry.surface=="glass", cutout=entry.surface=="cutout";
            Require(glass||cutout||entry.surface=="opaque","invalid surface "+entry.name);
            var tint=ColorOf(entry.baseColor);tint.a=entry.alpha;
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Metallic",entry.metallic);mat.SetFloat("_Smoothness",entry.smoothness);
            Require(mat.HasProperty("_CoatMask")||entry.coatWeight==0,"HDRP clear coat unavailable for "+entry.name);
            if(mat.HasProperty("_CoatMask"))mat.SetFloat("_CoatMask",entry.coatWeight);
            mat.SetFloat("_NormalScale",entry.normalScale);
            mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
            mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",1);
            mat.SetFloat("_AORemapMin",0);mat.SetFloat("_AORemapMax",1);
            mat.SetFloat("_SurfaceType",glass?1:0);mat.SetFloat("_BlendMode",0);
            mat.SetFloat("_DoubleSidedEnable",glass||cutout?1:0);
            mat.SetFloat("_AlphaCutoffEnable",cutout?1:0);mat.SetFloat("_AlphaCutoff",entry.alphaCutoff);
            mat.SetFloat("_TransparentFogEnable",1);mat.SetFloat("_RefractionModel",0);
            mat.SetFloat("_ZWrite",glass?0:1);mat.SetFloat("_TransparentZWrite",0);
            mat.renderQueue=glass?(int)RenderQueue.Transparent:cutout?(int)RenderQueue.AlphaTest:(int)RenderQueue.Geometry;
            foreach(var pair in new[]{("_BaseColorMap",entry.baseMap),("_NormalMap",entry.normalMap),("_MaskMap",entry.maskMap)})
            {
                var tex=string.IsNullOrEmpty(pair.Item2)?null:AssetDatabase.LoadAssetAtPath<Texture2D>(Src+pair.Item2);
                Require(string.IsNullOrEmpty(pair.Item2)||tex,$"missing {entry.name} texture {pair.Item2}");
                mat.SetTexture(pair.Item1,tex);
            }
            mat.SetTextureScale("_BaseColorMap",new Vector2(entry.tileX,entry.tileY));
            mat.SetColor("_EmissiveColor",ColorOf(entry.emissionColor)*entry.emissionIntensity);
            mat.SetColor("_EmissiveColorLDR",ColorOf(entry.emissionColor));
            mat.SetFloat("_EmissiveIntensity",entry.emissionIntensity);mat.SetFloat("_UseEmissiveIntensity",0);
            HDMaterial.ValidateMaterial(mat);
            if(ABQ.ElCaminoFinish.IsTarget(mat.name))
            {
                ABQ.ElCaminoFinish.Apply(mat,ABQ.ElCaminoFinish.ProductionProfile);
                Debug.Log($"ABQ ELCAMINO BAKED FINISH {ABQ.ElCaminoFinish.ProductionProfile} {mat.name} color={mat.GetColor("_BaseColor")} smoothness={mat.GetFloat("_Smoothness")} coat={mat.GetFloat("_CoatMask")} SSR={mat.GetFloat("_ReceivesSSR")} preserveSpecular={mat.GetFloat("_EnableBlendModePreserveSpecularLighting")}");
            }
            if(fresh)AssetDatabase.CreateAsset(mat,path);else EditorUtility.SetDirty(mat);
            lib.Add(entry.name,mat);
        }
        return lib;
    }

    static Transform Exact(Transform root,string name)
    {
        var found=root.GetComponentsInChildren<Transform>(true).Where(t=>t.name==name).ToArray();
        Require(found.Length==1,$"expected one '{name}', found {found.Length}");
        return found[0];
    }

    static void RequireRendered(Transform root,string name)
    {
        Require(Exact(root,name).GetComponentsInChildren<MeshRenderer>(true).Any(r=>r.enabled),"missing visible geometry in "+name);
    }

    static void AddPacket(Transform root,string filename,string packetName)
    {
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(Src+filename);
        Require(asset,"authored model missing: "+filename);
        var instance=(GameObject)PrefabUtility.InstantiatePrefab(asset);
        Require(instance,"cannot instantiate imported model "+filename);
        instance.transform.SetParent(root,false);
        if(PrefabUtility.IsPartOfPrefabInstance(instance))PrefabUtility.UnpackPrefabInstance(instance,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        instance.name=packetName;
        Debug.Log($"ABQ ELCAMINO PACKET {packetName}: position={instance.transform.localPosition:F3} rotation={instance.transform.localEulerAngles:F3} scale={instance.transform.lossyScale:F4}");
    }

    static void ValidatePacketGeometry(Transform root,string packetName,string filename,PacketCounts expected)
    {
        using var sha=SHA256.Create();
        using var file=File.OpenRead(Src+filename);
        string actualHash=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").ToLowerInvariant();
        Require(string.Equals(actualHash,expected.modelSha256,StringComparison.OrdinalIgnoreCase),"staged FBX hash differs from validated report: "+filename);
        var packet=Exact(root,packetName);
        var renderers=packet.GetComponentsInChildren<MeshRenderer>(true);
        long triangles=0;
        foreach(var renderer in renderers)
        {
            var filter=renderer.GetComponent<MeshFilter>();
            var mesh=filter?filter.sharedMesh:null;
            Require(mesh&&mesh.isReadable&&mesh.subMeshCount==1&&mesh.GetTopology(0)==MeshTopology.Triangles,
                "authored packet contains invalid mesh "+renderer.name);
            uint indices=mesh.GetIndexCount(0);
            Require(indices%3==0,"incomplete imported triangle in "+renderer.name);
            triangles+=indices/3;
        }
        Require(expected.meshCount>0&&expected.triangleCount>0&&renderers.Length==expected.meshCount&&triangles==expected.triangleCount,
            $"{packetName} import lost/altered authored geometry: actual {renderers.Length}/{triangles}, expected {expected.meshCount}/{expected.triangleCount}");
        Debug.Log($"ABQ ELCAMINO PACKET GEOMETRY {packetName}: {renderers.Length} meshes, {triangles} triangles match export report {expected.sourceReport} SHA256={expected.modelSha256}");
    }

    static bool UnitScale(Transform t)
    {
        var s=t.lossyScale;
        return Mathf.Abs(s.x-1)<.001f&&Mathf.Abs(s.y-1)<.001f&&Mathf.Abs(s.z-1)<.001f;
    }

    // FBX may preserve Blender's bone/object basis while converting the world
    // geometry. Establish the documented Unity animation axes on empty pivots
    // without changing a single authored child mesh's world transform.
    static void OrientPivot(Transform root,string name,Quaternion localBasis)
    {
        var pivot=Exact(root,name);
        Require(!pivot.GetComponent<MeshFilter>()&&!pivot.GetComponent<Renderer>(),name+" pivot must be an empty transform");
        Require(UnitScale(pivot),"cannot orient non-unit imported pivot "+name);
        var child=pivot.Cast<Transform>().ToArray();
        var savedWorldPose=child.Select(t=>new Pose(t.position,t.rotation)).ToArray();
        var savedWorldMatrix=child.Select(t=>t.localToWorldMatrix).ToArray();
        var before=pivot.rotation;
        pivot.rotation=root.rotation*localBasis;
        for(int i=0;i<child.Length;i++)
        {
            child[i].SetPositionAndRotation(savedWorldPose[i].position,savedWorldPose[i].rotation);
            var after=child[i].localToWorldMatrix;
            for(int j=0;j<16;j++)Require(Mathf.Abs(savedWorldMatrix[i][j]-after[j])<.0005f,
                "pivot adjustment moved authored child "+child[i].name);
        }
        Debug.Log($"ABQ ELCAMINO PIVOT {name} authored={before.eulerAngles:F3} Unity={pivot.rotation.eulerAngles:F3} preservedChildren={child.Length}");
    }
    static void AttachInteriorTrim(Transform root,string trim,string door)
    {
        var panel=Exact(root,trim);var hinge=Exact(root,door);
        if(!panel.IsChildOf(hinge))panel.SetParent(hinge,true);
        Require(panel.IsChildOf(hinge),"door trim did not attach to "+door);
    }

    static bool IsMirrorGeometry(Transform t)
    {
        for(;t;t=t.parent)if(t.name=="SM_EC_Mirror_L"||t.name=="SM_EC_Mirror_R")return true;
        return false;
    }

    static void ValidateRig(Transform root,Bounds bounds,Bounds coreBounds)
    {
        foreach(string name in MovingParts)RequireRendered(root,name);
        foreach(string name in Anchors)Require(UnitScale(Exact(root,name)),"non-unit anchor scale: "+name);
        foreach(string name in LampNames)
                Require(Exact(root,name).GetComponentsInChildren<MeshRenderer>(true).Count(r=>r.enabled)==1,"expected one authored lamp lens renderer: "+name);
            Require(root.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="JEC_Exhaust_L"||t.name=="JEC_Exhaust_R"),"no authored exhaust outlet anchor");
        foreach(string name in GlassNames)
        {
            var t=Exact(root,name); var r=t.GetComponent<MeshRenderer>();
            Require(r&&r.enabled&&r.sharedMaterial.GetFloat("_SurfaceType")>.5f,"expected transparent readable pane "+name);
            r.shadowCastingMode=ShadowCastingMode.Off;
        }
        Require(Exact(root,"JEC_Glass_Driver").IsChildOf(Exact(root,"JEC_DriverDoor")),"driver glass must move with hinged door");
        Require(Exact(root,"JEC_Glass_Passenger").IsChildOf(Exact(root,"JEC_PassengerDoor")),"passenger glass must move with hinged door");
        var hull=Exact(root,"JEC_CrashHoodHull");
        var proxy=hull.GetComponent<MeshFilter>();
        Require(proxy&&proxy.sharedMesh&&proxy.sharedMesh.isReadable,"hood contact proxy has no readable authored mesh");
        Require(!hull.GetComponent<MeshRenderer>()||!hull.GetComponent<MeshRenderer>().enabled,"hood proxy is visible");
        for(int i=0;i<WheelNames.Length;i++)
        {
            var wheel=Exact(root,WheelNames[i]);
            Vector3 p=root.InverseTransformPoint(wheel.position);
            float expectedX=(i%2==0?-1:1)*(i<2?.732f:.735f),expectedZ=i<2?1.487f:-1.487f;
            Require(Mathf.Abs(p.x-expectedX)<.045f&&Mathf.Abs(p.y-.335f)<.035f&&Mathf.Abs(p.z-expectedZ)<.045f,
                $"FBX axle convention mismatch {wheel.name}: {p:F3}, expected ({expectedX},.335,{expectedZ})");
            Require(UnitScale(wheel),"non-unit wheel pivot scale: "+wheel.name);
            Require(Vector3.Dot(root.InverseTransformDirection(wheel.right),Vector3.right)>.995f,"axle local spin axis reversed: "+wheel.name);
            var tyre=wheel.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.enabled&&(r.name.EndsWith("_Tire",StringComparison.Ordinal)||r.name.EndsWith("_Tread",StringComparison.Ordinal))).ToArray();
            Require(tyre.Length>0,"missing authored tyre in "+wheel.name);
            Bounds tyreBounds=tyre[0].bounds;foreach(var r in tyre.Skip(1))tyreBounds.Encapsulate(r.bounds);
            Require(tyreBounds.size.y>=.62f&&tyreBounds.size.y<=.72f&&tyreBounds.size.z>=.62f&&tyreBounds.size.z<=.72f,
                $"tyre envelope mismatch {wheel.name}: {tyreBounds.size:F3}");
            Debug.Log($"ABQ ELCAMINO AXLE {wheel.name} pivot={p:F3} tyre={tyreBounds.size:F3}");
        }
        Vector3 driver=root.InverseTransformPoint(Exact(root,"JEC_DriverSeat").position),threshold=root.InverseTransformPoint(Exact(root,"JEC_DriverThreshold").position);
        Require(driver.x<-.2f&&threshold.x<-.85f,"driver/threshold on wrong side after import");
        foreach(string name in new[]{"JEC_DriverDoor","JEC_PassengerDoor"})
            Require(Vector3.Dot(root.InverseTransformDirection(Exact(root,name).up),Vector3.up)>.995f,"door hinge does not rotate vertically: "+name);
        var steeringAxis=root.InverseTransformDirection(Exact(root,"JEC_SteeringWheel").forward);
        var speedAxis=root.InverseTransformDirection(Exact(root,"JEC_SpeedNeedle").forward);
        var tachAxis=root.InverseTransformDirection(Exact(root,"JEC_TachNeedle").forward);
        Require(Vector3.Dot(steeringAxis,new Vector3(0,-.3338f,.9426f).normalized)>.995f&&
            Vector3.Dot(speedAxis,Vector3.forward)>.995f&&Vector3.Dot(tachAxis,Vector3.forward)>.995f,
            $"imported steering/gauge local axes mismatch: steering={steeringAxis:F3} speed={speedAxis:F3} tach={tachAxis:F3}");
        Debug.Log($"ABQ ELCAMINO CABIN AXES steering={steeringAxis:F3} speed={speedAxis:F3} tach={tachAxis:F3}");
        float front=root.InverseTransformPoint(Exact(root,"JEC_Glass_Windshield").GetComponent<MeshRenderer>().bounds.center).z;
        float rear=root.InverseTransformPoint(Exact(root,"JEC_Glass_Rear").GetComponent<MeshRenderer>().bounds.center).z;
        Require(front>rear,"front and rear glazing reversed");
        // The source factory/canonical envelope excludes side mirrors. The
        // complete model includes their legitimate protruding housings.
        Require(coreBounds.size.z>=4.95f&&coreBounds.size.z<=5.4f&&coreBounds.size.x>=1.75f&&coreBounds.size.x<=1.90f&&coreBounds.size.y>=1.28f&&coreBounds.size.y<=1.65f,
            $"authored core body envelope excluding mirrors in metres: {coreBounds.size:F3}");
        Require(bounds.size.x<=2.25f&&bounds.min.x<coreBounds.min.x-.05f&&bounds.max.x>coreBounds.max.x+.05f,
            $"mirror-inclusive envelope in metres: {bounds.size:F3}, core={coreBounds.size:F3}");
        Debug.Log($"ABQ ELCAMINO ENVELOPE core={coreBounds.size:F3} including mirrors={bounds.size:F3}");
        Require(bounds.min.y>-.08f&&bounds.min.y<.12f,$"ground origin mismatch: {bounds.min.y:F3}");
        Require(root.GetComponentsInChildren<Collider>(true).Length==0,"unexpected FBX collider; runtime owns collision geometry");
    }

    // Read-only import diagnostics: no assets saved, only exact authored model
    // transforms and mesh bounds measured from Unity's imported hierarchy.
    public static void InspectImportedRig()
    {
        var root=new GameObject("ElCamino import diagnostic");
        try
        {
            AddPacket(root.transform,"Body.fbx","JEC_BodySource");
            AddPacket(root.transform,"Details.fbx","JEC_DetailSource");
            var names=WheelNames.Concat(GlassNames).Concat(Anchors).Concat(MovingParts)
                .Concat(new[]{"JEC_CrashHoodHull","JEC_Exhaust_L","JEC_Exhaust_R"});
            foreach(var t in root.GetComponentsInChildren<Transform>(true).Where(t=>names.Contains(t.name)))
            {
                var r=t.GetComponent<MeshRenderer>();
                Debug.Log($"ABQ ELCAMINO DIAG {t.name} p={t.position:F5} right={t.right:F5} up={t.up:F5} fwd={t.forward:F5} localScale={t.localScale:F5} worldScale={t.lossyScale:F5}"+
                    (r?$" boundsCenter={r.bounds.center:F4} boundsSize={r.bounds.size:F4}":""));
            }
            foreach(var t in root.GetComponentsInChildren<Transform>(true).Where(t=>!UnitScale(t)))
                Debug.Log($"ABQ ELCAMINO NONUNIT {t.name} local={t.localScale:F6} world={t.lossyScale:F6} parent={t.parent?.name}");
        }
        finally { Object.DestroyImmediate(root); }
    }
    [MenuItem("ABQ/Bake Jesse El Camino")]
    public static void Bake()
    {
        Folder("Assets/Resources/NM");
        var catalog=ReadCatalog();
        var lib=BuildMaterials(catalog);
        var vehicle=new GameObject("ElCamino");
        try
        {
            AddPacket(vehicle.transform,"Body.fbx","JEC_BodySource");
            AddPacket(vehicle.transform,"Details.fbx","JEC_DetailSource");
            ValidatePacketGeometry(vehicle.transform,"JEC_BodySource","Body.fbx",catalog.geometry.Body);
            ValidatePacketGeometry(vehicle.transform,"JEC_DetailSource","Details.fbx",catalog.geometry.Details);
            foreach(string name in WheelNames.Concat(new[]{"JEC_DriverSeat","JEC_DriverEye","JEC_DriverThreshold"}))
                Debug.Log($"ABQ ELCAMINO IMPORTED {name}={vehicle.transform.InverseTransformPoint(Exact(vehicle.transform,name).position):F4}");
            foreach(string name in WheelNames.Concat(new[]{"JEC_DriverDoor","JEC_PassengerDoor","JEC_SpeedNeedle","JEC_TachNeedle"}))
                OrientPivot(vehicle.transform,name,Quaternion.identity);
            OrientPivot(vehicle.transform,"JEC_SteeringWheel",Quaternion.LookRotation(new Vector3(0,-.3338f,.9426f).normalized,Vector3.up));
            AttachInteriorTrim(vehicle.transform,"JEC_DriverDoorTrim","JEC_DriverDoor");
            AttachInteriorTrim(vehicle.transform,"JEC_PassengerDoorTrim","JEC_PassengerDoor");
            var proxy=Exact(vehicle.transform,"JEC_CrashHoodHull").GetComponent<MeshRenderer>();
            if(proxy)proxy.enabled=false;
            var meshes=vehicle.GetComponentsInChildren<MeshRenderer>(true);
            Require(meshes.Length>0,"no authored mesh renderers");
            var used=new HashSet<string>();
            Bounds bounds=default,coreBounds=default;bool hasBounds=false,hasCoreBounds=false;long tris=0,vertices=0;
            foreach(var renderer in meshes)
            {
                var filter=renderer.GetComponent<MeshFilter>();
                var mesh=filter?filter.sharedMesh:null;
                Require(mesh&&mesh.isReadable&&mesh.subMeshCount==1&&mesh.GetTopology(0)==MeshTopology.Triangles,
                    "expected readable single-submesh authored renderer: "+renderer.name);
                Require(UnitScale(renderer.transform),"non-unit authored mesh scale: "+renderer.name);
                if(renderer==proxy)continue;
                Require(renderer.sharedMaterials.Length==1&&renderer.sharedMaterial,"one FBX material per renderer: "+renderer.name);
                string key=renderer.sharedMaterial.name;
                Require(lib.TryGetValue(key,out var mat),"FBX material missing from catalog: "+key);
                renderer.sharedMaterial=mat;used.Add(key);
                Require(mesh.normals.Length==mesh.vertexCount,"missing imported normals: "+renderer.name);
                if(renderer.enabled&&(mat.GetTexture("_BaseColorMap")||mat.GetTexture("_NormalMap")||mat.GetTexture("_MaskMap")))
                    Require(mesh.uv.Length==mesh.vertexCount,"textured mesh lacks UVs: "+renderer.name);
                if(renderer.enabled&&mat.GetTexture("_NormalMap"))Require(mesh.tangents.Length==mesh.vertexCount,"normal-mapped mesh lacks tangents: "+renderer.name);
                if(!renderer.enabled)continue;
                if(!hasBounds){bounds=renderer.bounds;hasBounds=true;}else bounds.Encapsulate(renderer.bounds);
                if(!IsMirrorGeometry(renderer.transform))
                {
                    if(!hasCoreBounds){coreBounds=renderer.bounds;hasCoreBounds=true;}else coreBounds.Encapsulate(renderer.bounds);
                }
                tris+=mesh.GetIndexCount(0)/3;vertices+=mesh.vertexCount;
            }
            Require(hasBounds&&hasCoreBounds,"no visible authored vehicle geometry");
            ValidateRig(vehicle.transform,bounds,coreBounds);
            PrefabUtility.SaveAsPrefabAsset(vehicle,Prefab,out bool success);
            Require(success&&AssetDatabase.LoadAssetAtPath<GameObject>(Prefab),"failed to save authored Resources prefab");
            AssetDatabase.SaveAssets();
            Debug.Log($"ABQ ELCAMINO BAKE complete: {meshes.Length} mesh renderers, {vertices} visible vertices, {tris} visible triangles, {used.Count}/{lib.Count} materials, bounds {bounds.size:F3}; {Prefab}");
        }
        finally{Object.DestroyImmediate(vehicle);}
    }
}
