using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // Only the two finite rectangles actually supported by the G15 plinths.
    // City roads, unrelated yards and their analytic terrain are never modified.
    internal static class SchoolGround
    {
        static readonly Rect[] local={Rect.MinMaxRect(-30f,-24f,32f,35f),Rect.MinMaxRect(-36f,-61.8f,43f,-15.8f)};
        static readonly Dictionary<(int,int),List<Collider>> grade=new();
        static bool active;
        static Vector3 Centre=>CityBuildings.SchoolCentre;
        static (int,int) Bin(float x,float z)=>(Mathf.FloorToInt(x/5f),Mathf.FloorToInt(z/5f));
        internal static bool OnLot(Vector3 p)
        {
            p-=Centre;
            foreach(var r in local)if(p.x>=r.xMin && p.x<=r.xMax && p.z>=r.yMin && p.z<=r.yMax)return true;
            return false;
        }
        internal static void Clear(){grade.Clear();active=false;}
        internal static void Register(Transform site)
        {
            Clear();Physics.SyncTransforms();SchoolTreadProfile.Register(site);
            foreach(var c in site.GetComponentsInChildren<Collider>(true))
            {
                if(!c.enabled || c.isTrigger || !c.name.StartsWith("COL_SG_Grade ",StringComparison.Ordinal))continue;
                Add(c);
            }
            active=grade.Count>0;
            if(!active)Debug.LogError("School contact geometry was not baked; leaving desert fallback intact.");
        }
        static void Add(Collider c)
        {
            var b=c.bounds;var lo=Bin(b.min.x-.01f,b.min.z-.01f);var hi=Bin(b.max.x+.01f,b.max.z+.01f);
            for(int x=lo.Item1;x<=hi.Item1;x++)for(int z=lo.Item2;z<=hi.Item2;z++)
            {
                if(!grade.TryGetValue((x,z),out var bucket))grade[(x,z)]=bucket=new List<Collider>(4);
                bucket.Add(c);
            }
        }
        internal static bool NearGrade(Vector3 p)=>active && p.x>=Centre.x-38.2f && p.x<=Centre.x+45.2f &&
            p.z>=Centre.z-64f && p.z<=Centre.z+35.02f;
        internal static bool TryGrade(Vector3 p,out float h)
        {
            h=float.NegativeInfinity;
            if(!NearGrade(p) || !grade.TryGetValue(Bin(p.x,p.z),out var cells))return false;
            p.y=Centre.y+3f;var ray=new Ray(p,Vector3.down);
            // Raycast directly against local tagged pavement, not roofs, loose furniture or cars.
            foreach(var c in cells)
            {
                var b=c.bounds;if(b.max.y<=h || p.x<b.min.x-.001f || p.x>b.max.x+.001f || p.z<b.min.z-.001f || p.z>b.max.z+.001f)continue;
                if(c.Raycast(ray,out var hit,5f) && hit.normal.y>.55f && hit.point.y>h)h=hit.point.y;
            }
            return h>float.NegativeInfinity;
        }
        internal static void Carve(float x0,float x1,float z0,float z1,Action<float,float,float,float> emit,int i=0)
        {
            if(x1<=x0 || z1<=z0)return;
            if(!active || i==local.Length){emit(x0,x1,z0,z1);return;}
            var r=local[i];var o=Centre;
            float l=Mathf.Max(x0,o.x+r.xMin),rgt=Mathf.Min(x1,o.x+r.xMax),n=Mathf.Max(z0,o.z+r.yMin),s=Mathf.Min(z1,o.z+r.yMax);
            if(l>=rgt || n>=s){Carve(x0,x1,z0,z1,emit,i+1);return;}
            Carve(x0,l,z0,z1,emit,i+1);Carve(rgt,x1,z0,z1,emit,i+1);
            Carve(l,rgt,z0,n,emit,i+1);Carve(l,rgt,s,z1,emit,i+1);
        }

        // Register a shallow gravel verge outside raised plinth sides. It follows
        // the actual art at each inner edge; no skirt is placed across the road.
        internal static Mesh AddVerge(Transform site,Material surface)
        {
            if(!active || !surface)return null;
            var corners=new[]{new Vector2(-36,-61.8f),new Vector2(43,-61.8f),new Vector2(43,-15.8f),
                new Vector2(32,-15.8f),new Vector2(32,35),new Vector2(-30,35),new Vector2(-30,-15.8f),new Vector2(-36,-15.8f)};
            int count=corners.Length;var outside=new Vector2[count];const float width=2.1f;
            for(int i=0;i<count;i++)
            {
                var a=(corners[i]-corners[(i+count-1)%count]).normalized;var b=(corners[(i+1)%count]-corners[i]).normalized;
                var na=new Vector2(a.y,-a.x);var nb=new Vector2(b.y,-b.x);
                outside[i]=corners[i]+(na+nb)*width;
                if(corners[i].y>=35)outside[i].y=35;
            }
            var verts=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int>();
            for(int i=0;i<count;i++)
            {
                int j=(i+1)%count;if(corners[i].y>=35 && corners[j].y>=35)continue;
                var edge=corners[j]-corners[i];var inside=new Vector2(-edge.y,edge.x).normalized;
                int steps=Mathf.CeilToInt(edge.magnitude/.65f);int first=verts.Count;
                for(int k=0;k<=steps;k++)
                {
                    float t=(float)k/steps;var a=Vector2.Lerp(corners[i],corners[j],t);var b=Vector2.Lerp(outside[i],outside[j],t);
                    // Probe just inside both endpoints, never alongside another block's raised face.
                    var test=Vector2.Lerp(corners[i],corners[j],Mathf.Clamp(t,.004f,.996f))+inside*.025f;
                    var world=Centre+new Vector3(test.x,0,test.y);
                    if(!TryGrade(world,out float top))top=-.05f;
                    // Minimal underside overlap avoids z-fighting on asphalt and horizontal sand.
                    var v=new Vector3(a.x,Mathf.Max(-.052f,top-.004f)-Centre.y,a.y);
                    var w=new Vector3(b.x,-.053f-Centre.y,b.y);verts.Add(v);verts.Add(w);
                    foreach(var pos in new[]{v,w})uv.Add(new Vector2(pos.x+Centre.x,pos.z+Centre.z)*.53f);
                    if(k>0){int q=first+2*(k-1);ix.Add(q);ix.Add(q+2);ix.Add(q+1);ix.Add(q+1);ix.Add(q+2);ix.Add(q+3);}
                }
            }
            var m=new Mesh{name="School graded gravel shoulder"};m.SetVertices(verts);m.SetUVs(0,uv);m.SetTriangles(ix,0);m.RecalculateNormals();m.RecalculateTangents();
            var go=new GameObject("COL_SG_Grade perimeter transition");go.transform.SetParent(site,false);
            go.AddComponent<MeshFilter>().sharedMesh=m;go.AddComponent<MeshRenderer>().sharedMaterial=surface;
            var col=go.AddComponent<MeshCollider>();col.sharedMesh=m;Physics.SyncTransforms();Add(col);return m;
        }
    }
}
