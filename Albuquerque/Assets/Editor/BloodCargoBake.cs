using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public static class BloodCargoBake
    {
        const string Art="Assets/Art/BloodCargo/Tools/", Prefabs="Assets/Resources/BloodCargo/";
        static Material Surface(string name, string rgb,float gloss,float metal=0,Material sample=null)
        {
            string path=Art+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat)
            {
                mat=new Material(Shader.Find("HDRP/Lit"));
                AssetDatabase.CreateAsset(mat,path);
            }
            if(sample)mat.CopyPropertiesFromMaterial(sample);
            if(!ColorUtility.TryParseHtmlString("#"+rgb,out var c))throw new ArgumentException(name);
            mat.SetColor("_BaseColor",c);
            mat.SetFloat("_Metallic",metal);
            mat.SetFloat("_Smoothness",gloss);
            mat.SetFloat("_SmoothnessRemapMax",gloss);
            if(name=="Ash")mat.SetTexture("_BaseColorMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"Ash.png"));
            if(name.StartsWith("BC_",StringComparison.Ordinal))mat.SetFloat("_DoubleSidedEnable",1);
            HDMaterial.ValidateMaterial(mat);
            EditorUtility.SetDirty(mat);
            return mat;
        }
        internal static Dictionary<string,Material> GuardMaterials()
        {
            var dict=new Dictionary<string,Material>();
            foreach(string k in new[]{"Boots","Denim","Details","Eye","Fade","Fibers","Henley","Skin"})
            {
                var m=AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/NpcCharacters/Male/Baked/Materials/NPM_"+k+".mat");
                if(!m)throw new InvalidOperationException("Missing custodian material "+k);
                dict.Add("NPM_"+k,m);
            }
            dict["NPM_Skin"]=Surface("GuardSkin","EBCCB4",.57f,0,dict["NPM_Skin"]);
            dict["NPM_Henley"]=Surface("GuardHenley","9F5243",.39f,0,dict["NPM_Henley"]);
            dict["BC_Cloth"]=Surface("BC_Cloth","D59583",.22f,0,dict["NPM_Henley"]);
            dict["BC_Cloth"].SetFloat("_NormalScale",1.05f);
            dict["BC_Brass"]=Surface("BC_Brass","CA8742",.66f,.93f);
            dict["BC_Onyx"]=Surface("BC_Onyx","252824",.68f,.65f);
            dict["BC_Ink"]=Surface("BC_Ink","28312E",.29f);
            dict["BC_Brow"]=Surface("BC_Brow","090503",.08f);
            dict["BC_Beard"]=Surface("BC_Beard","201710",.26f);
            dict["BC_Bristle"]=Surface("BC_Bristle","39271B",.30f);
            return dict;
        }

        public static void Locations()
        {
            SportsBake.Run();
            SalvageBake.Run();
            Debug.Log("ABQ BLOOD LOCATIONS PASS");
        }

        public static void Run()
        {
            var map=new Dictionary<string,Material>();
            void Register(string k,string rgb,float smooth,float metal=0)=>map[k]=Surface(k,rgb,smooth,metal);
            Register("Ash","FFFFFF",.54f);Register("Grip","272421",.21f);Register("Seam","473B34",.29f);
            Register("Oxide","A12E1A",.39f);Register("Ink","412A16",.42f);
            Register("Nickel","ACB2B3",.56f,.82f);Register("Forge","48494B",.44f,.83f);Register("Ferrule","BA7F39",.62f,.81f);
            foreach(string name in new[]{"Club","ClubIron","Mallet"})
            {
                var go=UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Art+name+".fbx"));
                try
                {
                    go.name=name;
                    var r=go.GetComponentInChildren<MeshRenderer>();
                    r.sharedMaterials=r.sharedMaterials.Select(m=>map[m.name]).ToArray();
                    var bounds=r.bounds;
                    Debug.Log("ABQ TOOL "+name+" "+bounds.ToString("F4"));
                    if(name!="Mallet" && (Mathf.Abs(bounds.max.y-.722f)>.005f||Mathf.Abs(bounds.min.y+.112f)>.005f))
                        throw new InvalidOperationException("Grip / contact mismatch "+bounds);
                    PrefabUtility.SaveAsPrefabAsset(go,Prefabs+name+".prefab");
                }
                finally{UnityEngine.Object.DestroyImmediate(go);}
            }
            NpcAppearanceBake.BakeCustodian();
            AssetDatabase.SaveAssets();
            Debug.Log("ABQ BLOOD TOOLS PASS");
        }
    }
}
