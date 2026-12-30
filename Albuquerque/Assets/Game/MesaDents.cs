using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Private cosmetic mesh copies. Never modify archive geometry, glass, wheels,
    // chassis colliders or the cabin. The driver's door keeps its own pivot.
    internal sealed class MesaDents : System.IDisposable
    {
        // The pickup splits its trim into dozens of small meshes. Budget vertices,
        // not renderer order, so the hood stripes and tailgate are not discarded.
        const int MaxPartVertices=24576, MaxTotalVertices=65536;
        readonly List<Panel> panels=new();
        readonly PaintScrape.Finishes finishes=new();
        int registeredVertices;
        internal int AlteredParts { get; private set; }
        internal int ScratchTriangles { get { int total=0; foreach(var p in panels)total+=p.Scuffs?.TriangleCount??0; return total; } }
        internal int RegisteredParts=>panels.Count;
        internal int RegisteredVertices=>registeredVertices;

        sealed class Panel
        {
            internal MeshFilter Filter;
            internal Mesh Original, Copy;
            internal bool Painted;
            internal PaintScrape Scuffs;
            internal Vector3[] Rest, Positions, BaseNormals, Normals;
            internal Vector4[] BaseTangents, Tangents;
        }

        internal static bool Exterior(string section,string finish)=>
            (section=="Body" || section=="Door") &&
            finish is ("Pearl" or "Edge" or "Pale" or "Sill" or "Trim" or "Seal" or
                "Black" or "Gap" or "Alloy" or "Chrome" or "Steel" or "Plate" or "Print" or
                "Logo" or "RoadPaint" or "Red" or "Stop" or "SignalL" or "SignalR" or "Reverse" or
                "Beam" or "GlassRib" or "Reflect");

        internal void Register(MeshRenderer renderer,string section,string finish)
        {
            if(!Exterior(section,finish))return;
            var filter=renderer.GetComponent<MeshFilter>();
            var mesh=filter.sharedMesh;
            if(!mesh || !mesh.isReadable || mesh.vertexCount>MaxPartVertices ||
                registeredVertices+mesh.vertexCount>MaxTotalVertices)return;
            registeredVertices+=mesh.vertexCount;
            panels.Add(new Panel{Filter=filter,Original=mesh,Painted=finish is "Pearl" or "Edge" or "RoadPaint" or "Red" or "Sill" or "Trim" or "Pale" or "Steel" or "Chrome"});
        }

        // A struck assembly may take faces out of an already dented panel. Keep one owner of
        // the live mesh so the next cosmetic dent cannot silently put the missing faces back.
        internal bool Owns(MeshFilter filter,Mesh live)
        {
            foreach(var p in panels)if(p.Filter==filter)return live && live==p.Copy;
            return false;
        }
        internal bool Adopt(MeshFilter filter,Mesh before,Mesh after)
        {
            foreach(var p in panels)if(p.Filter==filter && before==(p.Copy?p.Copy:p.Original))
            {
                var old=p.Copy;p.Copy=after;p.Filter.sharedMesh=after;
                p.Scuffs?.Refresh();
                if(old)Object.Destroy(old);
                return true;
            }
            return false;
        }

        internal void Stamp(Vector3 worldPoint,Vector3 worldInward,float strength,Vector3 slide,bool scuffOnly)
        {
            float radius=(.52f+.72f*strength)*(1+.56f*slide.magnitude);
            float r2=radius*radius;
            foreach(var p in panels)
            {
                var t=p.Filter.transform;
                var centre=t.InverseTransformPoint(worldPoint);
                // Displace deliberately keeps a soft outer falloff up to 1.6*r.
                // Use the same support radius here, otherwise a separate paint
                // strip can be rejected before its vertices reach Displace.
                if(p.Original.bounds.SqrDistance(centre)>=r2*2.56f)continue;
                var inward=t.InverseTransformDirection(worldInward).normalized;
                var tangent=t.InverseTransformDirection(slide);
                if(!scuffOnly)p.Rest??=p.Original.vertices;
                bool changed=false;
                for(int i=0;!scuffOnly && i<p.Rest.Length;i++)
                {
                    Vector3 rad=p.Rest[i]-centre;
                    if(rad.sqrMagnitude>=r2)continue;
                    float depth=CrashProfile.Displace(rad,inward,strength,tangent,out var gradient);
                    if(depth<.0002f || (p.Positions!=null && (p.Positions[i]-p.Rest[i]).sqrMagnitude>=depth*depth))continue;
                    if(p.Positions==null)
                    {
                        if(!p.Copy)
                        {
                            p.Copy=Object.Instantiate(p.Original);
                            p.Copy.name=p.Original.name+" (dented)";
                        }
                        p.Positions=(Vector3[])p.Rest.Clone();
                        p.BaseNormals=p.Original.normals;
                        p.Normals=(Vector3[])p.BaseNormals.Clone();
                        p.BaseTangents=p.Original.tangents;
                        p.Tangents=(Vector4[])p.BaseTangents.Clone();
                        AlteredParts++;
                    }
                    // Strongest impression wins per vertex; repeated hits cannot
                    // collapse a mesh indefinitely. UVs and hard shading seams stay intact.
                    p.Positions[i]=p.Rest[i]+inward*depth;
                    // J = I + inward*gradient^T. Transform original split normals
                    // by J^-T and tangents by J, without regenerating remote shading.
                    if(p.Normals.Length==p.Rest.Length)
                    {
                        var n=p.BaseNormals[i];
                        p.Normals[i]=(n-gradient*(Vector3.Dot(inward,n)/(1+Vector3.Dot(inward,gradient)))).normalized;
                    }
                    if(p.Tangents.Length==p.Rest.Length)
                    {
                        var original=p.BaseTangents[i];
                        Vector3 meshTangent=original;
                        meshTangent=(meshTangent+inward*Vector3.Dot(gradient,meshTangent)).normalized;
                        p.Tangents[i]=new Vector4(meshTangent.x,meshTangent.y,meshTangent.z,original.w);
                    }
                    changed=true;
                }
                if(changed)
                {
                    p.Copy.vertices=p.Positions;
                    if(p.Normals.Length==p.Rest.Length)p.Copy.normals=p.Normals;
                    if(p.Tangents.Length==p.Rest.Length)p.Copy.tangents=p.Tangents;
                    p.Copy.RecalculateBounds();
                    p.Filter.sharedMesh=p.Copy;
                }
                if(p.Painted && p.Filter.sharedMesh.GetIndexCount(0)>0 &&
                    p.Filter.sharedMesh.bounds.SqrDistance(centre)<.55f)
                {
                    p.Scuffs??=new PaintScrape(p.Filter,finishes);
                    p.Scuffs.Stamp(centre,inward,tangent.normalized,strength,changed);
                }
                else if(changed)p.Scuffs?.Refresh(false);
            }
        }

        // Return every cosmetic panel to the imported mesh. This is deliberately
        // separate from Dispose so a service bay can repair the car in-session.
        internal void Restore()
        {
            foreach(var p in panels)
            {
                p.Scuffs?.Dispose();p.Scuffs=null;
                if(p.Filter)p.Filter.sharedMesh=p.Original;
                if(p.Copy)
                {
                    if(Application.isPlaying)Object.Destroy(p.Copy);
                    else Object.DestroyImmediate(p.Copy);
                }
                p.Copy=null;p.Rest=null;p.Positions=null;p.BaseNormals=null;
                p.Normals=null;p.BaseTangents=null;p.Tangents=null;
            }
            finishes.Dispose();
            AlteredParts=0;
        }

        public void Dispose()
        {
            Restore();
            panels.Clear();
        }
    }
}
