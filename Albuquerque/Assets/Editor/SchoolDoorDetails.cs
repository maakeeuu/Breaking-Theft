using System;
using UnityEditor;
using UnityEngine;
using System.Linq;
using Object=UnityEngine.Object;

// Correct one small fictional decorative fixture whose existing faceplate
// intrudes into the full symmetric sweep; both its native render mesh and
// collision mesh move together. No wall, room, floor or scene is changed.
public static class SchoolDoorDetails
{
    const string Name="INT.Lobby | entrance mat, gallery seating, plants and faceplates";
    const string Path="Assets/Art/School/SchoolDoubleSwingDetails.asset";
    static readonly Vector3 Centre=new(8.02f,5.47f,-6.375f), Move=new(.52f,0,0);
    static Mesh Shift(Mesh src,Transform meshT,Transform root)
    {
        var m=Object.Instantiate(src);
        var v=m.vertices;
        int moved=0;
        var shift=meshT.InverseTransformVector(root.TransformVector(Move));
        for(int i=0;i<v.Length;i++){
            Vector3 local=root.InverseTransformPoint(meshT.TransformPoint(v[i]))-Centre;
            if(Mathf.Abs(local.x)<.046f && Mathf.Abs(local.y)<.0695f && Mathf.Abs(local.z)<.027f){
                v[i]+=shift;++moved;
            }
        }
        if(moved<6 || moved>v.Length*.4f)throw new InvalidOperationException("School faceplate range mismatch: "+src.name+" "+moved+"/"+v.Length);
        m.vertices=v;m.RecalculateBounds();
        Debug.Log("SCHOOL DOUBLE SWING details: moved "+moved+" vertices of "+src.name);
        return m;
    }
    static Mesh Store(Mesh m,string id)
    {
        m.name=id;
        var old=AssetDatabase.LoadAllAssetsAtPath(Path).OfType<Mesh>().FirstOrDefault(x=>x.name==id);
        if(old){EditorUtility.CopySerialized(m,old);Object.DestroyImmediate(m);EditorUtility.SetDirty(old);return old;}
        if(!AssetDatabase.LoadMainAssetAtPath(Path))AssetDatabase.CreateAsset(m,Path);
        else AssetDatabase.AddObjectToAsset(m,Path);
        return m;
    }
    public static void FixSeminarFaceplate(GameObject school)
    {
        var mf=school.GetComponentsInChildren<MeshFilter>(true).Single(x=>x.name==Name);
        var mc=school.GetComponentsInChildren<MeshCollider>(true).Single(x=>x.name=="COL_SG_Fixed "+Name);
        mf.sharedMesh=Store(Shift(mf.sharedMesh,mf.transform,school.transform),"Seminar faceplate visual");
        var mesh=Store(Shift(mc.sharedMesh,mc.transform,school.transform),"Seminar faceplate contact");
        mc.sharedMesh=null;mc.sharedMesh=mesh;
        // A decorative vertical support occupied a leaf's sweep. Keep its upper
        // attachment, and end it just above the true opening rather than
        // letting a visible post pass through the moving glass.
        Rewrite(school,"ATH.Roof \u00b7 open-web steel joists","Door overhead support",
            q=>q.x>7.865f && q.x<8.135f && q.z>-23.42f && q.z<-23.167f && q.y<.30f,
            q=>new Vector3(q.x,2.64f+(q.y-.2395f),q.z));
        Rewrite(school,"ATH.Athletics forecourt \u00b7 lowest coping and skirting","Door jamb coping",
            q=>q.x>6.455f && q.x<6.545f && q.z>-23.008f && q.z<-22.990f && q.y>.718f && q.y<.738f,
            q=>q+Vector3.left*1.04f);
        Rewrite(school,"EXT.Terrace \u00b7 exposed hardware","Relieved terrace pivot trim",
            q=>q.x>-15.913f && q.x<-15.820f && q.z>-.080f && q.z<-.020f && q.y>4.59f && q.y<6.552f,
            q=>q+Vector3.right*.075f);
        // Original baseboard was uninterrupted across the fictional doorway.
        // Keep its exact cross-section, stop it at each reveal, and retain the
        // original model/material as two pieces. It has no separate collider.
        var cove=school.GetComponentsInChildren<MeshFilter>(true).Single(x=>x.name=="LAB.Rubber_cove_long.02");
        const float left=4.0011f,right=17.6789f,cutL=5.39f,cutR=6.28f;
        var source=cove.sharedMesh;
        var a=ScaleCove(cove,school.transform,left,right,left,cutL);
        var b=ScaleCove(cove,school.transform,left,right,cutR,right);
        var both=new Mesh();both.CombineMeshes(new[]{
            new CombineInstance{mesh=a,transform=Matrix4x4.identity},
            new CombineInstance{mesh=b,transform=Matrix4x4.identity}},true,false);
        if(both.GetIndexCount(0)!=source.GetIndexCount(0)*2)throw new InvalidOperationException("School reveal baseboard topology mismatch");
        cove.sharedMesh=Store(both,"Paired cove reveals");
        Object.DestroyImmediate(a);Object.DestroyImmediate(b);
        AssetDatabase.SaveAssets();
    }
    public static void FitPortalBar(Transform hinge,MeshFilter hardware,string id)
    {
        // The inner bar originally extended nearly to the jamb. Keep its
        // material and attachment geometry; relieve its last few centimetres.
        var t=hardware.transform;var m=Object.Instantiate(hardware.sharedMesh);var v=m.vertices;
        float inner=id=="ENTRY_L"?-1f:1f;int moved=0;
        for(int i=0;i<v.Length;i++){
            Vector3 p=hinge.InverseTransformPoint(t.TransformPoint(v[i]));
            if(p.y<=.975f || p.y>=1.10f || inner*p.x<=.018f || p.z>=.22f)continue;
            p.z+=(.22f-p.z)*.70f;
            v[i]=t.InverseTransformPoint(hinge.TransformPoint(p));moved++;
        }
        if(moved<8)throw new InvalidOperationException("Missing main portal bar end "+id);
        m.vertices=v;m.RecalculateBounds();hardware.sharedMesh=Store(m,"Compact portal bar "+id);
    }
    static Mesh ScaleCove(MeshFilter filter,Transform root,float sourceMin,float sourceMax,float destMin,float destMax)
    {
        var t=filter.transform;
        var source=filter.sharedMesh; var m=Object.Instantiate(source);var v=m.vertices;
        for(int i=0;i<v.Length;i++){
            var local=root.InverseTransformPoint(t.TransformPoint(v[i]));
            float u=(-local.x-sourceMin)/(sourceMax-sourceMin);
            local.x=-Mathf.LerpUnclamped(destMin,destMax,u);
            v[i]=t.InverseTransformPoint(root.TransformPoint(local));
        }
        m.vertices=v;m.RecalculateBounds();
        return m;
    }
    static void Rewrite(GameObject school,string name,string asset,Func<Vector3,bool> select,Func<Vector3,Vector3> edit)
    {
        var f=school.GetComponentsInChildren<MeshFilter>(true).Single(x=>x.name==name);
        var m=Object.Instantiate(f.sharedMesh);var v=m.vertices;int moved=0;
        for(int i=0;i<v.Length;i++){
            var local=school.transform.InverseTransformPoint(f.transform.TransformPoint(v[i]));
            if(!select(local))continue;
            v[i]=f.transform.InverseTransformPoint(school.transform.TransformPoint(edit(local)));++moved;
        }
        if(moved<8 || moved>v.Length/2)throw new InvalidOperationException("School visual seal mismatch "+name+" "+moved+"/"+v.Length);
        m.vertices=v;m.RecalculateBounds();
        f.sharedMesh=Store(m,asset);
        Debug.Log("SCHOOL DOUBLE SWING visual fit "+name+" altered "+moved+" of "+v.Length+" vertices");
    }
}





