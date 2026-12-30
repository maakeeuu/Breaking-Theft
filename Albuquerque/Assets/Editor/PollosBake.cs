using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

// Editor only. Named Blender authormeshes -> bounded material/room batches; no runtime
// import, physics fabrication, texture creation, or dependency on authoring FBXs in Resources.
public static partial class PollosBake
{
    const string Src="Assets/Art/LosPollos/", Gen=Src+"Baked/", Prefab="Assets/Resources/Landmarks/LosPollos.prefab";
    [Serializable] sealed class Catalog { public Entry[] materials; }
    [Serializable] sealed class Entry {
        public string name,baseColor="#FFFFFF",baseMap,normalMap,maskMap,surface,emissionColor="#000000";
        public float smoothness=.38f,metallic,normalScale=1,alpha=1,alphaCutoff=.45f,tileX=1,tileY=1,emissionIntensity;
        public bool doubleSided;
    }
    static void Check(bool q,string s){if(!q)throw new InvalidDataException("Los Pollos: "+s);}
    static void Folder(string s){s=s.TrimEnd('/'); if(AssetDatabase.IsValidFolder(s))return; var p=s[..s.LastIndexOf('/')]; Folder(p);AssetDatabase.CreateFolder(p,Path.GetFileName(s));}
    static Transform Child(Transform p,string name){var g=new GameObject(name).transform;g.SetParent(p,false);return g;}
    static Transform Mark(Transform p,string name,Vector3 position){var t=Child(p,name);t.localPosition=position;return t;}
    static string Safe(string id)=>new string(id.Select(c=>(char.IsLetterOrDigit(c)||c=='_'||c=='-')?c:'_').ToArray());
    static Color ColorOf(string hex){Check(ColorUtility.TryParseHtmlString(hex,out Color c),"invalid colour "+hex);return c;}
    static Dictionary<string,Material> LoadMaterials(){
        var result=new Dictionary<string,Material>(StringComparer.Ordinal);
        var shader=Shader.Find("HDRP/Lit");Check(shader,"HDRP/Lit unavailable"); 
        foreach(var file in Directory.GetFiles(Src,"*.materials.json").OrderBy(x=>x)){
            var entries=JsonUtility.FromJson<Catalog>(File.ReadAllText(file));
            Check(entries!=null&&entries.materials!=null,"missing materials in "+file);
            foreach(var e in entries.materials){
                Check(!string.IsNullOrEmpty(e.name)&&Safe(e.name)==e.name,"invalid material "+e.name);
                Check(!result.ContainsKey(e.name),"duplicate material "+e.name);
                var path=Gen+"Materials/"+e.name+".mat";
                var m=AssetDatabase.LoadAssetAtPath<Material>(path);bool fresh=!m;
                if(fresh)m=new Material(shader);m.name=e.name;m.shader=shader;m.enableInstancing=true;
                var col=ColorOf(e.baseColor);bool glass=e.surface=="glass"||e.surface=="transparent"; bool cut=e.surface=="cutout";col.a=e.alpha>0?e.alpha:glass?.19f:1f;
                m.SetColor("_BaseColor",col);m.SetFloat("_Metallic",e.metallic);m.SetFloat("_Smoothness",e.smoothness);
                m.SetFloat("_SurfaceType",glass?1:0);m.SetFloat("_BlendMode",0);m.SetFloat("_DoubleSidedEnable",glass||cut||e.doubleSided?1:0);
                m.SetFloat("_AlphaCutoffEnable",cut?1:0); m.SetFloat("_AlphaCutoff",e.alphaCutoff);
                m.SetFloat("_NormalScale",e.normalScale>0?e.normalScale:1f);m.SetFloat("_RefractionModel",0);m.SetFloat("_ZWrite",glass?0:1);m.SetFloat("_TransparentZWrite",0);
                m.renderQueue=glass?(int)RenderQueue.Transparent:cut?(int)RenderQueue.AlphaTest:(int)RenderQueue.Geometry;
                Texture2D baseTex=null;
                foreach(var (key,rel) in new[]{("_BaseColorMap",e.baseMap),("_NormalMap",e.normalMap),("_MaskMap",e.maskMap)}){
                    Texture2D tex=null;
                    if(!string.IsNullOrEmpty(rel)){
                        var a=Src+rel.Replace('\\','/');Check(!rel.Contains("..")&&File.Exists(a),"missing texture "+a);
                        var imp=AssetImporter.GetAtPath(a) as TextureImporter;
                        if(imp!=null){var type=key=="_NormalMap"?TextureImporterType.NormalMap:TextureImporterType.Default;
                            var srgb=key=="_BaseColorMap";if(imp.textureType!=type||imp.sRGBTexture!=srgb){imp.textureType=type;imp.sRGBTexture=srgb;imp.SaveAndReimport();}}
                        tex=AssetDatabase.LoadAssetAtPath<Texture2D>(a);Check(tex,"invalid texture "+a);}
                    m.SetTexture(key,tex);if(key=="_BaseColorMap")baseTex=tex;}
                m.SetTextureScale("_BaseColorMap",new Vector2(e.tileX==0?1:e.tileX,e.tileY==0?1:e.tileY));
                Color ec=ColorOf(string.IsNullOrEmpty(e.emissionColor)?"#000000":e.emissionColor);
                // Local display luminance targets are in the scale of this
                // game's fixed exposure, not replacement sign art or materials.
                float luminous=e.emissionIntensity;
                if(e.name=="LP_EXT_RedTube")luminous=12.0f;
                else if(e.name=="LP_EXT_BlueTube")luminous=9.0f;
                else if(e.name=="LP_EXT_PrintSignFace")luminous=1.65f;
                else if(e.name.StartsWith("LP_EXT_PrintPylon",StringComparison.Ordinal))luminous=1.32f;
                else if(e.name=="LPD_Menu")luminous=.72f;
                else if(e.name=="LPK_Light")luminous=2.2f;
                m.SetColor("_EmissiveColor",ec*luminous);m.SetColor("_EmissiveColorLDR",ec);
                m.SetFloat("_UseEmissiveIntensity",0);m.SetTexture("_EmissiveColorMap",luminous>0?baseTex:null);
                HDMaterial.ValidateMaterial(m);if(fresh)AssetDatabase.CreateAsset(m,path);else EditorUtility.SetDirty(m);
                result.Add(e.name,m);
            }
        } return result;
    }
    // Three independently exported control points give a tested metre scale and
    // eliminate the historic left/right inversion, including reflections in normals/tangents.
    static Matrix4x4 Correction(Transform[] nodes){
        Vector3 Pos(string prefix)=>nodes.Single(n=>n.name.StartsWith(prefix,StringComparison.Ordinal)).position;
        var o=Pos("LP_ORIGIN_");var x=Pos("LP_RIGHT_")-o;var z=Pos("LP_IN_")-o;
        Check(x.magnitude>.005f&&z.magnitude>.005f&&Mathf.Abs(x.magnitude/z.magnitude-1)<.01f
              &&Mathf.Abs(Vector3.Dot(x.normalized,z.normalized))<.005f,"inconsistent FBX anchors");
        var y=Vector3.Cross(z,x).normalized*x.magnitude;if(y.y<0)y=-y;
        Check(y.normalized.y>.99f,"wrong FBX up axis"); Matrix4x4 m=Matrix4x4.identity;
        m.SetColumn(0,x);m.SetColumn(1,y);m.SetColumn(2,z);m.SetColumn(3,new Vector4(o.x,o.y,o.z,1));return m.inverse;
    }
    static MeshRenderer View(Transform parent,string name,Geometry geo,Material mat){
        var t=Child(parent,name);var f=t.gameObject.AddComponent<MeshFilter>();f.sharedMesh=geo.Save(name);
        var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=mat;r.lightProbeUsage=LightProbeUsage.BlendProbes;
        r.shadowCastingMode=mat.GetFloat("_SurfaceType")>.5f?ShadowCastingMode.Off:ShadowCastingMode.On;return r;
    }
    static BoxCollider Query(BoxCollider b,string id){
        var t=Child(b.transform,"SHOT_"+id);t.gameObject.layer=ABQ.Revolver.TargetLayer;
        var q=t.gameObject.AddComponent<BoxCollider>();q.center=b.center;q.size=b.size;q.excludeLayers=~0;return q;
    }
    sealed class Rig{public Transform pivot;public Vector3 tip,axis;public float width;public readonly List<Vector3> corners=new();}
    static bool Prefix(string n,string p)=>n.StartsWith(p,StringComparison.Ordinal);
    static string Id(string n,int p)=>n.Substring(p);
}
