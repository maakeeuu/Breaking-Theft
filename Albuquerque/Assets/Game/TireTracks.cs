using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    internal sealed partial class Mesa
    {
        // Follow the rendered hub including the ramp plane and a deflated tire.
        internal Vector3 TireFoot(int wheel)
        {
            float radius=WheelRadius-MesaTires.RadiusLoss*Tires.Loss(wheel);
            return wheels[wheel].position-Root.TransformDirection(axlePlane*Vector3.up)*radius;
        }
    }

    // Only the newest page changes. The other meshes stay in world space with
    // individual bounds for frustum culling, fading entirely on the GPU.
    internal sealed partial class TireTracks : IDisposable
    {
        const int Capacity=192;
        const float Lifetime=75f;
        readonly float halfWidth;
        readonly Material rubber;
        readonly Page[] pages=new Page[8];
        readonly Contact[] tires=new Contact[4];
        readonly Vector3[] positions=new Vector3[Capacity*4];
        readonly Vector4[] detail=new Vector4[Capacity*4];
        static readonly ushort[] Indices=QuadIndices();
        int slot,count;
        bool dirty;
        float expires;

        struct Contact
        {
            internal bool active;
            internal Vector3 point,edge;
            internal float strength,length;
        }

        sealed class Page
        {
            internal readonly Mesh mesh=new(){name="Tire impressions"};
            internal readonly MeshRenderer renderer;
            internal float expires;

            internal Page(Material material)
            {
                var obj=new GameObject("Road rubber",typeof(MeshFilter),typeof(MeshRenderer));
                mesh.MarkDynamic();
                obj.GetComponent<MeshFilter>().sharedMesh=mesh;
                renderer=obj.GetComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
            }
        }

        static ushort[] QuadIndices()
        {
            var indices=new ushort[Capacity*6];
            for(int i=0,v=0;i<indices.Length;i+=6,v+=4)
            {
                indices[i]=(ushort)v;indices[i+1]=indices[i+3]=(ushort)(v+1);
                indices[i+2]=indices[i+5]=(ushort)(v+2);indices[i+4]=(ushort)(v+3);
            }
            return indices;
        }

        internal TireTracks(float halfWidth)
        {
            this.halfWidth=halfWidth;
            var shader=Resources.Load<Shader>("ABQ/TireTracks");
            if(!shader){Debug.LogError("Missing ABQ/TireTracks");return;}
            rubber=new Material(shader){name="Rubber transfer"};
            rubber.SetFloat("_Life",Lifetime);
        }

        internal void Advance(Mesa car,float front,float rear,bool grounded,float speed,float dt)
        {
            if(!rubber)return;
            float now=Time.time;
            if(expires>0)Expire(now);
            float maxGap=Mathf.Clamp((speed+8)*dt+.4f,.55f,6f);
            for(int i=0;i<4;i++)
            {
                float load=i<2?front:rear;
                if(!grounded || dt>.32f){tires[i]=default;continue;}
                if(load>.045f || tires[i].active)Sample(i,car.TireFoot(i),load,maxGap,now);
            }
            if(dirty)Flush(now);
        }

        void Expire(float now)
        {
            foreach(var page in pages)
                if(page!=null && page.expires>0 && page.expires<=now)
                {
                    page.renderer.enabled=false;
                    page.expires=0;
                }
            if(now<expires)return;
            expires=0;
            count=0;
            Array.Clear(tires,0,tires.Length);
        }

        // Test the footprint, not the car centre. On a shoulder the physical
        // contact plane may lie a few millimetres below the top layer of paint.
        static bool Ground(ref Vector3 foot,out Vector3 slope)
        {
            slope=Vector3.zero;
            if(Street.IsDustSurface(foot) || JesseHouseSite.AuthoredParcel(foot))return false;
            bool ramp=Street.RampSurface(foot,out float y,out slope);
            if(!ramp)
            {
                y=Street.Height(foot);
                if(RoadNetwork.IsPaved(foot) || CityBuildings.IsPavedLandmark(foot))y=Mathf.Max(y,-.043f);
            }
            if(Mathf.Abs(foot.y-y)>.055f)return false;
            foot.y=y+(ramp?.017f:.0085f);
            return true;
        }

        void Sample(int i,Vector3 foot,float load,float maxGap,float now)
        {
            ref Contact last=ref tires[i];
            bool ending=load<=.045f;
            if(!Ground(ref foot,out var slope)){last=default;return;}
            Vector3 delta=foot-last.point;
            float distance=delta.magnitude;
            // Do not join across warps, steps or an unsupported ramp edge.
            if(!last.active || distance>maxGap || Mathf.Abs(delta.y-Vector3.Dot(slope,delta))>.048f)
            {
                last=new Contact{active=!ending,point=foot};
                return;
            }
            if(distance<(ending?.035f:.23f))
            {
                if(ending)last=default;
                return;
            }
            var edge=Vector3.Cross(Vector3.up,delta).normalized*halfWidth;
            edge.y=Vector3.Dot(edge,slope);
            if(last.length==0)last.edge=edge;
            else if(Vector3.Dot(edge,last.edge)<.32f*halfWidth*halfWidth)
            {
                last=new Contact{active=!ending,point=foot};
                return;
            }
            // Large frames may cross a sand gap or skip several curved deck panels.
            if(distance>.72f)
            {
                int steps=Mathf.CeilToInt(distance/.60f);
                Vector3 from=last.point;
                float initial=last.strength;
                for(int s=1;s<steps;s++)
                {
                    float t=(float)s/steps;
                    var middle=Vector3.Lerp(from,foot,t);
                    if(!Ground(ref middle,out var grade)){last=default;return;}
                    edge.y=Vector3.Dot(edge,grade);
                    Write(ref last,middle,edge,Mathf.Lerp(initial,load,t),now);
                }
                edge.y=Vector3.Dot(edge,slope);
            }
            Write(ref last,foot,edge,ending?0:load,now);
            if(ending)last=default;
        }

        void Write(ref Contact last,Vector3 point,Vector3 edge,float load,float now)
        {
            if(count==Capacity)
            {
                if(dirty)Flush(now);
                slot=(slot+1)%pages.Length;
                count=0;
            }
            int v=4*count++;
            float length=last.length+Vector3.Distance(point,last.point);
            positions[v]=last.point-last.edge;positions[v+1]=last.point+last.edge;
            positions[v+2]=point-edge;positions[v+3]=point+edge;
            detail[v]=new(-1,last.length,last.strength,now);
            detail[v+1]=new(1,last.length,last.strength,now);
            detail[v+2]=new(-1,length,load,now);
            detail[v+3]=new(1,length,load,now);
            last.point=point;last.edge=edge;last.length=length;last.strength=load;
            dirty=true;
        }

        void Flush(float now)
        {
            var page=pages[slot]??=new Page(rubber);
            var mesh=page.mesh;
            if(mesh.vertexCount>count*4)mesh.Clear();
            mesh.SetVertices(positions,0,count*4);
            mesh.SetUVs(0,detail,0,count*4);
            mesh.SetIndices(Indices,0,count*6,MeshTopology.Triangles,0,true);
            page.renderer.enabled=true;
            expires=page.expires=now+Lifetime;
            dirty=false;
        }

        static void Release(Object item)
        {
            if(Application.isPlaying)Object.Destroy(item);
            else Object.DestroyImmediate(item);
        }

        public void Dispose()
        {
            foreach(var page in pages)if(page!=null)
            {
                if(page.renderer)Release(page.renderer.gameObject);
                Release(page.mesh);
            }
            Release(rubber);
        }
    }
}
