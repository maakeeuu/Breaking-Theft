using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class PoolSurface : MonoBehaviour
    {
        static readonly int Tiling=Shader.PropertyToID("_BaseColorMap_ST");
        MeshRenderer water, spray;
        MaterialPropertyBlock properties;
        Material foam;
        Mesh crests;

        const float Surface=-.139f; // yard.py, below the coping so the deck occludes the wake.
        const int Segments=74;
        struct Pulse
        {
            public Vector3 origin, lateral, forward;
            public float age, duration, width, reach, phase, burst;
        }
        struct Droplet
        {
            public Vector3 origin, velocity;
            public float life, age, size;
        }
        readonly Pulse[] rings=new Pulse[12];
        readonly Droplet[] drops=new Droplet[148];
        readonly Vector2[] circle=new Vector2[Segments+1];
        readonly System.Random random=new System.Random(308);
        readonly List<Vector3> vertices=new(3072), normals=new(3072);
        readonly List<Vector4> tangents=new(3072);
        readonly List<Vector2> uv=new(3072);
        readonly List<int> indices=new(9600);
        int next;
        float rippleTime, remaining;

        void Awake()
        {
            water=GetComponent<MeshRenderer>();
            properties=new MaterialPropertyBlock();
        }

        // All the foam and spray share one dynamic mesh. Only create it if the
        // player enters the pool. Leave the imported, batched surface untouched.
        void Prepare()
        {
            if(crests)return;
            var go=new GameObject("Pool wake",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(transform,true);
            crests=new Mesh{name="Crests and spray"};
            crests.MarkDynamic();
            go.GetComponent<MeshFilter>().sharedMesh=crests;
            spray=go.GetComponent<MeshRenderer>();
            spray.shadowCastingMode=ShadowCastingMode.Off;
            spray.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            foam=new Material(water.sharedMaterial){name="Aerated water",renderQueue=3001};
            foam.SetColor("_BaseColor",new Color(.77f,.95f,1f,.37f));
            foam.SetFloat("_Metallic",0);
            foam.SetFloat("_Smoothness",.68f);
            foam.SetFloat("_NormalScale",.23f);
            spray.sharedMaterial=foam;
            for(int i=0;i<Segments;i++)
            {
                float a=i*2*Mathf.PI/Segments;
                circle[i]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            }
            circle[Segments]=circle[0];
        }

        float Range(float low,float high)=>Mathf.Lerp(low,high,(float)random.NextDouble());

        void PulseAt(Vector3 center,Vector3 direction,float effort,float burst)
        {
            center.y=Surface+.009f;
            var side=Vector3.Cross(Vector3.up,direction);
            float duration=burst>0?1.54f:Mathf.Lerp(.96f,1.31f,effort);
            rings[next]=new Pulse{
                origin=center,forward=direction*(1-.37f*effort),lateral=side,
                duration=duration,width=.016f+effort*.026f+burst*.036f,
                reach=.51f+.47f*effort+burst,phase=Range(0,6.28f),burst=burst
            };
            next=(next+1)%rings.Length;
            remaining=Mathf.Max(remaining,duration);
        }

        public void SetSwimmer(Vector3 position,Vector3 velocity,bool active,float dt)
        {
            if(!active){rippleTime=0;return;}
            if(dt<=0)return;
            Prepare();
            if((rippleTime-=dt)>0)return;
            velocity.y=0;
            float speed=velocity.magnitude;
            float effort=Mathf.Clamp01(speed*.91f);
            Vector3 direction=speed>.04f?velocity/speed:Vector3.forward;
            PulseAt(position-direction*(effort*.18f),direction,effort,0);
            rippleTime=Mathf.Lerp(.84f,.23f,effort);
        }

        public void Splash(Vector3 position,float strength)
        {
            Prepare();
            strength=Mathf.Clamp01(strength);
            PulseAt(position,Vector3.forward,0,.4f+.6f*strength);
            PulseAt(position,Vector3.right,1,.31f*strength);
            position.y=Surface;
            for(int i=0;i<drops.Length;i++)
            {
                float a=i*2.39996f+Range(-.21f,.21f);
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                float lift=Range(1.3f,4.2f)*(.52f+.48f*strength);
                drops[i]=new Droplet{
                    origin=position+radial*Range(.14f,.38f),
                    velocity=radial*Range(.34f,1.88f)+Vector3.up*lift,
                    life=2*lift/9.81f, size=Range(.005f,.023f),age=-Range(0,.1f)
                };
            }
        }

        void Vertex(Vector3 p,Vector3 normal)
        {
            vertices.Add(p);
            normals.Add(normal);
            var t=Vector3.Cross(normal,Mathf.Abs(normal.z)>.94f?Vector3.right:Vector3.forward).normalized;
            tangents.Add(new Vector4(t.x,t.y,t.z,1));
            uv.Add(new Vector2(p.x,p.z+p.y));
        }

        void Triangle(int a,int b,int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        void DrawRing(in Pulse ring)
        {
            float t=ring.age/ring.duration;
            float decay=1-t;
            float radius=.21f+ring.reach*t*(1.56f-.56f*t);
            float lift=ring.burst*Mathf.Sin(Mathf.PI*Mathf.Clamp01(ring.age/.39f));
            for(int i=0;i<=Segments;i++)
            {
                var u=circle[i];
                Vector3 radial=ring.lateral*u.x+ring.forward*u.y;
                float a=(i%Segments)*2*Mathf.PI/Segments;
                float noise=Mathf.Sin(7*a+ring.phase+t*4)+.48f*Mathf.Sin(13*a-ring.phase);
                float width=ring.width*decay*Mathf.Max(0,.69f+.65f*noise-.43f*t);
                var edge=ring.origin+radial*(radius+noise*.013f);
                var crest=edge+radial*(width+.035f*lift);
                crest.y+=lift*(.058f+.032f*noise)+.37f*width;
                Vertex(edge,Vector3.up);
                Vertex(crest,(Vector3.up+radial*(.48f+lift)).normalized);
                if(i==0)continue;
                int j=vertices.Count-4;
                Triangle(j,j+2,j+1);
                Triangle(j+1,j+2,j+3);
            }
        }

        void DrawDrop(in Droplet d)
        {
            var p=d.origin+d.velocity*d.age-Vector3.up*(4.905f*d.age*d.age);
            var v=d.velocity-Vector3.up*(9.81f*d.age);
            float size=d.size*(1-.59f*d.age/d.life);
            var axis=v.normalized;
            var right=Vector3.Cross(axis,Vector3.up).normalized;
            var up=Vector3.Cross(axis,right);
            var length=axis*(size*(1+.69f*v.magnitude));
            int j=vertices.Count;
            Vertex(p+length,axis);
            Vertex(p-length,-axis);
            Vertex(p+right*size,right);
            Vertex(p+up*size,up);
            Vertex(p-right*size,-right);
            Vertex(p-up*size,-up);
            for(int k=0;k<4;k++)
            {
                int a=j+2+k,b=j+2+(k+1)%4;
                Triangle(j,a,b);
                Triangle(j+1,b,a);
            }
        }

        void LateUpdate()
        {
            float dt=Time.deltaTime;
            if(dt<=0)return;
            if(water.isVisible)
            {
                float t=Time.time;
                properties.SetVector(Tiling,new Vector4(.46f,.46f,Mathf.Repeat(.018f*t,1),Mathf.Repeat(.032f*t,1)));
                water.SetPropertyBlock(properties);
            }
            if(remaining<=0 || !crests)return;
            remaining-=dt;
            vertices.Clear(); normals.Clear(); tangents.Clear(); uv.Clear(); indices.Clear();
            for(int i=0;i<rings.Length;i++)
            {
                ref Pulse r=ref rings[i];
                if(r.age<r.duration && (r.age+=dt)<r.duration)DrawRing(r);
            }
            for(int i=0;i<drops.Length;i++)
            {
                ref Droplet d=ref drops[i];
                if(d.age<d.life && (d.age+=dt)<d.life && d.age>=0)DrawDrop(d);
            }
            spray.enabled=indices.Count>0;
            if(!spray.enabled)return;
            crests.Clear();
            crests.SetVertices(vertices);
            crests.SetNormals(normals);
            crests.SetTangents(tangents);
            crests.SetUVs(0,uv);
            crests.SetTriangles(indices,0);
        }

        void OnDestroy()
        {
            if(crests)Destroy(crests);
            if(foam)Destroy(foam);
        }
    }
}
