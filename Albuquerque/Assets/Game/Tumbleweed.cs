using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    public sealed partial class DynamicEnvironment
    {
        // A shared three-dimensional tangle with smaller stems near the tips.
        // Each stem tapers and forks so the ball stays open in silhouette.
        static Mesh BrushMesh()
        {
            var rng=new System.Random(87);
            float Noise()=>(float)rng.NextDouble()*2-1;
            var vertices=new List<Vector3>(6400);
            var triangles=new List<int>(11520);
            var uv=new List<Vector2>(6400);
            void Twig(Vector3 a,Vector3 b,float radius)
            {
                var axis=(b-a).normalized;
                var r=Vector3.Cross(axis,Mathf.Abs(axis.y)<.9f?Vector3.up:Vector3.forward).normalized;
                var u=Vector3.Cross(axis,r);
                int start=vertices.Count;
                for(int i=0;i<3;i++)
                {
                    float t=i*2*Mathf.PI/3;
                    var edge=(Mathf.Cos(t)*r+Mathf.Sin(t)*u)*radius;
                    vertices.Add(a+edge);vertices.Add(b+edge*.69f);
                    uv.Add(new Vector2(a.x+a.z,a.y));uv.Add(new Vector2(b.x+b.z,b.y));
                    int v=start+2*i,w=start+2*((i+1)%3);
                    triangles.Add(v);triangles.Add(w);triangles.Add(v+1);
                    triangles.Add(w);triangles.Add(w+1);triangles.Add(v+1);
                }
            }
            for(int i=0;i<41;i++)
            {
                float y=(i+.5f)*2/41-1;
                float r=Mathf.Sqrt(1-y*y),a=2.399963f*i;
                var outwards=new Vector3(r*Mathf.Cos(a),y,r*Mathf.Sin(a));
                var right=Vector3.Cross(outwards,Vector3.up).normalized;
                var up=Vector3.Cross(right,outwards);
                var p=new Vector3(0,-.17f,0);
                for(int j=1;j<=5;j++)
                {
                    var q=outwards*(j*.192f)+right*Noise()*.095f+up*Noise()*.09f;
                    Twig(p,q,.027f-.0034f*j);
                    if(j>=2)
                    {
                        var fork=q+outwards*.086f+right*(j%2==0?.23f:-.23f)+up*Noise()*.19f;
                        Twig(q,fork,.014f);
                        Twig(fork,Vector3.ClampMagnitude(fork+right*Noise()*.24f+up*.17f,1.08f),.009f);
                        Twig(fork,Vector3.ClampMagnitude(fork+outwards*.08f-up*.16f,1.08f),.009f);
                    }
                    p=q;
                }
            }
            var mesh=new Mesh{name="Dry Russian thistle"};
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(triangles,0,true);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            return mesh;
        }

        struct Brush
        {
            public Transform root;
            public float radius,lift;
            public Vector3 velocity;
        }
        readonly Brush[] brush=new Brush[3];
        Mesh tumbleMesh;
        Material straw;
        float nextBrush;

        void CreateBrush()
        {
            tumbleMesh=BrushMesh();
            straw=new Material(Shader.Find("HDRP/Lit")){name="Dry stems",enableInstancing=true};
            straw.SetColor("_BaseColor",new Color(.31f,.16f,.053f));
            straw.SetFloat("_Smoothness",.23f);
            for(int i=0;i<brush.Length;i++)
            {
                var go=new GameObject("Tumbleweed",typeof(MeshFilter),typeof(MeshRenderer));
                go.GetComponent<MeshFilter>().sharedMesh=tumbleMesh;
                var renderer=go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=straw;
                renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                brush[i].root=go.transform;
                go.SetActive(false);
            }
        }

        void ClearBrush()
        {
            nextBrush=1.3f;
            foreach(var b in brush)if(b.root)b.root.gameObject.SetActive(false);
        }

        void StartBrush(Vector3 position,float speed)
        {
            nextBrush=2;
            if(gust<.24f)return;
            var ahead=Vector3.ProjectOnPlane(walk.view.transform.forward,Vector3.up).normalized;
            var p=position+ahead*(Roll(15,24)+speed*.56f)-flow*Roll(11,15);
            if((p-position).sqrMagnitude<100 || !Allowed(p,false))return;
            p.y=Street.Height(p);
            if(Physics.CheckSphere(p+Vector3.up*.62f,.56f,1,QueryTriggerInteraction.Ignore))return;
            if(!tumbleMesh)CreateBrush();
            for(int i=0;i<brush.Length;i++)
            {
                ref var b=ref brush[i];
                if(b.root.gameObject.activeSelf)continue;
                b.radius=Roll(.26f,.44f);
                b.velocity=WindVector*Roll(2,4);
                b.lift=0;
                b.root.localScale=Vector3.one*b.radius;
                b.root.SetPositionAndRotation(p+Vector3.up*b.radius,Quaternion.Euler(Roll(0,360),Roll(0,360),0));
                b.root.gameObject.SetActive(true);
                nextBrush=Roll(10,18)/(1+speed*.046f);
                return;
            }
        }

        void RollBrush(Vector3 position,Car car,float speed,float dt)
        {
            nextBrush-=dt;
            if(nextBrush<=0)StartBrush(position,speed);
            if(!tumbleMesh)return;
            for(int i=0;i<brush.Length;i++)
            {
                ref var b=ref brush[i];
                var root=b.root;
                if(!root.gameObject.activeSelf)continue;
                var p=root.position;
                if((position-p).sqrMagnitude>75*75){root.gameObject.SetActive(false);continue;}
                b.velocity=Vector3.Lerp(b.velocity,WindVector*4.3f,1-Mathf.Exp(-dt*.75f));
                if(speed>2 && (p-car.Position).sqrMagnitude<10)
                {
                    float side=Mathf.Sign(Vector3.Dot(p-car.Position,car.Root.right));
                    b.velocity=car.Root.right*(side*3.4f)+car.Root.forward*Mathf.Clamp(car.Speed*.34f,-11,11);
                    b.lift=2.6f;
                }
                var delta=b.velocity*dt;
                var q=p+delta;
                float floor=Street.Height(q)+.91f*b.radius;
                // Keep out of parcels and obstacles without adding rigidbodies
                // that could stop a car, catch a player, or block the camera.
                if((!Allowed(q,false) && !Allowed(q,true)) ||
                    Physics.CheckSphere(new Vector3(q.x,floor+.12f,q.z),b.radius,1,QueryTriggerInteraction.Ignore))
                {
                    b.velocity=-.58f*b.velocity;
                    continue;
                }
                b.lift-=9.81f*dt;
                q.y+=b.lift*dt;
                if(q.y<=floor)
                {
                    q.y=floor;
                    b.lift=Mathf.Max(-b.lift*.32f,Roll(.08f,.30f)*b.velocity.magnitude);
                }
                root.position=q;
                root.Rotate(Vector3.Cross(Vector3.up,delta),delta.magnitude/b.radius*Mathf.Rad2Deg,Space.World);
            }
        }

        void DisposeBrush()
        {
            foreach(var b in brush)if(b.root)Object.Destroy(b.root.gameObject);
            if(tumbleMesh)Object.Destroy(tumbleMesh);
            if(straw)Object.Destroy(straw);
        }
    }
}
