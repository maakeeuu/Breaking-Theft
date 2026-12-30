using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Bounded world-space soft billboards and real contact patches, with the
    // existing HDRP dust/road-rubber shaders. Cold tyre emits no smoke.
    internal sealed class DucatiBurnoutFx
    {
        const int Capacity=192;
        readonly GameObject root;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Material material;
        readonly TireTracks tracks=new(.081f);
        readonly Puff[] puffs=new Puff[Capacity];
        readonly List<Vector3> vertices=new(Capacity*4);
        readonly List<Color> colors=new(Capacity*4);
        readonly List<Vector2> uv=new(Capacity*4);
        readonly List<int> indices=new(Capacity*6);
        readonly System.Random random=new(48712);
        Transform view;
        int count;
        float budget;
        bool disposed;
        struct Puff{internal Vector3 point,velocity;internal float size,age,life,angle,alpha;}
        internal int SmokeCount=>count;
        internal int MarkCount=>tracks.BikeMarks;
        float Roll(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());
        internal DucatiBurnoutFx()
        {
            root=new GameObject("Ducati rear tyre smoke",typeof(MeshFilter),typeof(MeshRenderer));
            mesh=new Mesh{name="Ducati burnout smoke"};mesh.MarkDynamic();root.GetComponent<MeshFilter>().sharedMesh=mesh;
            renderer=root.GetComponent<MeshRenderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
            renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            var shader=Resources.Load<Shader>("ABQ/DucatiTyreSmoke");
            if(shader)material=new Material(shader){name="White rear tyre smoke"};
            renderer.sharedMaterial=material;renderer.enabled=false;
        }
        internal void Update(Vector3 point,Vector3 forward,float smoke,float strength,bool grounded,float dt)
        {
            if(disposed||!root||!mesh||!renderer||dt<=0)return;dt=Mathf.Min(dt,.1f);
            for(int i=count-1;i>=0;i--)
            {
                ref Puff p=ref puffs[i];p.age+=dt;
                if(p.age>=p.life){p=puffs[--count];continue;}
                p.velocity*=Mathf.Exp(-dt*.62f);p.velocity+=DynamicEnvironment.WindVector*(dt*.13f);
                float swirl=p.age*2.8f+p.angle;
                p.velocity+=new Vector3(Mathf.Sin(swirl),.12f,Mathf.Cos(swirl))*dt*.21f;
                p.velocity.y+=dt*.32f;p.point+=p.velocity*dt;p.angle+=dt*.7f;
            }
            if(grounded&&smoke>0)
            {
                budget+=dt*smoke*(19f+48f*smoke);
                var right=Vector3.Cross(Vector3.up,forward);
                while(budget>=1&&count<Capacity)
                {
                    budget-=1;float size=Roll(.22f,.40f)*Mathf.Lerp(.72f,1.25f,smoke);
                    puffs[count++]=new Puff{point=point+Vector3.up*Roll(.11f,.22f)-forward*Roll(.015f,.19f)+right*Roll(-.075f,.075f),
                        velocity=-forward*Roll(.42f,1.15f)+Vector3.up*Roll(.65f,1.24f)+right*Roll(-.33f,.33f),
                        size=size,life=Roll(2.4f,3.8f),alpha=Roll(.16f,.32f)*Mathf.Lerp(.65f,1f,smoke),angle=Roll(-3.14f,3.14f)};
                }
                if(count==Capacity)budget=Mathf.Repeat(budget,1f);
            }
            else budget=0;
            tracks.AdvanceBikeBurnout(point,forward,strength,grounded,dt);
            Draw();
        }
        void Draw()
        {
            if(disposed||!root||!renderer||!mesh)return;
            if(count==0||!material){renderer.enabled=false;return;}
            if(!view)
            {
                var walk=Object.FindAnyObjectByType<Walk>();
                if(walk&&walk.view)view=walk.view.transform;
                else if(Camera.main)view=Camera.main.transform;
            }
            if(!view){renderer.enabled=false;return;}
            vertices.Clear();colors.Clear();uv.Clear();indices.Clear();
            for(int i=0;i<count;i++)
            {
                var p=puffs[i];float t=Mathf.Clamp01(p.age/p.life);
                float radius=p.size*Mathf.Lerp(.60f,1.90f,Mathf.Sqrt(t));
                float alpha=p.alpha*Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,.085f,p.age))*(1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.30f,1,t)));
                float c=Mathf.Cos(p.angle),s=Mathf.Sin(p.angle);
                var x=(view.right*c+view.up*s)*radius;var y=(view.up*c-view.right*s)*radius;
                int at=vertices.Count;vertices.Add(p.point-x-y);vertices.Add(p.point-x+y);vertices.Add(p.point+x+y);vertices.Add(p.point+x-y);
                var colour=new Color(.92f,.925f,.94f,alpha);for(int j=0;j<4;j++)colors.Add(colour);
                uv.Add(new(0,0));uv.Add(new(0,1));uv.Add(new(1,1));uv.Add(new(1,0));
                indices.Add(at);indices.Add(at+1);indices.Add(at+2);indices.Add(at);indices.Add(at+2);indices.Add(at+3);
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0,true);renderer.enabled=true;
        }
        internal void Dispose(){if(disposed)return;disposed=true;tracks.Dispose();if(material)Object.Destroy(material);if(mesh)Object.Destroy(mesh);if(root)Object.Destroy(root);}
    }
}
