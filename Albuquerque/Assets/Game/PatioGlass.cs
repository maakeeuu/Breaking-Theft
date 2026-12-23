using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ABQ
{
    // Only the two separately modelled WindowFilm panels, never material-name guesses.
    // The query meshes exist after the moving leaf proxies have been attached to their pivots.
    internal sealed class PatioGlass : IDisposable
    {
        const string Fixed = "Outside__WindowFilm", Sliding = "Slider__WindowFilm";
        readonly Pane fixedPane, slidingPane;
        internal int Broken { get; private set; }

        internal PatioGlass(GameObject targets)
        {
            if (!targets) return;
            var slider = GameObject.Find("Patio slider");
            var wall = GameObject.Find("Collision/Overhead Fixed patio glass");
            MeshRenderer fixedView = null, slidingView = null;
            int fixedCount = 0, slidingCount = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            {
                if (r.name == Fixed) { fixedView = r; ++fixedCount; }
                if (r.name == Sliding) { slidingView = r; ++slidingCount; }
            }
            if (fixedCount == 1 && wall)
                fixedPane = Bind(fixedView, targets.transform, wall.GetComponent<BoxCollider>(), Fixed, 511);
            if (slidingCount == 1 && slider)
                slidingPane = Bind(slidingView, slider.transform, slider.GetComponent<BoxCollider>(), Sliding, 733);
        }

        static Pane Bind(MeshRenderer view, Transform proxyParent, BoxCollider block, string key, int seed)
        {
            if (!view || !view.enabled || !block || !block.enabled || block.isTrigger || !proxyParent) return null;
            var mat = view.sharedMaterial;
            if (!mat || mat.name != "WindowFilm" || mat.renderQueue < 3000 ||
                !mat.HasProperty("_DoubleSidedEnable") || mat.GetFloat("_DoubleSidedEnable") == 0) return null;
            MeshCollider target = null;
            foreach (Transform child in proxyParent)
            {
                if (child.name != key || !child.TryGetComponent<MeshCollider>(out var q)) continue;
                if (target) return null;
                target = q;
            }
            if (!target || !target.enabled || target.gameObject.layer != Revolver.TargetLayer || !target.sharedMesh ||
                target.sharedMesh.name != key || target.sharedMesh.vertexCount != 24 ||
                target.sharedMesh.subMeshCount != 1 || target.sharedMesh.GetIndexCount(0) != 36) return null;
            Bounds local = target.sharedMesh.bounds, world = target.bounds;
            if (!Near(local.size, new Vector3(1.552f,2.087f,.01f), .003f) ||
                !Near(local.center, new Vector3(key == Fixed ? -.811f : .811f,1.235f,key == Fixed ? 6.214f : 6.126f), .003f) ||
                !Near(world.center,view.bounds.center,.03f) || !Near(world.size,view.bounds.size,.03f) ||
                !Near(target.transform.lossyScale,Vector3.one,.001f) || !Near(block.transform.lossyScale,Vector3.one,.001f) ||
                Quaternion.Angle(block.transform.rotation,target.transform.rotation) > .05f) return null;
            var apertureMin = block.transform.InverseTransformPoint(target.transform.TransformPoint(local.min));
            var apertureMax = block.transform.InverseTransformPoint(target.transform.TransformPoint(local.max));
            var lo = block.center - block.size * .5f;
            var hi = block.center + block.size * .5f;
            // Do not disable a whole wall or an unknown combined movement blocker.
            if (lo.x >= apertureMin.x || hi.x <= apertureMax.x || lo.y >= apertureMin.y || hi.y <= apertureMax.y ||
                block.size.x > 1.8f || block.size.y > 2.45f || block.size.z > .08f ||
                hi.z < apertureMin.z || lo.z > apertureMax.z) return null;
            return new Pane(view,target,block,apertureMin,apertureMax,seed);
        }

        static bool Near(Vector3 a,Vector3 b,float tolerance) => (a-b).sqrMagnitude <= tolerance*tolerance;

        internal bool TryBreak(RaycastHit hit)
        {
            if (!(fixedPane?.Break(hit) ?? false) && !(slidingPane?.Break(hit) ?? false)) return false;
            ++Broken;
            return true;
        }

        internal void Tick(float dt) { fixedPane?.Tick(dt); slidingPane?.Tick(dt); }
        public void Dispose() { fixedPane?.Dispose(); slidingPane?.Dispose(); }

        sealed class Pane : IDisposable
        {
            const int Rays = 8, Pieces = Rays * 3;
            readonly MeshRenderer view;
            readonly MeshCollider query;
            readonly BoxCollider block;
            readonly BoxCollider[] rails = new BoxCollider[4];
            readonly Shard[] shards = new Shard[Pieces];
            readonly GameObject burst;
            bool broken, active;
            float age, floor;
            struct Shard
            {
                internal Transform node;
                internal Mesh mesh;
                internal Vector3 local, spinAxis, velocity;
                internal float spin, life, drift, lift;
                internal bool landed;
            }

            internal Pane(MeshRenderer view,MeshCollider query,BoxCollider block,Vector3 gapLo,Vector3 gapHi,int seed)
            {
                this.view=view; this.query=query; this.block=block;
                var lo=block.center-block.size*.5f;
                var hi=block.center+block.size*.5f;
                // Keep both jambs and rails after breaking; the separate sill, walls and handle remain untouched.
                rails[0]=Rail(lo.x,gapLo.x,lo.y,hi.y);
                rails[1]=Rail(gapHi.x,hi.x,lo.y,hi.y);
                rails[2]=Rail(gapLo.x,gapHi.x,lo.y,gapLo.y);
                rails[3]=Rail(gapLo.x,gapHi.x,gapHi.y,hi.y);
                burst = new GameObject("Patio glass fragments");
                burst.SetActive(false);
                var rng = new System.Random(seed);
                float Next(float a,float b) => Mathf.Lerp(a,b,(float)rng.NextDouble());
                var bounds = query.sharedMesh.bounds;
                var extent = new Vector2(bounds.extents.x,bounds.extents.y);
                var focus = new Vector2(Next(-.19f,.19f)*extent.x,Next(-.19f,.19f)*extent.y);
                var rim = new Vector2[Rays];
                var ring = new Vector2[Rays];
                // Walk the rectangle perimeter counterclockwise, retaining each corner.
                Vector2[] corners = { new(-extent.x,-extent.y), new(extent.x,-extent.y),
                                      new(extent.x,extent.y), new(-extent.x,extent.y) };
                for (int i=0;i<4;i++)
                {
                    rim[i*2]=corners[i];
                    rim[i*2+1]=Vector2.Lerp(corners[i],corners[(i+1)%4],Next(.35f,.65f));
                }
                for (int i=0;i<Rays;i++) ring[i]=Vector2.Lerp(focus,rim[i],Next(.28f,.48f));
                int index=0;
                void Piece(Vector2 a,Vector2 b,Vector2 c)
                {
                    var mid=(a+b+c)/3;
                    var obj=new GameObject("Glass sliver",typeof(MeshFilter),typeof(MeshRenderer));
                    obj.transform.SetParent(burst.transform,false);
                    obj.layer=view.gameObject.layer;
                    var mesh=Facet(a-mid,b-mid,c-mid);
                    obj.GetComponent<MeshFilter>().sharedMesh=mesh;
                    var r=obj.GetComponent<MeshRenderer>();
                    r.sharedMaterial=view.sharedMaterial;
                    r.shadowCastingMode=ShadowCastingMode.Off;
                    r.receiveShadows=view.receiveShadows;
                    r.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
                    var axis=new Vector3(Next(-1,1),Next(-1,1),Next(-1,1));
                    shards[index++]=new Shard {node=obj.transform,mesh=mesh,
                        local=bounds.center+new Vector3(mid.x,mid.y,0),
                        spinAxis=axis.sqrMagnitude<.001f?Vector3.right:axis.normalized,
                        spin=Next(105,335),life=Next(.72f,1.08f),drift=Next(.58f,1.45f),lift=Next(.05f,.52f)};
                }
                for (int i=0;i<Rays;i++)
                {
                    int j=(i+1)%Rays;
                    Piece(focus,ring[i],ring[j]);
                    Piece(ring[i],rim[i],rim[j]);
                    Piece(ring[i],rim[j],ring[j]);
                }
            }

            BoxCollider Rail(float x0,float x1,float y0,float y1)
            {
                var c=block.gameObject.AddComponent<BoxCollider>();
                c.enabled=false;
                c.center=new Vector3((x0+x1)*.5f,(y0+y1)*.5f,block.center.z);
                c.size=new Vector3(x1-x0,y1-y0,block.size.z);
                c.sharedMaterial=block.sharedMaterial;
                c.contactOffset=block.contactOffset;
                c.includeLayers=block.includeLayers;
                c.excludeLayers=block.excludeLayers;
                c.layerOverridePriority=block.layerOverridePriority;
                return c;
            }

            // Double-sided source glass supplies both sides of the clear face. Shallow bevels catch
            // the room highlights as each polygon turns. No replacement texture, collider, rigidbody or audio asset.
            static Mesh Facet(Vector2 a,Vector2 b,Vector2 c)
            {
                Vector3[] edge = { a,b,c };
                var verts=new Vector3[15];
                var uv=new Vector2[15];
                var indices=new int[21];
                for(int i=0;i<3;i++){verts[i]=edge[i]; indices[i]=i;}
                for(int i=0;i<3;i++)
                {
                    int j=(i+1)%3, v=3+i*4,k=3+i*6;
                    verts[v]=edge[i];verts[v+1]=edge[i]*.985f-Vector3.forward*.004f;
                    verts[v+2]=edge[j]*.985f-Vector3.forward*.004f;verts[v+3]=edge[j];
                    indices[k]=v;indices[k+1]=v+1;indices[k+2]=v+2;
                    indices[k+3]=v;indices[k+4]=v+2;indices[k+5]=v+3;
                }
                for(int i=0;i<verts.Length;i++) uv[i]=new Vector2(verts[i].x,verts[i].y);
                var mesh=new Mesh{name="Patio glass facet",vertices=verts,uv=uv,triangles=indices};
                mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.UploadMeshData(true);
                return mesh;
            }

            internal bool Break(RaycastHit hit)
            {
                if (broken || hit.collider != query || !query || !view || !block) return false;
                broken=active=true; age=0;
                // Spawn at the moving pane's actual current pose, then animate in world space.
                var pose=query.transform;
                var normal=hit.normal.sqrMagnitude>.8f ? hit.normal.normalized : pose.forward;
                var origin=query.bounds.center;
                view.enabled=false; query.enabled=false; block.enabled=false;
                foreach(var c in rails)c.enabled=true;
                floor=origin.y-1.20f;
                if(Physics.Raycast(origin+normal*.14f,Vector3.down,out var ground,4,1,QueryTriggerInteraction.Ignore))
                    floor=ground.point.y+.012f;
                for(int i=0;i<shards.Length;i++)
                {
                    ref var s=ref shards[i];
                    var p=pose.TransformPoint(s.local);
                    var radial=Vector3.ProjectOnPlane(p-hit.point,normal);
                    float reach=Mathf.Clamp01(1-radial.magnitude/2.5f);
                    s.velocity=radial.normalized*s.drift-normal*(.36f+1.35f*reach)+Vector3.up*s.lift;
                    s.node.SetPositionAndRotation(p,pose.rotation);
                }
                burst.SetActive(true);
                return true;
            }

            internal void Tick(float dt)
            {
                if(!active || dt<=0)return;
                age+=dt;
                if(age>=1.08f){burst.SetActive(false);active=false;return;}
                for(int i=0;i<shards.Length;i++)
                {
                    ref var s=ref shards[i];
                    if(age>=s.life){if(s.node.gameObject.activeSelf)s.node.gameObject.SetActive(false);continue;}
                    var p=s.node.position;
                    s.velocity.y-=7.3f*dt;
                    p+=s.velocity*dt;
                    if(p.y<floor)
                    {
                        p.y=floor;
                        s.velocity = !s.landed ? new Vector3(s.velocity.x*.52f,Mathf.Abs(s.velocity.y)*.17f,s.velocity.z*.52f)
                                              : Vector3.zero;
                        s.landed=true;
                    }
                    s.node.SetPositionAndRotation(p,Quaternion.AngleAxis(s.spin*dt*(s.landed?.24f:1f),s.spinAxis)*s.node.rotation);
                    float shrink=Mathf.Clamp01((s.life-age)/.19f);
                    s.node.localScale=Vector3.one*shrink;
                }
            }

            public void Dispose()
            {
                if(broken)
                {
                    if(view)view.enabled=true;
                    if(query)query.enabled=true;
                    if(block)block.enabled=true;
                }
                foreach(var rail in rails) if(rail){rail.enabled=false;Object.Destroy(rail);}
                if(burst){burst.SetActive(false);Object.Destroy(burst);}
                foreach(var s in shards)if(s.mesh)Object.Destroy(s.mesh);
            }
        }
    }
}
