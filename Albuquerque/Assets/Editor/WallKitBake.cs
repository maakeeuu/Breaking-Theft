using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public static class WallKitBake
    {
        const string Art="Assets/Art/BloodCargo/WallKit/";
        const string Prefabs="Assets/Resources/BloodCargo/";
        static Material Material(string name,string rgb,float smooth,float metal=0)
        {
            var path=Art+name+".mat";
            var mat=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(!mat){mat=new Material(Shader.Find("HDRP/Lit"));mat.name=name;AssetDatabase.CreateAsset(mat,path);}
            if(!ColorUtility.TryParseHtmlString("#"+rgb,out var c))throw new InvalidDataException(name);
            mat.SetColor("_BaseColor",c);mat.SetFloat("_Smoothness",smooth);mat.SetFloat("_Metallic",metal);
            mat.SetFloat("_SmoothnessRemapMax",smooth);mat.enableInstancing=true;
            if(name=="WK_Lamp")mat.SetColor("_EmissiveColor",c.linear*68f);
            if(name=="WK_Wood" || metal>.1f)
            {
                string surface=name=="WK_Wood"?"Fabric":"Metal";
                mat.SetTexture("_NormalMap",AssetDatabase.LoadAssetAtPath<Texture2D>(
                    $"Assets/Art/JesseHouse/Textures/JHT_{surface}_Normal.png"));
                mat.SetFloat("_NormalScale",name=="WK_Wood"?.16f:.32f);
            }
            HDMaterial.ValidateMaterial(mat);EditorUtility.SetDirty(mat);return mat;
        }
        [MenuItem("ABQ/Blood Cargo/Bake Wall Kit")]
        public static void Run()
        {
            var path=Art+"WallKit.fbx";
            var importer=AssetImporter.GetAtPath(path) as ModelImporter;
            if(!importer)throw new FileNotFoundException("Missing Blender WallKit",path);
            importer.globalScale=1f;importer.useFileUnits=true;importer.useFileScale=true;
            importer.importNormals=ModelImporterNormals.Import;
            importer.importTangents=ModelImporterTangents.CalculateMikk;
            importer.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation=ModelImporterMaterialLocation.InPrefab;importer.SaveAndReimport();
            var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);if(!asset)throw new InvalidDataException(path);
            var root=new GameObject("WallKit");
            try
            {
                UnityEngine.Object.Instantiate(asset,root.transform,false);
                var mats=new[]
                {
                    Material("WK_PanelPaint","394747",.45f,.29f),Material("WK_PanelEdge","596060",.45f,.65f),
                    Material("WK_ToolSteel","CFD2CC",.69f,.79f),Material("WK_ToolDark","373D3F",.54f,.65f),
                    Material("WK_Brass","CD933F",.64f,.72f),Material("WK_Wood","AD8053",.22f),
                    Material("WK_Rubber","171919",.26f),Material("WK_Red","A52B1B",.61f,.12f),
                    Material("WK_Blue","2B5061",.52f,.19f),Material("WK_Orange","E88428",.47f),
                    Material("WK_Label","E5D9B3",.2f),Material("WK_Lamp","FAFFE9",.77f)
                };
                var lookup=mats.ToDictionary(m=>m.name,StringComparer.Ordinal);
                var renderer=root.GetComponentsInChildren<MeshRenderer>(true).Single();
                renderer.sharedMaterials=renderer.sharedMaterials.Select(m=>lookup[m.name]).ToArray();
                var bounds=renderer.bounds;
                if(Mathf.Abs(bounds.min.y+.94f)>.01f || Mathf.Abs(bounds.max.y-1.266f)>.01f ||
                   Mathf.Abs(bounds.min.z+.44f)>.01f || Mathf.Abs(bounds.max.x-1.93f)>.01f)
                    throw new InvalidDataException("Workbench axes or scale: "+bounds.ToString("F4"));
                var lod=root.AddComponent<LODGroup>();
                lod.SetLODs(new[]{new LOD(.07f,new Renderer[]{renderer})});
                lod.RecalculateBounds();
                var fixture=new GameObject("Bench strip");
                fixture.transform.SetParent(root.transform,false);
                fixture.transform.localPosition=new Vector3(-.375f,1.143f,-.127f);
                fixture.transform.localRotation=Quaternion.LookRotation(new Vector3(.22f,-1,.21f));
                var light=fixture.AddComponent<Light>();
                light.type=LightType.Spot;
                if(!fixture.TryGetComponent<HDAdditionalLightData>(out var hd))
                    hd=fixture.AddComponent<HDAdditionalLightData>();
                hd.EnableShadows(true);
                hd.SetShadowResolutionOverride(true);
                hd.SetShadowResolution(512);
                hd.fadeDistance=38;
                hd.shadowFadeDistance=19;
                light.spotAngle=132;
                light.innerSpotAngle=94;
                light.shapeRadius=.21f;
                light.range=2.65f;
                light.lightUnit=LightUnit.Candela;
                light.intensity=205;
                light.color=new Color(1,.933f,.827f);
                PrefabUtility.SaveAsPrefabAsset(root,Prefabs+"WallKit.prefab",out bool ok);if(!ok)throw new IOException("Could not save WallKit.prefab");
                AssetDatabase.SaveAssets();
                Debug.Log($"ABQ WALLKIT BAKE PASS bounds={bounds:F3} materials={mats.Length}");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}
        }
    }
}
