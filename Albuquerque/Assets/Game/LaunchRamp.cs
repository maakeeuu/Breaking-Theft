using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Eastbound shoulder on the collector; the main road stays open both ways.
    // The deck, pedestrian collider and wheel contacts share the same 0.5 m spans.
    internal sealed class LaunchRamp : System.IDisposable
    {
        const float Start=Street.LaunchStart,End=Street.LaunchEnd,Z=Street.LaunchZ,Half=Street.LaunchHalfWidth,Step=.5f,Base=-.04f;
        const float North=Z+Half,South=Z-Half;
        readonly List<Mesh> meshes=new();
        readonly List<Material> finishes=new();
        internal readonly MeshCollider Deck;

        // Ease the entry over 10 m, then hold a constant 34% grade until takeoff.
        static float Rise(float run)=>run<10 ? .017f*run*run : .34f*(run-5);
        internal static bool Surface(Vector3 p,out float height,out Vector3 uphill)
        {
            if(!Street.IsRamp(p)){height=0;uphill=Vector3.zero;return false;}
            float run=p.x-Start;
            float a=Mathf.Floor(run/Step)*Step;
            float rise=Rise(a),grade=(Rise(a+Step)-rise)/Step;
            height=Base+rise+(run-a)*grade;
            uphill=new Vector3(grade,0,0);
            return true;
        }

        // Only traffic approaching the vertical faces from below can strike
        // them. The ramp itself supports the wheels, including the exit lip.
        internal static bool ApproachingWall(Vector3 from,Vector3 to)
        {
            if(from.x>End && to.x<from.x && from.y<Base+Rise(End-Start)-.18f)return true;
            if(Mathf.Abs(from.z-Z)<=Half || Mathf.Abs(to.z-Z)>=Mathf.Abs(from.z-Z))return false;
            return from.y+.18f<Base+Rise(Mathf.Clamp(from.x-Start,0,End-Start));
        }

        sealed class Panels
        {
            readonly List<Vector3> v=new();
            readonly List<Vector2> uv=new();
            readonly List<int> indices=new();

            internal void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int i=v.Count;
                v.Add(a);v.Add(b);v.Add(c);v.Add(d);
                float across=(b-a).magnitude,along=(d-a).magnitude;
                uv.Add(Vector2.zero);uv.Add(new Vector2(0,across));
                uv.Add(new Vector2(along,across));uv.Add(new Vector2(along,0));
                indices.Add(i);indices.Add(i+1);indices.Add(i+2);
                indices.Add(i);indices.Add(i+2);indices.Add(i+3);
            }

            internal Mesh Mesh(string name)
            {
                Mesh m=new(){name=name};
                m.SetVertices(v);m.SetUVs(0,uv);m.SetTriangles(indices,0);
                m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();
                return m;
            }
        }

        internal LaunchRamp(Transform parent)
        {
            var steel=new Panels();var yellow=new Panels();var black=new Panels();
            Vector3 At(float x,float z,float lift=0)
            {
                var p=new Vector3(x,0,z);
                if(!Surface(p,out float y,out _))y=Street.Height(p);
                p.y=y+lift;
                return p;
            }
            void Band(Panels target,float x,float end,float z,float width,float lift)=>
                target.Quad(At(x,z,lift),At(x,z+width,lift),At(end,z+width,lift),At(end,z,lift));

            for(float x=Start;x<End;x+=Step)
            {
                float b=x+Step;
                Band(steel,x,b,South,North-South,0);
                steel.Quad(new Vector3(x,-.1f,North),new Vector3(b,-.1f,North),At(b,North),At(x,North));
                steel.Quad(new Vector3(b,-.1f,South),new Vector3(x,-.1f,South),At(x,South),At(b,South));
                // Inlaid expansion joints and alternating edge paint.
                if((x-Start)%2==0)Band(black,x,x+.045f,South,North-South,.009f);
                var edge=(x-Start)%1==0?yellow:black;
                Band(edge,x,b,South,.25f,.015f);
                Band(edge,x,b,North-.25f,.25f,.015f);
                Band(yellow,x,b,South+.32f,.06f,.012f);
                Band(yellow,x,b,North-.38f,.06f,.012f);
            }
            steel.Quad(new Vector3(End,-.1f,South),At(End,South),At(End,North),new Vector3(End,-.1f,North));
            // Uprights, diagonal braces and a hazard stripe beneath the lip.
            for(int side=-1;side<=1;side+=2)
            {
                float z=Z+side*Half;
                void Web(Panels group,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
                {
                    Vector3 offset=Vector3.forward*(side*.015f);
                    if(side>0)group.Quad(a+offset,b+offset,c+offset,d+offset);
                    else group.Quad(d+offset,c+offset,b+offset,a+offset);
                }
                for(float x=Start+4;x<End;x+=2)
                {
                    var a=new Vector3(x,0,z);var b=new Vector3(x+.12f,0,z);
                    Web(black,a,b,At(x+.12f,z,-.11f),At(x,z,-.11f));
                    Web(black,b,b+Vector3.right*.16f,At(x+2,z,-.11f),At(x+1.84f,z,-.11f));
                    Web(yellow,At(x,z,-.11f),At(x+2,z,-.11f),At(x+2,z),At(x,z));
                }
            }
            for(int i=0;i<12;i++)
            {
                float z=South+.45f*i;
                var top=new Vector3(End+.012f,Base+Rise(End-Start),z);
                (i%2==0?yellow:black).Quad(top-Vector3.up*.32f,top,top+Vector3.forward*.45f,top+new Vector3(0,-.32f,.45f));
            }
            // Guide the right-hand lane onto the shoulder. Each chevron sits
            // on a flat span or a constant grade, never through the entry arc.
            foreach(float offset in new[]{-83f,-63f,-43f,-28f,-17f,-9f,-4f,10f,13f,16f})
            {
                float x=Start+offset;
                float z=Mathf.Lerp(Z+2.1f,Z,Mathf.InverseLerp(-83,-17,offset));
                Vector3 V(float dx,float dz)=>At(x+dx,z+dz,.023f);
                yellow.Quad(V(0,-1.55f),V(1.3f,0),V(1.83f,0),V(.53f,-1.55f));
                yellow.Quad(V(1.3f,0),V(0,1.55f),V(.53f,1.55f),V(1.83f,0));
            }

            var template=GameObject.Find("Street__FtCement").GetComponent<Renderer>().sharedMaterial;
            GameObject Build(string name,Panels panels,Color tint,float metallic)
            {
                var obj=new GameObject(name);obj.transform.SetParent(parent,false);
                var mesh=panels.Mesh(name);meshes.Add(mesh);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var mat=new Material(template){name=name};
                mat.SetColor("_BaseColor",tint);
                mat.SetFloat("_Metallic",metallic);
                mat.SetFloat("_Smoothness",.34f);
                finishes.Add(mat);
                obj.AddComponent<MeshRenderer>().sharedMaterial=mat;
                return obj;
            }
            var deck=Build("Launch ramp deck",steel,new Color(.28f,.33f,.37f),.58f);
            Deck=deck.AddComponent<MeshCollider>();
            Deck.sharedMesh=meshes[0];
            Build("Launch ramp safety yellow",yellow,new Color(1.6f,.68f,.012f),0);
            Build("Launch ramp joints",black,new Color(.045f,.055f,.07f),.25f);
        }

        public void Dispose()
        {
            foreach(var m in meshes)Object.Destroy(m);
            foreach(var mat in finishes)Object.Destroy(mat);
        }
    }
}
