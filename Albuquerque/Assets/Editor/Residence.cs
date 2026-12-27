using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using ABQ;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

public static class Residence
{
    [Serializable] class Data { public Surface[] materials; public Block[] blocks; }
    [Serializable] class Block
    {
        public string name;
        public float x,z,w,d,h,baseY;
    }
    [Serializable] class Surface
    {
        public string name,color,texture;
        public float smoothness,metallic,glow;
        public bool flat;
    }
    const string Generated="Assets/Materials/";
    static readonly HashSet<string> NoShade=new(){"Day","Sheer","Shade","Opal","LnGlow","HallLight","WindowFilm","CwVent","YWater","BronzeGlass"};
    static T Asset<T>(string path) where T:Object => AssetDatabase.LoadAssetAtPath<T>(path);
    static Dictionary<string,Material> Load(string folder,string data) =>
        Load(folder,JsonUtility.FromJson<Data>(File.ReadAllText(folder+data)).materials);

    static Dictionary<string,Material> Load(string folder,params Surface[] surfaces)
    {
        var dict=new Dictionary<string,Material>();
        foreach(var s in surfaces)
        {
            string file=Generated+s.name+".mat";
            Material m=Asset<Material>(file);
            bool create=m==null;
            if(create)m=new Material(Shader.Find("HDRP/Lit"));
            ColorUtility.TryParseHtmlString(s.color,out Color c);
            m.SetColor("_BaseColor",c);
            m.SetFloat("_Metallic",s.metallic);
            m.SetFloat("_Smoothness",s.smoothness);
            m.SetFloat("_DoubleSidedEnable",s.flat||s.name is "WW_Whisker" or "WW_Umber" or "WW_Ash" or "WW_Iris" or "WW_Pupil" or "Woven" or "Leaf" or "Tip"?1:0);
            Texture2D texture=null;
            if(!string.IsNullOrEmpty(s.texture))
            {
                texture=Asset<Texture2D>(folder+s.texture);
                if(!texture)Debug.LogWarning("Texture missing "+s.texture);
                m.SetTexture("_BaseColorMap",texture);
                if(s.texture=="Canopy.png")
                {
                    m.SetFloat("_AlphaCutoffEnable",1);
                    m.SetFloat("_AlphaCutoff",.49f);
                    m.SetTexture("_NormalMap",null);
                }
                if (s.texture=="JPAtlas.png")
                {
                    m.SetTexture("_MaskMap",Asset<Texture2D>(folder+"JPAtlas_Mask.png"));
                    m.SetFloat("_MetallicRemapMax",1);
                    m.SetFloat("_SmoothnessRemapMin",.05f);
                    m.SetFloat("_SmoothnessRemapMax",.68f);
                }
                if(s.texture=="JPFace.png")
                {
                    var skinMask=Asset<Texture2D>(folder+"JPFace_Mask.png");
                    if(!skinMask) throw new InvalidDataException("Missing Jesse skin mask.");
                    m.SetTexture("_MaskMap",skinMask);
                    m.SetFloat("_SmoothnessRemapMin",0);
                    m.SetFloat("_SmoothnessRemapMax",1);
                }
                string map=folder+Path.GetFileNameWithoutExtension(s.texture)+"_Normal"+Path.GetExtension(s.texture);
                var normal=Asset<Texture2D>(map);
                if(normal)
                {
                    m.SetTexture("_NormalMap",normal);
                    m.SetFloat("_NormalScale",s.name=="WW_Complexion"?1.5f:s.name.StartsWith("Brick")?.87f:.58f);
                }
            }
            if(s.name=="JP_Fibres")
            {
                m.SetFloat("_AlphaCutoffEnable",1);
                m.SetFloat("_AlphaCutoff",.31f);
                m.SetFloat("_AlphaCutoffShadow",.42f);
            }
            if(s.name is "JPFaceCopper" or "JPFaceBrow" or "JP_Fibres" or "JP_Umber" or "JP_Walnut"
                or "JP_Chestnut" or "JP_Shadow" or "JP_LightBrown" or "JP_Locks")
            {
                m.SetFloat("_MaterialID",4);
                m.SetFloat("_DoubleSidedEnable",1);
                m.SetColor("_SpecularColor",new Color(.025f,.019f,.015f,1f));
                m.SetFloat("_Smoothness",.13f);
                m.SetFloat("_ReceivesSSR",0);
            }
            if(s.name.StartsWith("JPFace"))m.SetFloat("_DoubleSidedEnable",1);
            if(s.glow>0)
            {
                if(texture)m.SetTexture("_EmissiveColorMap",texture);
                m.SetColor("_EmissiveColor",c.linear*s.glow);
                m.SetFloat("_UseEmissiveIntensity",0);
                m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeIndirectEmission;
            }
            if(s.name is "WindowFilm" or "Sheer" or "YWater")
            {
                m.SetFloat("_SurfaceType",1);
                m.SetFloat("_BlendMode",0);
                m.SetFloat("_ZWrite",0);
                m.SetFloat("_DoubleSidedEnable",1);
                c.a=s.name=="YWater"?.87f:s.name=="Sheer"?.33f:.16f;
                if(s.name=="Sheer")
                {
                    // A woven veil, not a luminous window card. Retain its authored weave,
                    // colour and roughness; the existing room/window lights light it.
                    m.SetTexture("_EmissiveColorMap",null);
                    m.SetColor("_EmissiveColor",Color.black);
                    m.SetFloat("_EnableBlendModePreserveSpecularLighting",0);
                    m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                }
                m.SetColor("_BaseColor",c);
                if(s.name=="YWater")
                {
                    m.SetTexture("_NormalMap",Asset<Texture2D>(folder+"Pool_Normal.png"));
                    m.SetFloat("_NormalScale",.54f);
                }
            }
            if(s.name=="FtTar")StreetPaving.Bind(m);
            HDMaterial.ValidateMaterial(m);
            if(s.name is "WindowFilm" or "Sheer" or "YWater")m.renderQueue=3000;
            if(create)AssetDatabase.CreateAsset(m,file);
            else EditorUtility.SetDirty(m);
            dict.Add(s.name,m);
        }
        return dict;
    }

    static GameObject Spawn(string path)
    {
        var original=Asset<GameObject>(path);
        if(!original)throw new FileNotFoundException(path);
        var obj=(GameObject)PrefabUtility.InstantiatePrefab(original);
        PrefabUtility.UnpackPrefabInstance(obj,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
        return obj;
    }
    [MenuItem("ABQ/Rebuild Jesse")]
    public static void PrepareJesse()
    {
        const string folder = "Assets/Actor/";
        var materials = Load(folder,"JesseMaterials.json");
        var fb = Spawn(folder+"Jesse.fbx");
        try
        {
            fb.name = "Jesse";
            fb.transform.localEulerAngles=Vector3.zero;
            foreach (var t in fb.GetComponentsInChildren<Transform>()) t.gameObject.layer=8;
            var skins = fb.GetComponentsInChildren<SkinnedMeshRenderer>();
            if (skins.Length==0 || !skins.Any(r=>r.sharedMesh.GetBlendShapeIndex(WalterMotion.GripName)>=0))
                throw new InvalidDataException("Missing Jesse rig or handset grip.");
            var eyes=skins.SingleOrDefault(r=>r.sharedMesh.GetBlendShapeIndex("JPBlink")>=0);
            if(!eyes || eyes.sharedMesh.GetBlendShapeIndex("JPLookLeft")<0 ||
                eyes.sharedMesh.GetBlendShapeIndex("JPLookRight")<0)
                throw new InvalidDataException("Jesse FBX needs blink and both gaze poses.");
            var faceLayers = skins.Where(r=>r.sharedMesh.GetBlendShapeIndex("JPFocus") >= 0).ToArray();
            if (faceLayers.Length != 2 || faceLayers.Any(r=>r.sharedMesh.GetBlendShapeIndex("JPBreath") < 0))
                throw new InvalidDataException("Jesse needs JPFocus and JPBreath on both the skin and facial hair.");
            Debug.Log("ABQ face layers: " + string.Join(", ", faceLayers.Select(r=>r.name)));
            Debug.Log($"ABQ eye poses: {eyes.sharedMesh.blendShapeCount} on {eyes.name}");
            foreach(var r in skins)
            {
                r.sharedMaterials=r.sharedMaterials.Select(m=>materials.TryGetValue(m.name,out Material found)?found:throw new Exception("Unmapped actor material: "+m.name)).ToArray();
                // The sub-millimetre beard tubes cannot resolve in a room shadow map.
                if (r.name.EndsWith("Expression")) r.shadowCastingMode = ShadowCastingMode.Off;
                r.updateWhenOffscreen=true;
            }
            Debug.Log($"ABQ Jesse: {skins.Length} skins, {skins.Sum(r=>r.sharedMesh.vertexCount)} vertices");
            PrefabUtility.SaveAsPrefabAsset(fb,"Assets/Interface/Resources/NM/Jesse.prefab",out bool success);
            if(!success) throw new Exception("Could not save Jesse prefab");
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(fb); }
    }

    [MenuItem("ABQ/Rebuild Vela handset")]
    public static void PrepareHandset()
    {
        const string folder = "Assets/Interface/Resources/NM/";
        var materials = Load(folder,
            new Surface { name="VelaBody", color="#20232a", smoothness=.49f, metallic=.1f },
            new Surface { name="VelaSlot", color="#080a0f", smoothness=.36f },
            new Surface { name="VelaMetal", color="#b1bac8", smoothness=.74f, metallic=.7f },
            new Surface { name="VelaKeys", color="#ffffff", smoothness=.57f, texture="Vela.png", glow=3.5f },
            new Surface { name="VelaLCD", color="#ffffff", smoothness=.38f, texture="Lcd.png", glow=32f });
        SaveProp("Vela", "Handset", materials);
    }

    [MenuItem("ABQ/Rebuild Somsoung Star")]
    public static void PrepareStar()
    {
        const string folder = "Assets/Interface/Resources/NM/";
        var atlas = Asset<Texture2D>(folder+"StarLcd.png");
        if (!atlas || atlas.width != 1920 || atlas.height != 3200)
            throw new InvalidDataException("Expected 4 x 4 Star LCD atlas at 480 x 800 per tile.");
        var materials = Load(folder,
            new Surface { name="StarFront", color="#ffffff", smoothness=.68f, texture="StarFront.png" },
            new Surface { name="StarBack", color="#ffffff", smoothness=.57f, texture="StarBack.png" },
            new Surface { name="StarRose", color="#ec92a6", smoothness=.68f, metallic=.34f },
            new Surface { name="StarTrim", color="#d38a99", smoothness=.82f, metallic=.78f },
            new Surface { name="StarChrome", color="#ddd8d6", smoothness=.79f, metallic=.82f },
            new Surface { name="StarDark", color="#261b26", smoothness=.54f, metallic=.17f },
            new Surface { name="StarLens", color="#14203a", smoothness=.89f, metallic=.4f },
            new Surface { name="StarLCD", color="#ffffff", smoothness=.38f, texture="StarLcd.png", glow=28f });
        SaveProp("Star", "StarHandset", materials);
    }

    static void SaveProp(string model, string prefab, Dictionary<string, Material> materials)
    {
        var prop = Spawn("Assets/Art/"+model+".abq");
        try
        {
            prop.name=model;
            foreach (var t in prop.GetComponentsInChildren<Transform>()) t.gameObject.layer=8;
            foreach (var r in prop.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial=materials[r.name];
            PrefabUtility.SaveAsPrefabAsset(prop,"Assets/Interface/Resources/NM/"+prefab+".prefab",out bool success);
            if(!success) throw new Exception("Could not save " + model + " prefab");
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(prop); }
    }

    [MenuItem("ABQ/Rebuild house keys")]
    public static void PrepareKeys()
    {
        const string folder = "Assets/Interface/Resources/NM/";
        var materials = Load(folder,
            new Surface { name="KeyNickel", color="#D1D6DE", metallic=.94f, smoothness=.68f },
            new Surface { name="KeyBrass", color="#DDA558", metallic=.88f, smoothness=.61f },
            new Surface { name="KeyTag", color="#119C98", metallic=.08f, smoothness=.38f },
            new Surface { name="KeyEnamel", color="#F4F1D9", metallic=.02f, smoothness=.44f });
        SaveProp("HouseKeys", "HouseKeys", materials);
    }

    [MenuItem("ABQ/Rebuild revolver and impact surfaces")]
    public static void PrepareRevolver()
    {
        const string folder = "Assets/Interface/Resources/NM/";
        foreach (var icon in new[] { "WheelSkin", "LCR", "WheelKeys", "WheelFist" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(folder + icon + ".png");
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
        }
        var materials = Load(folder,
            new Surface { name="LCRFrame", color="#424853", metallic=.72f, smoothness=.62f },
            new Surface { name="LCRPolymer", color="#34383e", metallic=.08f, smoothness=.43f },
            new Surface { name="LCRRubber", color="#202328", smoothness=.30f },
            new Surface { name="LCRSteel", color="#c3c4c6", metallic=.86f, smoothness=.62f },
            new Surface { name="LCRPolish", color="#dedee4", metallic=.88f, smoothness=.78f },
            new Surface { name="LCRDark", color="#0d1016", metallic=.12f, smoothness=.36f });
        SaveProp("LCR", "Revolver", materials);

        PrepareShotTargets();
    }

    [MenuItem("ABQ/Rebuild impact surfaces only")]
    public static void PrepareShotTargets()
    {
        const string folder = "Assets/Interface/Resources/NM/";
        // Separate query meshes keep the existing movement boxes and camera intact.
        // Bake the collider data with the player, never cook the house on the first shot.
        var room = Spawn("Assets/Art/WhiteHouse.abq");
        try
        {
            room.name = "ShotTargets";
            foreach (var filter in room.GetComponentsInChildren<MeshFilter>())
            {
                var obj = filter.gameObject;
                obj.layer = Revolver.TargetLayer;
                Object.DestroyImmediate(obj.GetComponent<MeshRenderer>());
                var collider = obj.AddComponent<MeshCollider>();
                collider.excludeLayers = ~0;
                collider.sharedMesh = filter.sharedMesh;
                Object.DestroyImmediate(filter);
            }
            PrefabUtility.SaveAsPrefabAsset(room,folder+"ShotTargets.prefab",out bool success);
            if (!success) throw new Exception("Could not save impact surfaces");
            AssetDatabase.SaveAssets();
        }
        finally { Object.DestroyImmediate(room); }
    }

    static void Architecture()
    {
        var surfaces=Load("Assets/Art/","House.json");
        var room=Spawn("Assets/Art/WhiteHouse.abq");
        Transform Leaf(string name,Vector3 pivot,Vector3 center,Vector3 size)
        {
            var leaf=new GameObject(name,typeof(BoxCollider));
            leaf.transform.position=pivot;
            var box=leaf.GetComponent<BoxCollider>();
            box.center=center;
            box.size=size;
            return leaf.transform;
        }
        var front=Leaf("Front hinge",new(3.03f,0,-2.89f),new(0,1.094f,-.53f),new(.08f,2.18f,1.042f));
        var garage=Leaf("Garage hinge",new(4.05f,0,1.08f),new(0,1.211f,-.51f),new(.066f,2.134f,1.019f));
        garage.rotation=Quaternion.Euler(0,-90,0);
        var utility=Leaf("Utility hinge",new(15.93f,0,1.34f),new(0,1.215f,-.50f),new(.069f,2.106f,.995f));
        utility.rotation=Quaternion.Euler(0,180,0);
        var patio=Leaf("Patio slider",new(.811f,0,6.126f),new(0,1.235f,0),new(1.62f,2.18f,.05f));
        // A separate moving leaf keeps the board pivot at the mounting bolts.
        var board=Leaf("Springboard",new(14.73f,.291f,12.475f),new(-.521f,0,0),new(1.72f,.086f,.526f));
        var hatch=Leaf("Floor hatch",new(17.57f,.13f,2.4f),new(0,-.02f,-.40f),new(.80f,.055f,.80f));
        foreach(var mr in room.GetComponentsInChildren<MeshRenderer>())
        {
            int suffix=mr.name.IndexOf("__",StringComparison.Ordinal);
            var surface=suffix<0?mr.name:mr.name.Substring(suffix+2);
            // Ten real wall openings used an indoor emission card + exterior fake glass.
            // Keep the frame/collision and put the existing clear film on the actual pane.
            // The bath "sheer" is a flat transom pane, unlike the shaped room curtains.
            bool pane=surface=="BronzeGlass" || mr.name=="Ensuite__Sheer";
            mr.sharedMaterial=surfaces[pane?"WindowFilm":surface];
            if(surface=="Day")mr.enabled=false;
            if(surface=="YWater")mr.gameObject.AddComponent<PoolSurface>();
            if(NoShade.Contains(surface))
            {
                mr.shadowCastingMode=ShadowCastingMode.Off;
                mr.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            }
            var hinge=mr.name.StartsWith("EntryLeaf__")?front:mr.name.StartsWith("Slider__")?patio:
                mr.name.StartsWith("GarageLeaf__")?garage:mr.name.StartsWith("UtilityLeaf__")?utility:
                mr.name.StartsWith("Hatch__")?hatch:mr.name.StartsWith("Springboard__")?board:null;
            if(hinge)
            {
                mr.transform.SetParent(hinge,true);
                continue;
            }
            mr.gameObject.isStatic=true;
            mr.staticShadowCaster=true;
        }
        var barriers=new GameObject("Collision");
        void Box(string name,float x,float z,float w,float d,float h=3,float y=0,float angle=0)
        {
            var obj=new GameObject(name,typeof(BoxCollider));
            obj.transform.SetParent(barriers.transform);
            obj.transform.position=new Vector3(x,y+h/2,z);
            obj.transform.rotation=Quaternion.Euler(0,angle,0);
            var collider=obj.GetComponent<BoxCollider>();
            collider.size=new Vector3(w,h,d);
            // The same strips describe the map outline and the water volume.
            collider.isTrigger=name=="Detail Pool rim";
        }
        Box("Carpet",0,-1.155f,6.02f,7.49f,.2f,-.2f);
        foreach(var b in JsonUtility.FromJson<Data>(File.ReadAllText("Assets/Art/House.json")).blocks)
            Box(b.name,b.x,b.z,b.w,b.d,b.h,b.baseY);
        Box("Garage soffit",7.33f,-6.29f,5.34f,2.18f,.15f,2.90f);
        Box("South window",0,-5,6.2f,.23f);
        Box("West",-3,-1.15f,.24f,7.99f);
        Box("Hearth",-2.58f,0,.79f,3.04f,1.19f);
        Box("Chimney",-2.77f,.635f,.46f,1.66f);
        Box("Couch",.78f,0,1.04f,2.4f,1);
        Box("Coffee table",-.57f,0,.694f,1.443f,.546f);
        Box("Rocker",-1.60f,-1.85f,.57f,1.09f,1.065f,0,53);
        Box("Chair",-.7f,1.86f,1.094f,1.008f,.99f);
        Box("South sofa",0,-4.29f,2.25f,.96f,1);
        Box("Hutch",2.63f,0,.61f,2.06f,2.22f);
        Box("Entry plant",2.54f,-4.39f,.53f,.56f,.91f);
        Box("Lamp north",-1.89f,1.894f,.59f,.569f,1.33f);
        Box("Lamp south",-1.89f,-3.92f,.59f,.569f,1.33f);
        for(int i=-1;i<=1;i+=2)Box("Screen",-2.28f,2.04f*i,.31f,1.025f,2.03f);
    }

    static GameObject Walter()
    {
        var materials=Load("Assets/Actor/","WalterMaterials.json");
        var root=new GameObject("Walter White");
        var fb=Spawn("Assets/Actor/Walter.fbx");
        fb.transform.SetParent(root.transform,false);
        foreach(var t in root.GetComponentsInChildren<Transform>())t.gameObject.layer=8;
        var bounds=new Bounds();bool first=true;
        foreach(var r in fb.GetComponentsInChildren<Renderer>())
        {
            if(first){bounds=r.bounds;first=false;}else bounds.Encapsulate(r.bounds);
            r.sharedMaterials=r.sharedMaterials.Select(m=>materials.TryGetValue(m.name,out Material found)?found:throw new Exception("Unmapped actor material: "+m.name)).ToArray();
            if(r is SkinnedMeshRenderer sk)sk.updateWhenOffscreen=true;
        }
        var joints=fb.GetComponentsInChildren<Transform>().Where(t=>t.name.StartsWith("WW_")).ToArray();
        Debug.Log("ABQ actor: "+bounds+" Joints: "+string.Join(",",joints.Select(t=>t.name)));
        var ankle=joints.FirstOrDefault(t=>t.name.Contains("Foot"));
        var hips=joints.First(t=>t.name=="WW_Hips");
        if(ankle)Debug.Log($"ABQ hips={hips.position} ankle={ankle.position}");
        fb.transform.localEulerAngles=new Vector3(0,0,0);
        root.transform.SetPositionAndRotation(new Vector3(1.09f,.016f,-2.36f),Quaternion.Euler(0,-29,0));
        var cc=root.AddComponent<CharacterController>();
        cc.radius=.241f;cc.height=1.79f;cc.center=Vector3.up*.90f;
        cc.stepOffset=.18f;cc.skinWidth=.019f;cc.minMoveDistance=0;
        root.AddComponent<WalterMotion>();
        return root;
    }

    static Light Lamp(string name,LightType type,Vector3 position,Vector3 forward,Color color,float energy,float range,bool shadows=false,float size=.14f,float width=1.9f,float height=1.5f)
    {
        var g=new GameObject(name);
        g.transform.SetPositionAndRotation(position,Quaternion.LookRotation(forward));
        var l=g.AddComponent<Light>();l.type=type;
        var hd=g.AddComponent<HDAdditionalLightData>();
        l.type=type;
        l.color=color;
        if(type==LightType.Rectangle)l.areaSize=new Vector2(width,height);
        l.lightUnit=type==LightType.Rectangle?LightUnit.Nits:type==LightType.Directional?LightUnit.Lux:LightUnit.Candela;
        l.intensity=energy;l.range=range;
        if(type==LightType.Directional)hd.angularDiameter=1.4f;
        else if(type==LightType.Point)l.shapeRadius=size;
        hd.EnableShadows(shadows);
        if(shadows)
        {
            hd.SetShadowResolutionOverride(true);
            hd.SetShadowResolution(type==LightType.Directional?4096:1024);
            if(type==LightType.Point && name=="Reading lamp")
            {
                hd.alwaysDrawDynamicShadows=true;
                hd.SetShadowUpdateMode(ShadowUpdateMode.OnEnable);
            }
            hd.useContactShadow.useOverride=true;hd.useContactShadow.@override=true;
        }
        return l;
    }
    static Light Lights()
    {
        var honey=new Color(1,.82f,.624f);
        var sun=Lamp("Late afternoon",LightType.Directional,new Vector3(-4,3,2),new Vector3(.92f,-.75f,.49f),new Color(1,.875f,.737f),1120,30,true);
        RenderSettings.sun=sun;
        for(int i=-1;i<=1;i+=2)
            Lamp("Clerestory "+i,LightType.Rectangle,new Vector3(-2.797f,1.587f,1.94f*i),new Vector3(1,-.22f,-.26f),new Color(1,.894f,.716f),124,7,false,0,.695f,1.58f);
        Lamp("Street skylight",LightType.Rectangle,new Vector3(0,1.644f,-4.57f),new Vector3(.18f,-.16f,1),new Color(.796f,.866f,1),76,8,false,0,3.2f,1.68f);
        Lamp("Patio",LightType.Rectangle,new Vector3(-.2f,1.74f,5.763f),new Vector3(.18f,-.2f,-1),honey,138,9,false,0,3.31f,1.82f);
        Lamp("Sunroom",LightType.Rectangle,new Vector3(-2.617f,1.45f,4.36f),Vector3.right,honey,151,7,false,0,1.72f,1.93f);
        Lamp("Amber glass",LightType.Point,new Vector3(0,1.607f,4.25f),Vector3.forward,new Color(1,.687f,.39f),19,3.98f,true);
        foreach(float z in new[]{1.894f,-3.92f})Lamp("Reading lamp",LightType.Point,new Vector3(-1.945f,1.223f,z),Vector3.right,new Color(1,.743f,.453f),10.4f,3.15f,true,.11f);
        Lamp("Oak bounce",LightType.Rectangle,new Vector3(2.22f,1.98f,-.876f),new Vector3(-1,-.38f,0),honey,8.7f,5,false,0,3.65f,1.8f);
        // Diffuse daylight from the dining area stays visible when the windows leave the frame.
        Lamp("Dining room bounce", LightType.Rectangle, new Vector3(.25f, 2.19f, .97f),
            new Vector3(.16f, -.34f, -1), new Color(1f, .947f, .874f), 43f, 6f, false, 0, 3.25f, 1.68f);
        WingLights();
        return sun;
    }

    static void WingLights()
    {
        var daylight=new Color(1,.933f,.814f);
        var warm=new Color(1,.79f,.563f);
        Lamp("Foundation grille",LightType.Rectangle,new Vector3(17.57f,-.70f,6.74f),
            new Vector3(0,-.14f,-1),daylight,294,6,false,0,.64f,.32f);
        Lamp("Foundation louvers",LightType.Rectangle,new Vector3(18.35f,-.70f,3.88f),
            new Vector3(-1,-.14f,0),daylight,226,6,false,0,.47f,.24f);
        Bulb("Soil bounce",13.5f,-.53f,2,10,6);
        Bulb("Floor bounce",17.57f,-.44f,2,11,4);
        void Window(string name,float x,float y,float z,float w,float h,float nits)
        {
            Lamp(name,LightType.Rectangle,new Vector3(x,y,z),new Vector3(.06f,-.24f,z>0?-1:1),
                daylight,nits,5.6f,false,0,w,h);
        }
        void Bulb(string name,float x,float y,float z,float cd,float range)
        {
            Lamp(name,LightType.Point,new Vector3(x,y,z),Vector3.forward,warm,cd,range,false,.16f);
        }
        Window("Breakfast",5,1.58f,6.68f,2.37f,1.51f,106);
        Window("Sink",8.72f,1.83f,6.68f,1.48f,1.16f,136);
        Window("Holly",12.37f,1.91f,-2.81f,1.18f,1.12f,144);
        Window("Junior",16.32f,1.91f,-2.81f,1.22f,1.12f,138);
        foreach(float x in new[]{11.99f,15.31f})Window("Bedroom",x,1.54f,6.71f,.58f,1.9f,114);
        foreach(float x in new[]{12.367f,14.933f})Bulb("Bedside",x,1.28f,6.547f,7.6f,2.42f);
        // Broad indirect light from the walls opposite the windows.
        void Bounce(string name,float x,float z,float nits) =>
            Lamp(name,LightType.Rectangle,new Vector3(x,2.52f,z),new Vector3(0,-1,-.28f),
                daylight,nits,3.8f,false,0,2.44f,1.66f);
        Bounce("Nursery bounce",11.92f,-.79f,20);
        Bounce("Junior bounce",16.4f,-.56f,29);
        Bounce("Bedroom bounce",13.47f,4.43f,13);
        Bounce("Garage bounce",6.4f,-2.61f,19);
        Bulb("Den",3.616f,1.27f,6.244f,7.9f,2.55f);
        Bulb("Kitchen",9.15f,2.48f,4.52f,46,3.98f);
        foreach(float x in new[]{5.36f,9.84f,14.32f})Bulb("Hall",x,2.61f,1.84f,28,3.78f);
        Bulb("Vanity",17.43f,2.17f,5.24f,44,3.4f);
        Bulb("Bath transom",17.8f,2.38f,6.55f,22,2.75f);
        Bulb("Closet",17.23f,2.41f,3.68f,21,2.49f);
        Bulb("Utility",17.04f,2.42f,1.84f,48,3.54f);
        Lamp("Utility bounce",LightType.Rectangle,new Vector3(17.39f,1.98f,1.82f),
            new Vector3(0,-1,.10f),daylight,63,2.35f,false,0,1.21f,.95f);
        foreach(float x in new[]{4.56f,5.91f,7.12f})Bulb("Laundry",x,2.56f,.26f,36,5.15f);
    }

    static Volume Grade()
    {
        var vol=new GameObject("Albuquerque / Dusk",typeof(Volume)).GetComponent<Volume>();
        vol.isGlobal=true;vol.priority=70;
        const string profilePath="Assets/HDRPDefaultResources/Evening.asset";
        var p=Asset<VolumeProfile>(profilePath);
        if(!p){p=ScriptableObject.CreateInstance<VolumeProfile>();AssetDatabase.CreateAsset(p,profilePath);}
        T Part<T>()where T:VolumeComponent
        {
            if(p.TryGet<T>(out var x))return x;
            x=p.Add<T>();x.name=typeof(T).Name;AssetDatabase.AddObjectToAsset(x,p);return x;
        }
        Part<VisualEnvironment>().skyType.Override((int)SkyType.Gradient);
        var sky=Part<GradientSky>();
        sky.top.Override(new Color(.21f,.425f,.847f));
        sky.middle.Override(new Color(.624f,.793f,.975f));
        sky.bottom.Override(new Color(.288f,.213f,.174f));
        sky.exposure.Override(6.23f);
        var indirect=Part<IndirectLightingController>();
        indirect.indirectDiffuseLightingMultiplier.Override(.066f);
        indirect.reflectionLightingMultiplier.Override(.066f);
        var exposure=Part<Exposure>();
        exposure.mode.Override(ExposureMode.Fixed);exposure.fixedExposure.Override(4.36f);
        Part<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var occlusion=Part<ScreenSpaceAmbientOcclusion>();
        occlusion.intensity.Override(1.47f);
        occlusion.radius.Override(.65f);occlusion.directLightingStrength.Override(.71f);
        occlusion.temporalAccumulation.Override(true);
        var shadows=Part<HDShadowSettings>();
        shadows.maxShadowDistance.Override(23);shadows.cascadeShadowSplitCount.Override(2);
        var contacts=Part<ContactShadows>();
        contacts.enable.Override(true);contacts.length.Override(.113f);
        Part<ScreenSpaceReflection>().enabled.Override(true);
        Part<GlobalIllumination>().enable.Override(true);
        var bloom=Part<Bloom>();bloom.intensity.Override(.162f);bloom.threshold.Override(.92f);bloom.scatter.Override(.752f);
        var ca=Part<ColorAdjustments>();ca.saturation.Override(-6);ca.contrast.Override(5);
        var vig=Part<Vignette>();vig.intensity.Override(.233f);vig.smoothness.Override(.49f);
        var grain=Part<FilmGrain>();grain.intensity.Override(.112f);
        foreach(var v in p.components)EditorUtility.SetDirty(v);
        EditorUtility.SetDirty(p);
        vol.sharedProfile=p;return vol;
    }

    [MenuItem("ABQ/Recreate test room")]
    public static void Compose()
    {
        Production.Setup();
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        if(!AssetDatabase.IsValidFolder("Assets/Materials"))AssetDatabase.CreateFolder("Assets","Materials");
        Architecture();
        var hero=Walter();
        var rig=new GameObject("Shoulder camera",typeof(Camera),typeof(AudioListener));
        rig.tag="MainCamera";
        // Cover both ends of the street and its scenery from the full chase-camera range.
        var cam=rig.GetComponent<Camera>();cam.fieldOfView=61;cam.nearClipPlane=.042f;cam.farClipPlane=150;
        rig.transform.SetPositionAndRotation(new Vector3(2.29f,1.725f,-3.76f),Quaternion.Euler(9,-28,0));
        var additional=rig.AddComponent<HDAdditionalCameraData>();
        additional.antialiasing=HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
        additional.volumeLayerMask=1;
        var walk=hero.AddComponent<Walk>();
        walk.view=cam;walk.menu=rig.AddComponent<PauseMenu>();walk.menu.player=hero.transform;
        walk.sound=rig.AddComponent<RoomSound>();walk.sound.player=hero.transform;
        walk.sun=Lights();walk.lighting=Grade();
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene,Production.MainScene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Production.MainScene,true)};
        AssetDatabase.SaveAssets();
    }
    public static void Ship(){Compose();Production.Build();}
}
