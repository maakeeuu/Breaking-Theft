using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

public sealed class Ducati848Importer : AssetPostprocessor
{
    const string Model="Assets/Art/Ducati848/Ducati848.fbx";
    void OnPreprocessModel()
    {
        if(assetPath!=Model)return;
        var m=(ModelImporter)assetImporter;
        m.importAnimation=false;m.importBlendShapes=false;m.importCameras=false;m.importLights=false;m.addCollider=false;
        m.preserveHierarchy=true;m.bakeAxisConversion=true;m.globalScale=1;m.useFileScale=true;
        m.meshCompression=ModelImporterMeshCompression.Off;m.isReadable=false;
        m.importNormals=ModelImporterNormals.Import;m.importTangents=ModelImporterTangents.CalculateMikk;
        m.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;m.materialLocation=ModelImporterMaterialLocation.InPrefab;
    }
}

public static class Ducati848Bake
{
    const string Dir="Assets/Art/Ducati848/";
    const string Destination="Assets/Resources/Vehicles/Ducati848.prefab";
    [Serializable] sealed class Entry
    {
        public float[] base_color,emission;
        public float metallic,roughness,coat,transmission,emission_strength;
    }
    static void Require(bool ok,string reason){if(!ok)throw new InvalidDataException("Ducati 848: "+reason);}
    static void Folder(string path)
    {
        path=path.TrimEnd('/');
        if(AssetDatabase.IsValidFolder(path))return;
        int split=path.LastIndexOf('/');
        Require(split>0,"invalid folder "+path);
        string parent=path.Substring(0,split),name=path.Substring(split+1);
        Folder(parent);AssetDatabase.CreateFolder(parent,name);
    }
    static Transform Find(Transform root,string name)=>root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name==name);
    static Color FromLinear(float[] rgb,float alpha=1)
    {
        if(rgb==null||rgb.Length<3)return new Color(.3f,.3f,.3f,alpha);
        Color c=new Color(rgb[0],rgb[1],rgb[2],alpha).gamma;c.a=alpha;return c;
    }
    static Dictionary<string,Entry> Catalog()
    {
        string json=File.ReadAllText(Dir+"MaterialManifest.json");
        var result=new Dictionary<string,Entry>();
        foreach(Match m in Regex.Matches(json, @"""([^""]+)""\s*:\s*(\{[^{}]*\})"))
        {
            var entry=JsonUtility.FromJson<Entry>(m.Groups[2].Value);
            if(m.Groups[1].Value.StartsWith("DUC_")) result.Add(m.Groups[1].Value,entry);
        }
        Require(result.Count>5,"no valid material manifest entries");return result;
    }
    static (string map,float tile,float normal,float albedo,float smooth) Detail(string name)
    {
        return name switch
        {
            "DUC_Tire" or "DUC_TireEmbossed"=>("TireRubber",6,.60f,.44f,.60f),
            "DUC_Seat"=>("SeatVinyl",5,.80f,.52f,.62f),
            "DUC_BlackPlastic" or "DUC_CockpitSatin"=>("MoldedPlastic",5,.68f,.44f,.58f),
            "DUC_GripRubber" or "DUC_MechanicalRubber"=>("GripRubber",4,.64f,.42f,.60f),
            "DUC_Metal" or "DUC_BrushedAluminium" or "DUC_CockpitMachinedAluminium" or "DUC_ExhaustSteel" or "DUC_BrakeSteel"=>("BrushedAluminium",4,.63f,.40f,.65f),
            "DUC_CastAluminium" or "DUC_CockpitCastAluminium" or "DUC_EngineGrey" or "DUC_BremboCast"=>("CastMetal",5,.71f,.42f,.55f),
            "DUC_RedPaint"=>("PaintOrangePeel",4,.33f,.15f,.32f),
            "DUC_WheelBlack" or "DUC_BlackMetal" or "DUC_BrakeCarrier"=>("PowderCoat",4,.50f,.29f,.48f),
            _=>default
        };
    }
    static Material MaterialOf(string name,Entry entry)
    {
        var shader=Shader.Find("HDRP/Lit");Require(shader,"HDRP/Lit unavailable");
        string path=Dir+"Materials/"+name+".mat";var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        bool fresh=!mat;if(fresh)mat=new Material(shader);
        mat.shader=shader;mat.name=name;mat.enableInstancing=true;
        bool glass=entry.transmission>.2f||name.Contains("Glass")||name.Contains("Windscreen");
        float alpha=glass?Mathf.Lerp(.70f,.12f,entry.transmission):1;
        if(name.Contains("TailGlass"))alpha=.45f;
        if(name.Contains("HeadlampGlass"))alpha=.10f;
        var color=FromLinear(entry.base_color,alpha);
        mat.SetColor("_BaseColor",color);mat.SetFloat("_Metallic",name=="DUC_RedPaint"?0:entry.metallic);
        mat.SetFloat("_Smoothness",1-Mathf.Clamp01(entry.roughness));mat.SetFloat("_CoatMask",entry.coat);
        mat.SetFloat("_SurfaceType",glass?1:0);mat.SetFloat("_BlendMode",0);
        mat.SetFloat("_DoubleSidedEnable",glass?1:0);mat.SetFloat("_TransparentFogEnable",1);
        mat.SetFloat("_RefractionModel",0);mat.SetFloat("_ZWrite",glass?0:1);mat.SetFloat("_TransparentZWrite",0);
        mat.SetFloat("_EnableBlendModePreserveSpecularLighting",1);mat.SetFloat("_AlphaCutoffEnable",0);
        mat.renderQueue=glass?(int)RenderQueue.Transparent:(int)RenderQueue.Geometry;
        foreach(var pair in new[]{("_BaseColorMap","_BaseColor.png"),("_NormalMap","_Normal.png"),("_MaskMap","_Mask.png")})
        {
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"Textures/"+name+pair.Item2);
            if(tex)mat.SetTexture(pair.Item1,tex);
        }
        var detail=Detail(name);
        if(detail.map!=null)
        {
            var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"Textures/"+detail.map+"_Detail.png");
            Require(tex,"missing detail map "+detail.map);
            mat.SetTexture("_DetailMap",tex);mat.SetTextureScale("_DetailMap",new Vector2(detail.tile,detail.tile));
            mat.SetFloat("_UVDetail",0);mat.SetVector("_UVDetailsMappingMask",new Vector4(1,0,0,0));
            mat.SetFloat("_LinkDetailsWithBase",0);mat.SetFloat("_DetailNormalScale",detail.normal);
            mat.SetFloat("_DetailAlbedoScale",detail.albedo);mat.SetFloat("_DetailSmoothnessScale",detail.smooth);
        }
        // Physical bulbs remain dark by default; their individual material property
        // blocks are animated through the actual bike control state.
        var emission=FromLinear(entry.emission);
        bool bulb=name.StartsWith("DUC_HeadlampLow")||name.StartsWith("DUC_HeadlampHigh")||name.StartsWith("DUC_Indicator")||
            name.StartsWith("DUC_TailEmitter")||name.StartsWith("DUC_PositionLamp")||name.StartsWith("DUC_PlateLight")||name.StartsWith("DUC_DashShift")||name.StartsWith("DUC_DashTurn")||name=="DUC_DashNeutral"||name=="DUC_DashFuel"||name=="DUC_DashOil"||name=="DUC_DashHighBeam";
        mat.SetColor("_EmissiveColor",bulb?Color.black:emission*entry.emission_strength);
        mat.SetColor("_EmissiveColorLDR",emission);mat.SetFloat("_EmissiveIntensity",entry.emission_strength);mat.SetFloat("_UseEmissiveIntensity",0);
        HDMaterial.ValidateMaterial(mat);
        if(detail.map!=null)mat.EnableKeyword("_DETAIL_MAP");
        // EmissiveColor remains enabled by HDRP independently of the optional map keyword.
        if(fresh)AssetDatabase.CreateAsset(mat,path);else EditorUtility.SetDirty(mat);
        return mat;
    }
    static void Box(GameObject o,Vector3 c,Vector3 size)
    {var b=o.AddComponent<BoxCollider>();b.center=c;b.size=size;}
    static Mesh TyreProxy(string name,float radius,float width)
    {
        string path=Dir+"Materials/"+name+".asset";
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        var mesh=new Mesh{name=name};const int n=18;var vertices=new List<Vector3>();var triangles=new List<int>();
        // Solid barrel with rounded shoulders; slightly undersized so tyre forces
        // are carried by the suspension ray rather than the emergency collider.
        for(int s=0;s<4;s++)
        {
            float x=width*(s==0?-.5f:s==1?-.30f:s==2?.30f:.50f);
            float r=radius*(s==0||s==3?.76f:1);
            for(int i=0;i<n;i++){float a=i*2*Mathf.PI/n;vertices.Add(new Vector3(x,r*Mathf.Cos(a),r*Mathf.Sin(a)));}
        }
        for(int s=0;s<3;s++)for(int i=0;i<n;i++)
        {
            int a=s*n+i,b=s*n+(i+1)%n,c=(s+1)*n+(i+1)%n,d=(s+1)*n+i;
            triangles.AddRange(new[]{a,b,c,a,c,d});
        }
        int left=vertices.Count;vertices.Add(new Vector3(-width*.5f,0,0));
        int right=vertices.Count;vertices.Add(new Vector3(width*.5f,0,0));
        for(int i=0;i<n;i++){triangles.AddRange(new[]{left,(i+1)%n,i,right,3*n+i,3*n+(i+1)%n});}
        mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        if(existing){EditorUtility.CopySerialized(mesh,existing);Object.DestroyImmediate(mesh);return existing;}
        AssetDatabase.CreateAsset(mesh,path);return mesh;
    }
    static void WheelCollider(Transform wheel,string name,float radius,float width)
    {
        var proxy=new GameObject(name);proxy.layer=9;proxy.transform.SetParent(wheel,false);proxy.transform.rotation=Quaternion.identity;
        var c=proxy.AddComponent<MeshCollider>();c.sharedMesh=TyreProxy(name,radius,width);c.convex=true;
    }
    [MenuItem("Breaking Theft/Build Ducati 848 Prefab")]
    public static void Build()
    {
        Require(File.Exists(Dir+"Ducati848.fbx"),"missing approved source FBX");
        Require(File.Exists(Dir+"MaterialManifest.json"),"missing model material manifest");
        Folder(Dir+"Materials");Folder("Assets/Resources/Vehicles");
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        AssetDatabase.ImportAsset(Dir+"Ducati848.fbx",ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
        var imported=AssetDatabase.LoadAssetAtPath<GameObject>(Dir+"Ducati848.fbx");
        Require(imported,"FBX import failed");
        var root=new GameObject("Ducati848");
        try
        {
            var model=(GameObject)PrefabUtility.InstantiatePrefab(imported);model.transform.SetParent(root.transform,false);
            if(PrefabUtility.IsPartOfPrefabInstance(model))PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            var anchors=new[]{"Ducati848_Root","Chassis","Steering_Pivot","FrontSuspension_Travel","FrontWheel_Pivot","RearSwingarm_Pivot","RearWheel_Pivot","Kickstand_Pivot","RearShock_Pivot","RearShockLower",
                "RiderSeat","PassengerSeat","RiderHand_L","RiderHand_R","RiderFoot_L","RiderFoot_R","EngineAudio","ExhaustAudio","IntakeAudio"};
            foreach(string a in anchors)Require(Find(root.transform,a),"missing authored pivot or anchor "+a);
            var front=Find(root.transform,"FrontWheel_Pivot");var rear=Find(root.transform,"RearWheel_Pivot");
            var axis=Vector3.ProjectOnPlane(front.position-rear.position,Vector3.up);
            Require(Mathf.Abs(axis.magnitude-1.43f)<.015f,"wheelbase differs from 1.430m: "+axis.magnitude);
            if(Vector3.Dot(axis.normalized,Vector3.forward)<.999f)
                model.transform.rotation=Quaternion.FromToRotation(axis.normalized,Vector3.forward)*model.transform.rotation;
            Require(Mathf.Abs(front.position.y-.2999f)<.012f&&Mathf.Abs(rear.position.y-.3149f)<.012f,
                "wheel centers not in Unity metre Y-up ground frame: "+front.position+" "+rear.position);
            Require(Mathf.Abs(front.position.z-.715f)<.016f&&Mathf.Abs(rear.position.z+.715f)<.016f,"axle centers not centered: "+front.position+" "+rear.position);
            Require(Mathf.Abs(Find(root.transform,"RiderSeat").position.y-.83f)<.018f,"seat anchor height");
            Require(Mathf.Abs(Vector3.Distance(Find(root.transform,"RearShock_Pivot").position,Find(root.transform,"RearShockLower").position)-.2845f)<.014f,"approved rear shock hinge spacing");
            var catalog=Catalog();var library=new Dictionary<string,Material>();foreach(var item in catalog)library[item.Key]=MaterialOf(item.Key,item.Value);
            var lods=new List<Renderer>[5];for(int j=0;j<5;j++)lods[j]=new();
            var counts=new long[5];var materialCounts=new int[5];
            foreach(var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var old=r.sharedMaterials;
                for(int s=0;s<old.Length;s++)
                {
                    Require(old[s],"missing mesh slot "+r.name);
                    Require(library.TryGetValue(old[s].name,out var mapped),"FBX material not in manifest "+old[s].name);
                    old[s]=mapped;
                }
                r.sharedMaterials=old;
                Require(r.name.Length>5&&r.name.StartsWith("LOD")&&r.name[3]>='0'&&r.name[3]<='4',"unexpected renderer "+r.name);
                int i=r.name[3]-'0';lods[i].Add(r);materialCounts[i]+=old.Length;
                var mesh=r.GetComponent<MeshFilter>().sharedMesh;Require(mesh,"mesh filter "+r.name);
                for(int s=0;s<mesh.subMeshCount;s++)counts[i]+=(long)mesh.GetIndexCount(s)/3;
                r.shadowCastingMode=i<=2?ShadowCastingMode.On:ShadowCastingMode.Off;
            }
            var group=root.AddComponent<LODGroup>();group.fadeMode=LODFadeMode.None;
            float[] heights={.28f,.14f,.065f,.026f,.004f};var lodDef=new LOD[5];
            for(int j=0;j<5;j++)
            {
                Require(lods[j].Count>0,"missing LOD"+j);
                lodDef[j]=new LOD(heights[j],lods[j].ToArray());
                Debug.Log($"ABQ DUCATI LOD{j} triangles={counts[j]} renderers={lods[j].Count} materialSlots={materialCounts[j]}");
            }
            group.SetLODs(lodDef);group.RecalculateBounds();
            var bounds=lods[0][0].bounds;foreach(var r in lods[0])bounds.Encapsulate(r.bounds);
            Require(bounds.size.z>1.92f&&bounds.size.z<2.30f&&bounds.max.y<1.22f&&bounds.max.y>1.04f,"unreasonable assembled dimensions "+bounds);
            foreach(var t in root.GetComponentsInChildren<Transform>(true))t.gameObject.layer=9;
            Box(root,new Vector3(0,.42f,.025f),new Vector3(.42f,.50f,.91f));
            Box(root,new Vector3(0,.815f,.035f),new Vector3(.40f,.26f,.49f));
            Box(root,new Vector3(0,.775f,.56f),new Vector3(.49f,.26f,.37f));
            Box(root,new Vector3(0,.91f,-.665f),new Vector3(.36f,.20f,.52f));
            WheelCollider(front,"DucatiFrontTyreProxy",.256f,.112f);
            WheelCollider(rear,"DucatiRearTyreProxy",.267f,.168f);
            var rigid=root.AddComponent<Rigidbody>();rigid.mass=195.47f;rigid.centerOfMass=new Vector3(0,.52f,-.027f);
            rigid.isKinematic=true;rigid.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;rigid.interpolation=RigidbodyInterpolation.Interpolate;
            root.AddComponent<ABQ.Ducati848Vehicle>();
            Require(PrefabUtility.SaveAsPrefabAsset(root,Destination),"could not save isolated prefab");
            Debug.Log($"ABQ DUCATI PREFAB {Destination} bounds={bounds.size} wheelbase={axis.magnitude:F4} materials={library.Count} rootAxis={front.position-rear.position}");
        }
        finally {Object.DestroyImmediate(root);}
        AssetDatabase.SaveAssets();AssetDatabase.Refresh();
    }
    public static void BuildPlayer(){Build();Production.Build();}
    public static void BuildQA(){Build();Production.BuildQA();}
}
