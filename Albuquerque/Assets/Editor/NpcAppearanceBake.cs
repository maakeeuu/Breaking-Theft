using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ABQ;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

// Only writes the NPC-specific asset folders and the two new Resources prefabs.
// Existing story materials, project settings, scene and player prefab are untouched.
public static class NpcAppearanceBake
{
    const string Root="Assets/Art/NpcCharacters/";
    const string Prefabs="Assets/Interface/Resources/NM/";
    static readonly string[] Required={
        "WW_Hips","WW_Spine","WW_Chest","WW_Neck","WW_Head",
        "WW_ThighL","WW_KneeL","WW_FootL","WW_ArmL","WW_ElbowL","WW_HandL",
        "WW_ThighR","WW_KneeR","WW_FootR","WW_ArmR","WW_ElbowR","WW_HandR"
    };

    [Serializable] sealed class Catalog {public Entry[] materials;}
    [Serializable] sealed class Entry
    {
        public string name,color,texture,normal,mask;
        public float smoothness=.35f,metallic,normalScale=1f,cutoff=.4f;
        public bool alphaClip,doubleSided;
    }

    static void Require(bool ok,string message)
    {
        if(!ok)throw new InvalidDataException("ABQ NPC bake: "+message);
    }

    [MenuItem("ABQ/Characters/Bake both NPC appearances")]
    public static void BakeAll()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Bake("Male","NPCMale","NPM_");
        Bake("Female","NPCFemale","NPF_");
        AssetDatabase.SaveAssets();
        Debug.Log("ABQ NPC BAKE PASS male + female");
    }

    // Technical candidate is deliberately NOT under Resources. It cannot
    // become a selectable appearance in a player before artist acceptance.
    public static void BakeMalePreflight()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Bake("_PreflightMale","NPCMale","NPM_",Root+"_PreflightMale/Baked/NPCMale.preflight.prefab");
        Debug.Log("ABQ NPC PREFLIGHT MALE PASS");
    }

    [MenuItem("ABQ/Characters/Bake Blood Cargo enforcer")]
    public static void BakeCustodian() => Bake("Custodian","Custodian","NPM_",Prefabs+"Custodian.prefab");


    public static void BakeFemalePreflight()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Bake("_PreflightFemale","NPCFemale","NPF_",Root+"_PreflightFemale/Baked/NPCFemale.preflight.prefab");
        Debug.Log("ABQ NPC PREFLIGHT FEMALE PASS");
    }

    static string SafeMap(string folder,string relative)
    {
        Require(!string.IsNullOrWhiteSpace(relative) && !Path.IsPathRooted(relative) &&
            !relative.Contains("..") && !relative.Contains(':'),"unsafe material path");
        return folder+relative.Replace('\\','/');
    }

    static void MakeFolder(string path)
    {
        path=path.TrimEnd('/');
        if(AssetDatabase.IsValidFolder(path))return;
        int split=path.LastIndexOf('/');
        Require(split>0,"invalid new folder "+path);
        string parent=path.Substring(0,split);
        MakeFolder(parent);AssetDatabase.CreateFolder(parent,path.Substring(split+1));
    }

    static Texture2D TextureMap(string folder,string relative,bool normal,bool color,bool cutout=false,float cutoff=.4f)
    {
        if(string.IsNullOrEmpty(relative))return null;
        string path=SafeMap(folder,relative);
        var importer=AssetImporter.GetAtPath(path) as TextureImporter;
        Require(importer!=null,"missing texture "+path);
        importer.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
        importer.sRGBTexture=color && !normal;importer.mipmapEnabled=true;
        importer.textureCompression=TextureImporterCompression.CompressedHQ;
        importer.anisoLevel=4;
        importer.alphaSource=TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency=cutout && color;
        importer.mipMapsPreserveCoverage=cutout;
        if(cutout)importer.alphaTestReferenceValue=Mathf.Clamp(cutoff,.05f,.95f);
        importer.SaveAndReimport();
        var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Require(tex,"texture did not import: "+path);
        if(NpcAppearanceTextureImporter.TryCutoff(path,out float authoredCutoff))
        {
            // Re-read the completed import. OnPreprocessTexture callbacks can
            // override the values just requested by SaveAndReimport above.
            importer=(TextureImporter)AssetImporter.GetAtPath(path);
            var desktop=importer.GetPlatformTextureSettings("Standalone");
            Require(cutout && color && !normal && Mathf.Abs(cutoff-authoredCutoff)<.001f &&
                importer.DoesSourceTextureHaveAlpha() && importer.alphaSource==TextureImporterAlphaSource.FromInput &&
                importer.alphaIsTransparency && importer.mipmapEnabled && importer.mipMapsPreserveCoverage &&
                Mathf.Abs(importer.alphaTestReferenceValue-cutoff)<.001f && desktop.overridden &&
                desktop.format==TextureImporterFormat.RGBA32 && tex.format==TextureFormat.RGBA32,
                "authored cutout channel was not preserved: "+path);
        }
        return tex;
    }

    // The artist's brow underlay is deliberately soft opacity (multiplied
    // by .32 for Blender blending). It shares the final Follicles atlas with
    // lashes and geometric brow fibres, but its max alpha is only 79/255:
    // HDRP's required .42 clip threshold erases the entire underlay.
    // Generate a local cutout counterpart of that one quadrant, including
    // its original padding. All RGB and the other three tiles remain exact;
    // the signed source PNG, FBX, material catalog and native Blender stay.
    static Texture2D BaseTexture(string folder,Entry entry,float cutoff)
    {
        var original=TextureMap(folder,entry.texture,false,true,entry.alphaClip,cutoff);
        if(folder!=Root+"Female/" || entry.name!="NPF_Follicles")return original;
        Require(entry.alphaClip && Mathf.Abs(cutoff-.42f)<.001f && entry.texture=="Textures/NPF_Follicles_Base.png",
            "female follicle atlas layout/threshold changed; rebake the brow coverage mapping explicitly");
        const string relative="Baked/Textures/NPF_Follicles_BrowCoverage_Base.png";
        var decoded=new Texture2D(2,2,TextureFormat.RGBA32,false);
        try
        {
            Require(ImageConversion.LoadImage(decoded,File.ReadAllBytes(SafeMap(folder,entry.texture)),false) &&
                decoded.width==512 && decoded.height==512 && (decoded.format==TextureFormat.RGBA32 || decoded.format==TextureFormat.ARGB32),
                "unexpected authored follicle atlas format or dimensions");
            var pixels=decoded.GetPixels32();
            int maximum=0,visible=0;
            // Source PNG upper-left tile = Unity Texture2D lower-origin rows 256..511.
            // Undo only the original .32 alpha attenuation for a binary clip;
            // preserve every zero value and the lash/fibre/blank tiles.
            for(int y=256;y<512;y++)for(int x=0;x<256;x++)
            {
                int i=y*512+x;var pixel=pixels[i];
                maximum=Mathf.Max(maximum,pixel.a);
                pixel.a=(byte)Mathf.Min(255,(pixel.a*25+4)/8);
                if(pixel.a>=cutoff*255f)visible++;
                pixels[i]=pixel;
            }
            Require(maximum==79 && visible>4700 && visible<5300,"unexpected source brow opacity/coverage; do not overwrite new authoring");
            decoded.SetPixels32(pixels);decoded.Apply(false,false);
            byte[] png=ImageConversion.EncodeToPNG(decoded);
            Require(png!=null && png.Length>0,"could not encode derived brow atlas");
            MakeFolder(folder+"Baked/Textures");
            string path=SafeMap(folder,relative);
            if(!File.Exists(path) || !File.ReadAllBytes(path).SequenceEqual(png))File.WriteAllBytes(path,png);
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            Debug.Log($"ABQ NPC BROW CUTOUT sourceMax={maximum} tileVisible={visible}/65536 gain=25/8");
            return TextureMap(folder,relative,false,true,true,cutoff);
        }
        finally{Object.DestroyImmediate(decoded);}
    }

    // Blender's male catalog omitted its per-material normal strength. Restore
    // the measured authoring values without modifying original signed maps or
    // changing any other game material. Female authored strengths are explicit.
    static float AuthoredNormalScale(Entry entry)=>entry.name switch
    {
        "NPM_Boots" or "NPM_Denim" or "NPM_Eye" or "NPM_Fade" or "NPM_Fibers" or "NPM_Henley" => .75f,
        "NPM_Skin" => .60f,
        _ => entry.normalScale>0?entry.normalScale:1f
    };

    static Dictionary<string,Material> Materials(string folder,string prefix)
    {
        var path=folder+"Materials.json";
        Require(File.Exists(path),"missing authored catalog "+path);
        var entries=JsonUtility.FromJson<Catalog>(File.ReadAllText(path))?.materials;
        Require(entries!=null && entries.Length>0,"empty material catalog "+path);
        var dict=new Dictionary<string,Material>(StringComparer.Ordinal);
        var shader=Shader.Find("HDRP/Lit");Require(shader,"HDRP/Lit unavailable");
        MakeFolder(folder+"Baked/Materials");
        foreach(var entry in entries)
        {
            Require(entry!=null && !string.IsNullOrEmpty(entry.name) && entry.name.StartsWith(prefix,StringComparison.Ordinal) &&
                entry.name.IndexOfAny(Path.GetInvalidFileNameChars())<0 && !dict.ContainsKey(entry.name),
                "missing, duplicate or unscoped material "+entry?.name);
            string matPath=folder+"Baked/Materials/"+entry.name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            bool fresh=!mat;
            if(fresh)mat=new Material(shader);
            mat.shader=shader;mat.name=entry.name;mat.enableInstancing=true;
            Color tint=Color.white;
            if(!string.IsNullOrEmpty(entry.color))Require(ColorUtility.TryParseHtmlString(entry.color,out tint),"invalid tint "+entry.name);
            float cutoff=entry.cutoff>.01f?Mathf.Clamp(entry.cutoff,.05f,.95f):.4f;
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Metallic",Mathf.Clamp01(entry.metallic));mat.SetFloat("_Smoothness",Mathf.Clamp01(entry.smoothness));
            mat.SetFloat("_NormalScale",AuthoredNormalScale(entry));
            mat.SetFloat("_SmoothnessRemapMin",0);mat.SetFloat("_SmoothnessRemapMax",1);
            mat.SetFloat("_MetallicRemapMin",0);mat.SetFloat("_MetallicRemapMax",1);
            mat.SetFloat("_AORemapMin",0);mat.SetFloat("_AORemapMax",1);
            mat.SetFloat("_SurfaceType",0);mat.SetFloat("_BlendMode",0);
            mat.SetFloat("_AlphaCutoffEnable",entry.alphaClip?1:0);
            mat.SetFloat("_AlphaCutoff",cutoff);mat.SetFloat("_AlphaCutoffShadow",cutoff);
            mat.SetFloat("_DoubleSidedEnable",entry.alphaClip || entry.doubleSided?1:0);
            mat.SetFloat("_ZWrite",1);mat.renderQueue=entry.alphaClip?(int)RenderQueue.AlphaTest:(int)RenderQueue.Geometry;
            mat.SetTexture("_BaseColorMap",BaseTexture(folder,entry,cutoff));
            mat.SetTexture("_NormalMap",TextureMap(folder,entry.normal,true,false));
            mat.SetTexture("_MaskMap",TextureMap(folder,entry.mask,false,false));
            // Blender groom uses IOR 1.5 and a specular IOR level near .18.
            // F0=.04*(2*.18)=.0144 in linear light rather than the standard
            // Lit dielectric .04. Color properties are authored in sRGB.
            // The whole atlas shares one measured mean; its roughness and
            // microsurface maps are still those supplied by the artist.
            bool authoredGroom=entry.name=="NPF_GroomAtlas";
            mat.SetFloat("_MaterialID",(float)(authoredGroom?MaterialId.LitSpecular:MaterialId.LitStandard));
            if(authoredGroom)
            {
                mat.SetColor("_SpecularColor",new Color(.0144f,.0144f,.0144f,1f).gamma);
                mat.SetFloat("_EnergyConservingSpecularColor",1);
            }
            HDMaterial.ValidateMaterial(mat);
            if(authoredGroom)Require(mat.IsKeywordEnabled("_MATERIAL_FEATURE_SPECULAR_COLOR"),"groom specular workflow inactive");
            if(fresh)AssetDatabase.CreateAsset(mat,matPath);else EditorUtility.SetDirty(mat);
            dict.Add(entry.name,mat);
        }
        return dict;
    }

    static Bounds BoundsOf(Vector3[] vertices,Matrix4x4 transform)
    {
        var result=new Bounds();bool any=false;
        foreach(var vertex in vertices)
        {
            var p=transform.MultiplyPoint3x4(vertex);
            if(!any){result=new Bounds(p,Vector3.zero);any=true;}else result.Encapsulate(p);
        }
        return result;
    }

    static void DiagnoseImportedMesh(GameObject model,SkinnedMeshRenderer skin,Mesh baked)
    {
        var localToModel=model.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix;
        var unscaledToModel=model.transform.worldToLocalMatrix*Matrix4x4.TRS(skin.transform.position,skin.transform.rotation,Vector3.one);
        var withScale=new Mesh();
        try
        {
            skin.BakeMesh(withScale,true);
            Debug.Log($"ABQ NPC IMPORT DEBUG {skin.name} localScale={skin.transform.localScale:F4} lossy={skin.transform.lossyScale:F4} root={skin.rootBone.name} rootLossy={skin.rootBone.lossyScale:F4} rawLocal={skin.sharedMesh.bounds} rawWorld={BoundsOf(skin.sharedMesh.vertices,localToModel)} bakedFalseLocal={baked.bounds} bakedFalseWorld={BoundsOf(baked.vertices,localToModel)} bakedTrueLocal={withScale.bounds} bakedTrueWorldNoScale={BoundsOf(withScale.vertices,unscaledToModel)}");
        }
        finally{Object.DestroyImmediate(withScale);}
    }

    static bool Finite(Vector3 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z);
    static bool Footwear(string name)=>name.IndexOf("shoe",StringComparison.OrdinalIgnoreCase)>=0 ||
        name.IndexOf("boot",StringComparison.OrdinalIgnoreCase)>=0 || name.IndexOf("footwear",StringComparison.OrdinalIgnoreCase)>=0;

    static NpcFootContact ShoeContact(List<Vector3> shoes,Vector3 ankle,string label)
    {
        var foot=shoes.Where(p=>Mathf.Sign(p.x)==Mathf.Sign(ankle.x)).ToArray();
        Require(foot.Length>12,"could not resolve "+label+" shoe mesh");
        float low=foot.Min(p=>p.y);
        var contact=new NpcFootContact{
            sole=ankle.y-low,front=foot.Max(p=>p.z)-ankle.z,back=foot.Min(p=>p.z)-ankle.z
        };
        Require(contact.Valid && low>-.045f && low<.045f,$"{label} shoe not grounded, contact {contact.sole:F3}/{contact.front:F3}/{contact.back:F3}, low {low:F3}");
        return contact;
    }

    static void Bake(string variant,string name,string prefix,string output=null)
    {
        string folder=Root+variant+"/", fbxPath=folder+name+".fbx";
        var importer=AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        Require(importer!=null,"missing original FBX "+fbxPath);
        importer.animationType=ModelImporterAnimationType.Generic;
        importer.importAnimation=false;importer.optimizeGameObjects=false;
        importer.importBlendShapes=true;importer.importCameras=false;importer.importLights=false;
        importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
        importer.materialLocation=ModelImporterMaterialLocation.InPrefab;
        importer.globalScale=1f;importer.useFileUnits=true;importer.useFileScale=true;importer.bakeAxisConversion=false;
        importer.meshCompression=ModelImporterMeshCompression.Off;
        importer.importNormals=ModelImporterNormals.Import;importer.importTangents=ModelImporterTangents.CalculateMikk;
        importer.isReadable=true;importer.maxBonesPerVertex=4;
        importer.SaveAndReimport();
        var materials=Materials(folder,prefix);
        var asset=AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);Require(asset,"model did not import "+fbxPath);
        var model=(GameObject)PrefabUtility.InstantiatePrefab(asset);
        Require(model,"could not instantiate "+name);
        try
        {
            PrefabUtility.UnpackPrefabInstance(model,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction);
            model.name=name;model.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);
            model.transform.localScale=Vector3.one;
            var joints=new Dictionary<string,Transform>(StringComparer.Ordinal);
            foreach(var node in model.GetComponentsInChildren<Transform>(true))
            {
                node.gameObject.layer=8;
                if(!node.name.StartsWith("WW_",StringComparison.Ordinal))continue;
                Require(joints.TryAdd(node.name,node),"duplicate bone "+node.name);
            }
            foreach(string bone in Required)
            {
                Require(joints.ContainsKey(bone),"missing anatomical bone "+bone);
                Require((joints[bone].lossyScale-Vector3.one).sqrMagnitude<.0004f,
                    "non-unit imported joint scale on "+name+" / "+bone+"; export with FBX_SCALE_ALL");
            }
            // No imported Animator may take ownership from the explicit
            // procedural NPC pose rig. The rest bones and all shapes stay.
            foreach(var animator in model.GetComponentsInChildren<Animator>(true))Object.DestroyImmediate(animator);
            foreach(var animation in model.GetComponentsInChildren<Animation>(true))Object.DestroyImmediate(animation);
            foreach(string side in new[]{"L","R"})
            {
                Require(joints["WW_Knee"+side].IsChildOf(joints["WW_Thigh"+side]) &&
                    joints["WW_Foot"+side].IsChildOf(joints["WW_Knee"+side]) &&
                    joints["WW_Elbow"+side].IsChildOf(joints["WW_Arm"+side]) &&
                    joints["WW_Hand"+side].IsChildOf(joints["WW_Elbow"+side]),"bone hierarchy "+side);
            }
            var skins=model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Require(skins.Length>=4,"model requires modular skinned head, body, clothes, shoes");
            Require(model.GetComponentsInChildren<Canvas>(true).Length==0 && model.GetComponentsInChildren<Camera>(true).Length==0 &&
                model.GetComponentsInChildren<Light>(true).Length==0 && model.GetComponentsInChildren<Collider>(true).Length==0,
                "unexpected camera/light/UI/physics embedded in actor FBX");
            var shoes=new List<Vector3>();
            var min=new Vector3(float.MaxValue,float.MaxValue,float.MaxValue);
            var max=-min;
            int vertices=0,triangles=0,weighted=0,covered=0,blinkTargets=0;
            foreach(var skin in skins)
            {
                var mesh=skin.sharedMesh;Require(mesh,"missing skinned mesh "+skin.name);
                // FBX importers can initialize morph channels to nonzero.
                // The authored neutral bind pose, not a fully blinking/smiling
                // or body-fit shape, defines runtime standing dimensions.
                for(int shape=0;shape<mesh.blendShapeCount;shape++)
                {
                    skin.SetBlendShapeWeight(shape,0f);
                    Require(Mathf.Abs(skin.GetBlendShapeWeight(shape))<.001f,"non-neutral shape default "+skin.name);
                }
                bool concealed=skin.name.IndexOf("_CoveredBy",StringComparison.OrdinalIgnoreCase)>=0;
                if(!skin.rootBone)skin.rootBone=joints["WW_Hips"];
                Require((skin.transform.lossyScale-Vector3.one).sqrMagnitude<.0004f &&
                    (skin.rootBone.lossyScale-Vector3.one).sqrMagnitude<.0004f,
                    "non-unit FBX skin transform on "+skin.name+"; export with FBX_SCALE_ALL");
                Require(skin.rootBone.IsChildOf(model.transform) && skin.bones.Length==mesh.bindposes.Length && skin.bones.Length>0 &&
                    skin.bones.All(b=>b && b.IsChildOf(model.transform)),"unbound or external bones "+skin.name);
                var bindposes=mesh.bindposes;
                for(int joint=0;joint<bindposes.Length;joint++)
                {
                    Matrix4x4 expected=skin.bones[joint].worldToLocalMatrix*skin.transform.localToWorldMatrix;
                    for(int element=0;element<16;element++)
                        Require(float.IsFinite(bindposes[joint][element]) && Mathf.Abs(bindposes[joint][element]-expected[element])<.025f,
                            "FBX rest matrix differs from imported bone on "+skin.name+" / "+skin.bones[joint].name);
                }
                var weights=mesh.boneWeights;Require(weights.Length==mesh.vertexCount,"missing weights "+skin.name);
                bool Influence(float w,int j)=>w>=0 && float.IsFinite(w) && (w==0 || j>=0 && j<skin.bones.Length);
                foreach(var weight in weights)
                {
                    Require(float.IsFinite(weight.weight0+weight.weight1+weight.weight2+weight.weight3) &&
                        Mathf.Abs(weight.weight0+weight.weight1+weight.weight2+weight.weight3-1f)<.015f &&
                        Influence(weight.weight0,weight.boneIndex0) && Influence(weight.weight1,weight.boneIndex1) &&
                        Influence(weight.weight2,weight.boneIndex2) && Influence(weight.weight3,weight.boneIndex3),
                        "unnormalized, invalid or unweighted vertex "+skin.name);
                    weighted++;
                }
                skin.sharedMaterials=skin.sharedMaterials.Select(m=>m && materials.TryGetValue(m.name,out var found)?found:
                    m && m.name.StartsWith("BC_",StringComparison.Ordinal)?m:
                    throw new InvalidDataException("Unmapped authored material on "+skin.name+": "+(m?m.name:"null"))).ToArray();
                var sample=new Mesh();
                try
                {
                    skin.BakeMesh(sample,false);
                    if(output!=null)DiagnoseImportedMesh(model,skin,sample);
                    var toModel=model.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix;
                    Bounds rawBounds=BoundsOf(mesh.vertices,toModel),neutralBounds=BoundsOf(sample.vertices,toModel);
                    Require(Vector3.Distance(rawBounds.center,neutralBounds.center)<.015f &&
                        Vector3.Distance(rawBounds.extents,neutralBounds.extents)<.015f,
                        "neutral baked geometry differs from imported bind vertices on "+skin.name);
                    foreach(var vertex in sample.vertices)
                    {
                        Vector3 p=model.transform.InverseTransformPoint(skin.transform.TransformPoint(vertex));
                        Require(Finite(p),"nonfinite baked position "+skin.name);
                        if(!concealed)
                        {
                            min=Vector3.Min(min,p);max=Vector3.Max(max,p);
                            if(Footwear(skin.name)||Footwear(mesh.name))shoes.Add(p);
                        }
                    }
                }
                finally{Object.DestroyImmediate(sample);}
                vertices+=mesh.vertexCount;
                if(!concealed)for(int b=0;b<mesh.blendShapeCount;b++)
                    if(NpcRigDefinition.BlinkShape(mesh.GetBlendShapeName(b)))blinkTargets++;
                skin.quality=SkinQuality.Bone4;
                for(int s=0;s<mesh.subMeshCount;s++)triangles+=(int)mesh.GetIndexCount(s)/3;
                // Keep the modular hidden skin in the prefab for a future
                // garment system; do not render body triangles under clothes.
                skin.enabled=!concealed;
                if(concealed)covered++;
                skin.updateWhenOffscreen=!concealed;
            }
            foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool attached=false;
                for(var t=renderer.transform;t && t!=model.transform;t=t.parent)
                    if(t.name.StartsWith("WW_",StringComparison.Ordinal)){attached=true;break;}
                Require(attached,"rigid mesh has no anatomical bone parent "+renderer.name);
                renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>m && materials.TryGetValue(m.name,out var found)?found:
                    m && m.name.StartsWith("BC_",StringComparison.Ordinal)?m:
                    throw new InvalidDataException("Unmapped rigid material on "+renderer.name)).ToArray();
            }
            Require(blinkTargets>0,"authored eyelid blend shapes missing from "+name);
            var definition=model.AddComponent<NpcRigDefinition>();
            Vector3 left=model.transform.InverseTransformPoint(joints["WW_FootL"].position);
            Vector3 right=model.transform.InverseTransformPoint(joints["WW_FootR"].position);
            Require(left.x*right.x<0,"feet not separated about the anatomical X axis");
            definition.left=ShoeContact(shoes,left,name+" L");
            definition.right=ShoeContact(shoes,right,name+" R");
            definition.height=max.y;
            Require(definition.Valid && max.y>1.45f && max.y<2.10f && min.y>-.045f &&
                Mathf.Abs(min.x)<.85f && Mathf.Abs(max.x)<.85f,"invalid real imported standing bounds "+min+" / "+max);
            var portrait=AssetDatabase.LoadAssetAtPath<Texture2D>(folder+"Portrait.png");
            if(portrait)definition.portrait=portrait;
            PrefabUtility.SaveAsPrefabAsset(model,output??Prefabs+name+".prefab",out bool ok);
            Require(ok,"failed to save "+name);
            Debug.Log($"ABQ NPC BAKE {name} PASS modules={skins.Length} covered={covered} blinkTargets={blinkTargets} verts={vertices} tris={triangles} weighted={weighted} height={definition.height:F3} bounds={min}/{max} contact-L={definition.left.sole:F3}/{definition.left.front:F3}/{definition.left.back:F3} contact-R={definition.right.sole:F3}/{definition.right.front:F3}/{definition.right.back:F3}");
        }
        finally {Object.DestroyImmediate(model);}
        // Weights were audited in the Editor. GPU baking needs no readable
        // source buffers in the shipping player, so avoid the retained CPU copy.
        importer.isReadable=false;importer.SaveAndReimport();
        AssetDatabase.SaveAssets();
    }
}

// ArtDefaults deliberately uses RGB-only for ordinary world albedo textures.
// These four original cutout atlases and one derived brow map are exact exceptions. Postprocessor
// order matters because a prior SaveAndReimport setting alone is overwritten.
internal sealed class NpcAppearanceTextureImporter:AssetPostprocessor
{
    const string Root="Assets/Art/NpcCharacters/";
    public override int GetPostprocessOrder()=>30;

    internal static bool TryCutoff(string path,out float cutoff)
    {
        cutoff=path switch
        {
            Root+"Male/Textures/NPM_Fade_Base.png" => .28f,
            Root+"Male/Textures/NPM_Fibers_Base.png" => .28f,
            Root+"Female/Textures/NPF_Follicles_Base.png" => .42f,
            Root+"Female/Baked/Textures/NPF_Follicles_BrowCoverage_Base.png" => .42f,
            Root+"Female/Textures/NPF_GroomAtlas_Base.png" => .34f,
            _ => -1f
        };
        return cutoff>=0f;
    }

    void OnPreprocessTexture()
    {
        if(!TryCutoff(assetPath,out float cutoff))return;
        var tex=(TextureImporter)assetImporter;
        tex.alphaSource=TextureImporterAlphaSource.FromInput;
        tex.alphaIsTransparency=true;
        tex.mipmapEnabled=true;
        tex.mipMapsPreserveCoverage=true;
        tex.alphaTestReferenceValue=cutoff;
        // Preserve the actual authored cutout mask, including small eyelash
        // fibres, across Windows D3D11/12. The largest source is 2048px.
        var desktop=tex.GetPlatformTextureSettings("Standalone");
        desktop.name="Standalone";desktop.overridden=true;
        desktop.maxTextureSize=2048;desktop.format=TextureImporterFormat.RGBA32;
        desktop.textureCompression=TextureImporterCompression.Uncompressed;
        tex.SetPlatformTextureSettings(desktop);
    }
}
