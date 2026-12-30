using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

public static class SchoolIntegrationAudit
{
    const string P="Assets/Resources/Landmarks/WalterSchool.prefab";
    public static void Baseline() => Inspect(false);
    public static void Verify() => Inspect(true);
    static void Inspect(bool final)
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(P);
        if(!prefab)throw new InvalidOperationException(P);
        var asset=Object.Instantiate(prefab);
        try
        {
            var art=asset.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.GetComponent<MeshFilter>()?.sharedMesh).ToArray();
            var materials=art.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
            int slots=art.Sum(r=>r.sharedMaterials.Length);
            int missing=art.Sum(r=>r.sharedMaterials.Count(m=>!m || !m.shader || m.shader.name=="Hidden/InternalErrorShader"));
            int missingBehaviors=asset.GetComponentsInChildren<Transform>(true).Sum(n=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(n.gameObject));
            int hdrp=materials.Count(m=>m.shader && m.shader.name=="HDRP/Lit");
            int bc=materials.Count(m=>m.HasProperty("_BaseColorMap") && m.GetTexture("_BaseColorMap"));
            int normal=materials.Count(m=>m.HasProperty("_NormalMap") && m.GetTexture("_NormalMap"));
            int mask=materials.Count(m=>m.HasProperty("_MaskMap") && m.GetTexture("_MaskMap"));
            var b=art[0].bounds; foreach(var s in art)b.Encapsulate(s.bounds);
            long triangles=0;
            foreach(var s in art) { var m=s.GetComponent<MeshFilter>().sharedMesh; for(int i=0;i<m.subMeshCount;i++)triangles+=(long)m.GetIndexCount(i)/3; }
            int colliders=asset.GetComponentsInChildren<Collider>(true).Length;
            int lights=asset.GetComponentsInChildren<Light>(true).Length;
            var native=materials.Count(m=>AssetDatabase.GetAssetPath(m).EndsWith(".mat",StringComparison.OrdinalIgnoreCase));
            Debug.Log($"ABQ SCHOOL SCENE AUDIT final={final} displayMeshes={art.Length} triangles={triangles} materialSlots={slots} uniqueMaterials={materials.Length} nativeMaterials={native} HDRP={hdrp} baseMap={bc} normalMap={normal} maskMap={mask} missingSlots={missing} missingScripts={missingBehaviors} colliders={colliders} lights={lights} extent={b.size:F3} center={b.center:F3}");
            if (final && (art.Length!=1374 || triangles!=5325516 || slots!=4944 || missing!=0 || missingBehaviors!=0 || native!=360 || hdrp!=357 || bc<25 || normal<25 || mask<25 || colliders<30 || lights<1 || b.size.y>.45f*Mathf.Min(b.size.x,b.size.z)))throw new InvalidOperationException("School integration asset audit failed; see preceding counts.");
            if(final)Debug.Log("ABQ SCHOOL EDITOR INTEGRATION AUDIT PASS");
        }
        finally { Object.DestroyImmediate(asset); }
    }
}
