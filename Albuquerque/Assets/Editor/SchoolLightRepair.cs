using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public static class SchoolLightRepair
{
    internal const string RootName="G15 authored practical fixtures";
    [Serializable] sealed class Fixture { public string name,zone;public float[] pos,direction,color;public float cd,range,outer,inner;public bool spot; }
    [Serializable] sealed class Anchor { public string name;public float[] pos; }
    [Serializable] sealed class Manifest { public int schema;public Fixture[] fixtures;public Anchor[] anchors; }
    const string Data="Assets/Editor/SchoolRestoration/G15Lights.json";
    // Game uses a ~1.4 klux sun and fixed EV 4.36 inside the residence;
    // the G15 physical reference uses a very different world/camera. The scale is shared by all authored circuits.
    public const float PhotometryScale=1f/24f;
    static Vector3 V(float[] a)=>new Vector3(a[0],a[1],a[2]);
    static void CheckFit(Matrix4x4 map,List<(Vector3 src,Vector3 dst)> pairs)
    {
        float worst=0;
        foreach(var p in pairs)worst=Mathf.Max(worst,Vector3.Distance(map.MultiplyPoint3x4(p.src),p.dst));
        if(worst>.006f || Mathf.Abs(Mathf.Abs(map.determinant)-1)>.01f)
            throw new InvalidOperationException($"School light fixture reference frame invalid; points={pairs.Count} max error={worst} det={map.determinant}");
        Debug.Log($"SCHOOL G15 LIGHT ALIGNMENT matched={pairs.Count} maxResidualMeters={worst:G5} determinant={map.determinant:G5}");
    }
    static Matrix4x4 Fit(GameObject school,Anchor[] anchors)
    {
        var names=school.GetComponentsInChildren<MeshFilter>(true).GroupBy(t=>t.name).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First().transform);
        var pairs=new List<(Vector3 src,Vector3 dst)>();
        foreach(var a in anchors) if(names.TryGetValue(a.name,out var t)) pairs.Add((V(a.pos),school.transform.InverseTransformPoint(t.position)));
        if(pairs.Count<50)throw new InvalidOperationException("Not enough unique G15 lighting anchors: "+pairs.Count);
        // Least-squares affine fit through independent part origins; solve 4x4 normal equations in double precision.
        var eq=new double[4,7];
        foreach(var pair in pairs){double[] v={pair.src.x,pair.src.y,pair.src.z,1};for(int i=0;i<4;i++){for(int j=0;j<4;j++)eq[i,j]+=v[i]*v[j];for(int c=0;c<3;c++)eq[i,4+c]+=v[i]*pair.dst[c];}}
        for(int i=0;i<4;i++){
            int b=i;for(int j=i+1;j<4;j++)if(Math.Abs(eq[j,i])>Math.Abs(eq[b,i]))b=j;
            if(Math.Abs(eq[b,i])<1e-10)throw new InvalidOperationException("Degenerate G15 anchor set");
            if(b!=i)for(int j=0;j<7;j++){double q=eq[i,j];eq[i,j]=eq[b,j];eq[b,j]=q;}
            double pivot=eq[i,i];for(int j=i;j<7;j++)eq[i,j]/=pivot;
            for(int k=0;k<4;k++)if(k!=i){double s=eq[k,i];for(int j=i;j<7;j++)eq[k,j]-=s*eq[i,j];}
        }
        var m=Matrix4x4.identity;for(int c=0;c<3;c++)for(int j=0;j<4;j++)m[c,j]=(float)eq[j,c+4];CheckFit(m,pairs);return m;
    }
    public static void Bind(GameObject school)
    {
        var plan=JsonUtility.FromJson<Manifest>(File.ReadAllText(Data));
        if(plan.schema!=1||plan.fixtures.Length!=112)throw new InvalidDataException(Data);
        var map=Fit(school,plan.anchors);
        var old=school.transform.Find(RootName);if(old)UnityEngine.Object.DestroyImmediate(old.gameObject);
        var lights=new GameObject(RootName);lights.transform.SetParent(school.transform,false);
        var fixtureSet=lights.AddComponent<SchoolPracticalLights>();
        var circuits=new Dictionary<string,Transform>();
        var array=new List<Light>();
        foreach(var f in plan.fixtures)
        {
            if(!circuits.TryGetValue(f.zone,out var parent)){
                parent=new GameObject(f.zone).transform;parent.SetParent(lights.transform,false);circuits.Add(f.zone,parent);
            }
            var go=new GameObject(f.name.Replace('/','-'));go.transform.SetParent(parent,false);
            go.transform.localPosition=map.MultiplyPoint3x4(V(f.pos));
            Vector3 axis=map.MultiplyVector(V(f.direction)).normalized;
            go.transform.localRotation=Quaternion.LookRotation(axis,Mathf.Abs(axis.y)>.99f?Vector3.right:Vector3.up);
            var lt=go.AddComponent<Light>();lt.type=f.spot?LightType.Spot:LightType.Point;
            if(!go.TryGetComponent<HDAdditionalLightData>(out var hd))hd=go.AddComponent<HDAdditionalLightData>();
            if(f.spot){lt.spotAngle=f.outer;lt.innerSpotAngle=f.inner;}
            lt.lightUnit=LightUnit.Candela;lt.intensity=f.cd*PhotometryScale;lt.range=f.range;
            Color fixtureColor=new(f.color[0],f.color[1],f.color[2]);
            if(f.zone=="Chemistry classroom")
            {
                // In G15 Blender these are broad fluorescent area diffusers. Portable punctual
                // glints do not represent the diffuser; retain material/reflection-probe gloss,
                // not twelve high-luminance point images across the polished cobalt resilient floor.
                // Player A01 measured sage wall 60/71/74 versus reference 120/122/107 sRGB.
                // Adapt only the direct teaching-room fixtures, not the sun, exposure or floor.
                lt.intensity*=6.8f; // A02 4.25x produced 98/101/91; A03 targets the native neutral luminance.
                fixtureColor*=new Color(1f,.946f,.823f,1f);
                hd.affectSpecular=false;
                lt.shapeRadius=.32f;
            }
            lt.color=fixtureColor.gamma;
            lt.shadows=LightShadows.None;lt.renderingLayerMask=1;lt.enabled=false;
            hd.volumetricDimmer=0;hd.affectsVolumetric=false;array.Add(lt);
        }
        fixtureSet.fixtures=array.ToArray();
        Check(school);
    }
    public static void Check(GameObject root)
    {
        var comp=root.GetComponentInChildren<SchoolPracticalLights>(true);
        if(!comp||comp.fixtures==null||comp.fixtures.Length!=112||comp.fixtures.Any(x=>!x||x.lightUnit!=LightUnit.Candela||x.intensity<=0||x.range<=0)||comp.fixtures.Count(x=>x.type==LightType.Spot)!=111)
            throw new InvalidOperationException("Missing/malformed authored school practicals");
    }
}
