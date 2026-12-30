using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    // One world-space batch per damaged vehicle, awake only for live particles.
    internal sealed class CrashDebris : System.IDisposable
    {
        const int Capacity=72;
        struct Piece
        {
            internal Vector3 position,velocity;
            internal float age,lifetime,radius,angle,twirl,floor;
            internal Color tint;
            internal bool hot;
        }

        readonly Piece[] pieces=new Piece[Capacity];
        readonly List<Vector3> vertices=new(Capacity*4);
        readonly List<Color> colors=new(Capacity*4);
        readonly List<Vector4> uv=new(Capacity*4);
        readonly System.Random random=new();
        readonly Mesh mesh;
        readonly MeshRenderer display;
        readonly Transform view;
        int count;
        Vector3 origin;
        float nextSparks,nextChips;

        internal CrashDebris(Transform camera=null)
        {
            view=camera?camera:Camera.main?.transform;
            var root=new GameObject("Vehicle impact fragments",typeof(MeshFilter),typeof(MeshRenderer));
            mesh=new Mesh {name="Metal sparks and paint chips"};
            mesh.MarkDynamic();
            root.GetComponent<MeshFilter>().sharedMesh=mesh;
            display=root.GetComponent<MeshRenderer>();
            display.sharedMaterial=Resources.Load<Material>("ABQ/ShotFxShared");
            display.shadowCastingMode=ShadowCastingMode.Off;
            display.receiveShadows=false;
            display.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            display.enabled=false;
        }

        // ShotFx styles 3 and 2. Tangential motion heats the metal, while
        // normal closing speed controls how many solid fragments break loose.
        internal static Vector2 Strength(float closing,float scrape)
        {
            float spark=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2,18,scrape));
            float chip=Mathf.SmoothStep(0,1,Mathf.InverseLerp(5,18,closing));
            return new Vector2(spark,chip);
        }

        float Roll(float a,float b)=>Mathf.Lerp(a,b,(float)random.NextDouble());

        internal void Emit(Vector3 point,Vector3 outward,Vector3 velocity,float closing,float scrape)
        {
            if(!display || outward.sqrMagnitude<.01f || count==Capacity)return;
            var strength=Strength(closing,scrape);
            float now=Time.time;
            int hot=now<nextSparks?0:Mathf.RoundToInt(17*strength.x);
            int cold=now<nextChips?0:Mathf.RoundToInt(11*strength.y);
            if(hot+cold==0)return;
            if(hot>0)nextSparks=now+.068f;
            if(cold>0)nextChips=now+.21f;
            if(count==0)
            {
                origin=point;
                display.transform.position=origin;
            }

            var normal=outward.normalized;
            var motion=Vector3.ProjectOnPlane(velocity,normal);
            var side=Vector3.Cross(normal,Mathf.Abs(normal.y)>.9f?Vector3.right:Vector3.up).normalized;
            var direction=motion.sqrMagnitude>.04f?motion.normalized:side;
            float ground=Street.BodyHeight(point)-origin.y+.008f;
            // Keep the slow fragments in the wake of a sliding vehicle.
            // A frontal hit sprays chips sideways along the struck surface.
            for(int i=0;i<hot+cold && count<Capacity;i++)
            {
                bool spark=i>=cold;
                ref var p=ref pieces[count++];
                p.hot=spark;
                p.position=point-origin-normal*.014f+side*Roll(-.06f,.06f);
                p.floor=ground;
                p.position.y=Mathf.Max(p.floor,p.position.y);
                p.age=0;
                p.angle=Roll(0,6.283f);
                p.twirl=Roll(-17,17);
                float carry=Mathf.Min(scrape,32f)*Roll(.09f,spark?.47f:.28f);
                p.velocity=direction*carry-normal*Roll(.16f,1.3f)+
                    side*(spark?Roll(-.9f,.9f):Roll(-5f,5f)*(.45f+.55f*strength.y))+
                    Vector3.up*Roll(-1.6f,spark?2.45f:3.2f);
                p.radius=spark?Roll(.006f,.013f):Roll(.016f,.047f);
                p.lifetime=spark?Roll(.12f,.37f):Roll(.65f,1.55f);
                float value=Roll(.036f,.19f);
                p.tint=spark?new Color(1f,Roll(.39f,.79f),.10f,1f):new Color(value,value*.95f,value*.92f,1);
            }
        }

        internal void Advance(float dt)
        {
            if(count==0 || dt<=0)return;
            vertices.Clear();colors.Clear();uv.Clear();
            var facing=view?view.rotation:Quaternion.identity;
            var forward=facing*Vector3.forward;
            var right=facing*Vector3.right;
            float drag=Mathf.Exp(-dt*2.35f);
            for(int i=count-1;i>=0;i--)
            {
                ref var p=ref pieces[i];
                p.age+=dt;
                if(p.age>=p.lifetime){p=pieces[--count];continue;}
                if(p.hot)p.velocity*=drag;
                p.velocity.y-=9.81f*dt;
                p.position+=p.velocity*dt;
                p.angle+=p.twirl*dt;
                if(p.position.y<p.floor)
                {
                    p.position.y=p.floor;
                    p.velocity.y=p.velocity.y<-.75f?-p.velocity.y*.38f:0;
                    p.velocity*=p.velocity.y>0?.72f:Mathf.Exp(-dt*14);
                    if(p.velocity.y==0)p.twirl=0;
                }
                float t=p.age/p.lifetime;
                Vector3 x,y;
                Color tint=p.tint;
                if(p.hot)
                {
                    var path=Vector3.ProjectOnPlane(p.velocity,forward);
                    var axis=path.sqrMagnitude>.01f?path.normalized:right;
                    float length=Mathf.Clamp(path.magnitude*.012f,p.radius,.16f);
                    x=axis*length;
                    y=Vector3.Cross(forward,axis)*p.radius;
                    tint.g*=1-t;
                    tint.b*=1-t;
                }
                else
                {
                    x=facing*new Vector3(Mathf.Cos(p.angle),Mathf.Sin(p.angle),0)*p.radius;
                    y=Vector3.Cross(forward,x)*(.43f+.28f*Mathf.Sin(2*p.angle));
                }
                vertices.Add(p.position-x-y);vertices.Add(p.position+x-y);
                vertices.Add(p.position+x+y);vertices.Add(p.position-x+y);
                for(int j=0;j<4;j++)
                {
                    colors.Add(tint);
                    uv.Add(new Vector4(j==1 || j==2?1:-1,j>=2?1:-1,p.hot?3:2,t));
                }
            }
            display.enabled=count>0;
            if(count==0)return;
            BillboardBatch.Upload(mesh,vertices,colors);
            mesh.SetUVs(0,uv);
        }

        public void Dispose()
        {
            if(display)Object.Destroy(display.gameObject);
            if(mesh)Object.Destroy(mesh);
        }
    }
}

