using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    // One static desert surface around the existing authored neighborhood; no tiles are streamed or spawned.
    internal sealed class Street : System.IDisposable
    {
        internal const float Limit=12500f;
        const float Desert=-.05f,West=-55,East=60,Far=-28,Curb=-17.5f,WalkFront=-15.65f;
        const float LotW=-5.85f,LotE=21.4f,LotN=20.5f;
        readonly GameObject ground=new("Open world ground"), obstacles=new("Open world solids");
        readonly BoxCollider[] hulls;
        readonly Collider[] candidates=new Collider[48];
        readonly List<Collider> disabled=new();
        readonly List<(BoxCollider box,Vector3 centre,Vector3 size)> floors=new();
        Mesh desertMesh,rampMesh;
        readonly RoadNetwork roads;
        readonly CityBuildings buildings;

        static bool In(float value,float low,float high)=>value>=low && value<=high;
        static bool Neighbor(Vector3 p,float x,float front)=>Mathf.Abs(p.x-x)<=7.2f && In(p.z,front,front+8);
        static bool SideDrive(Vector3 p,float x,float z)=>In(p.x,x-6.64f,x-1.42f) && In(p.z,WalkFront,z);

        internal static float Height(Vector3 p)
        {
            if(RoadNetwork.TryHeight(p,out var roadHeight))return roadHeight;
            if(!In(p.x,West,East) || !In(p.z,-29.65f,27))return Desert;
            if(p.z<Far)return -.022f;                             // opposite sidewalk
            if(p.z< -17.92f)return -.095f;                        // asphalt
            if(p.z<Curb)return -.085f;                            // gutter
            if(p.z< -17.28f && In(p.x,4.09f,10.57f))              // lowered garage apron
                return Mathf.Lerp(-.08f,0,Mathf.InverseLerp(Curb,-17.28f,p.z));
            if(p.z<=WalkFront)return 0;
            if(In(p.x,LotW,LotE))return p.z<=LotN?0:Desert;
            if(SideDrive(p,-15.27f,-5.83f)||SideDrive(p,30.58f,-5.17f))return 0;
            return -.036f;                                        // existing gravel yards
        }

        // Dry dust is reserved for the open desert and gravel shoulders. The
        // authored street, sidewalk, residence lot, pool and neighboring driveways
        // stay clean, so the effect never reads as a road/indoor fog layer.
        internal static bool IsDustSurface(Vector3 p)
        {
            if(!In(p.x,-Limit,Limit) || !In(p.z,-Limit,Limit))return false;
            if(JesseHouseSite.AuthoredParcel(p))return false; // no desert dust on this real house, lawn and paving
            if(In(p.x,West,East) && p.z<WalkFront)return false;
            if(In(p.x,LotW,LotE) && In(p.z,WalkFront,LotN))return false;
            if(Neighbor(p,-15.27f,-5.83f) || Neighbor(p,30.58f,-5.17f))return false;
            return true;
        }

        // Supplemental ground for dropped props, not a substitute for authored house/pool or first-hit tests.
        internal static bool TryOpenGround(Vector3 p,out float y)
        {
            y=Height(p);
            return In(p.x,-Limit,Limit) && In(p.z,-Limit,Limit) &&
                !JesseHouseSite.BelowGradeOpening(p) &&
                !(In(p.x,LotW,LotE) && In(p.z,WalkFront,LotN)) &&
                !Neighbor(p,-15.27f,-5.83f) && !Neighbor(p,30.58f,-5.17f);
        }

        internal Street(Transform vehicle)
        {
            hulls=vehicle.GetComponents<BoxCollider>();
            // Only these three invisible limits from the old test lot are obsolete. Keep house and garden walls.
            foreach(var name in new[]{"Overhead Plot front","Overhead Plot west","Overhead Plot east"})
            {
                var old=GameObject.Find(name);
                if(old && old.TryGetComponent<Collider>(out var col) && col.enabled){disabled.Add(col);col.enabled=false;}
            }
            // These flat baked strips originally covered the sloping curb too. Leave their upper ends in
            // place, replacing just the public sidewalk section with the matching level/wedge colliders below.
            foreach(var name in new[]{"Floor front","Floor drive","Floor east"})
            {
                var obj=GameObject.Find(name);
                if(!obj || !obj.TryGetComponent<BoxCollider>(out var b))continue;
                float trim=WalkFront-b.bounds.min.z;
                if(trim<=0 || trim>=b.size.z)continue;
                floors.Add((b,b.center,b.size));
                b.size-=Vector3.forward*trim;b.center+=Vector3.forward*(trim*.5f);
            }

            roads=new RoadNetwork();
            buildings=new CityBuildings();

            var verts=new List<Vector3>();var indices=new List<int>();var uv=new List<Vector2>();
            void Slab(float x0,float x1,float z0,float z1,float y)
            {
                var b=ground.AddComponent<BoxCollider>();
                b.center=new Vector3((x0+x1)*.5f,y-.25f,(z0+z1)*.5f);
                b.size=new Vector3(x1-x0,.5f,z1-z0);
            }
            void Sand(float x0,float x1,float z0,float z1)
            {
                // Keep the 25 km² surface visually identical while tessellating
                // its collision mesh into short cells. A single rectangle here
                // creates PhysX triangles longer than its stability threshold.
                const float Cell=200f;
                for(float x=x0;x<x1;x+=Cell)
                {
                    float nx=Mathf.Min(x+Cell,x1);
                    for(float z=z0;z<z1;z+=Cell)
                    {
                        float nz=Mathf.Min(z+Cell,z1);
                        int i=verts.Count;
                        foreach(var v in new[]{new Vector3(x,Desert,z),new Vector3(x,Desert,nz),
                            new Vector3(nx,Desert,nz),new Vector3(nx,Desert,z)})
                        {
                            verts.Add(v);uv.Add(new Vector2(v.x,v.z)*.53f);
                        }
                        indices.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
                    }
                }
                Slab(x0,x1,z0,z1,Desert);
            }
            // The southern sand slab used to run through Jesse's future basement.
            // Subtract only the two authored retaining/stair rectangles from
            // both the rendered sand and its physical boxes. Everything else
            // retains the original height, material and world-continuous UVs.
            var south=new List<Rect>{Rect.MinMaxRect(-Limit,-Limit,Limit,-80f)};
            foreach(var cut in JesseHouseSite.Excavation)
            {
                var next=new List<Rect>();
                foreach(var r in south)
                {
                    float x0=Mathf.Max(r.xMin,cut.xMin),x1=Mathf.Min(r.xMax,cut.xMax);
                    float z0=Mathf.Max(r.yMin,cut.yMin),z1=Mathf.Min(r.yMax,cut.yMax);
                    if(x1<=x0 || z1<=z0){next.Add(r);continue;}
                    void Remainder(float a,float b,float c,float d)
                    {
                        if(b>a && d>c)next.Add(Rect.MinMaxRect(a,c,b,d));
                    }
                    // Four nonoverlapping strips: lateral whole depth; the
                    // two end strips occupy only the intersection's width.
                    Remainder(r.xMin,x0,r.yMin,r.yMax);
                    Remainder(x1,r.xMax,r.yMin,r.yMax);
                    Remainder(x0,x1,r.yMin,z0);
                    Remainder(x0,x1,z1,r.yMax);
                }
                south=next;
            }
            foreach(var r in south)Sand(r.xMin,r.xMax,r.yMin,r.yMax);

            // Exact holes for existing geometry, especially the below-grade crawlspace and swimming pool.
            Sand(-Limit,-65,-80,-29.65f);Sand(65,Limit,-80,-29.65f);
            Sand(-Limit,West,-29.65f,27);Sand(East,Limit,-29.65f,27);
            Sand(LotW,LotE,LotN,27);Sand(-Limit,Limit,27,Limit);
            desertMesh=new Mesh{name="Open desert"};
            desertMesh.SetVertices(verts);desertMesh.SetUVs(0,uv);desertMesh.SetTriangles(indices,0);
            desertMesh.RecalculateNormals();desertMesh.RecalculateTangents();desertMesh.RecalculateBounds();
            ground.AddComponent<MeshFilter>().sharedMesh=desertMesh;
            var surface=ground.AddComponent<MeshRenderer>();
            surface.sharedMaterial=GameObject.Find("Backyard__YSand").GetComponent<Renderer>().sharedMaterial;
            surface.shadowCastingMode=ShadowCastingMode.Off;

            Slab(-65,65,-80,-29.65f,Desert);
            Slab(West,East,-29.65f,Far,-.022f);Slab(West,East,Far,-17.92f,-.095f);
            Slab(West,East,-17.92f,Curb,-.085f);
            Slab(West,4.09f,Curb,-17.28f,0);Slab(10.57f,East,Curb,-17.28f,0);
            rampMesh=new Mesh{name="Lowered driveway curb"};
            rampMesh.vertices=new[]{new Vector3(4.09f,-.08f,Curb),new Vector3(4.09f,0,-17.28f),
                new Vector3(10.57f,0,-17.28f),new Vector3(10.57f,-.08f,Curb)};
            rampMesh.triangles=new[]{0,1,2,0,2,3};
            ground.AddComponent<MeshCollider>().sharedMesh=rampMesh;
            Slab(West,East,-17.28f,WalkFront,0);
            Slab(West,LotW,WalkFront,27,-.036f);Slab(LotE,East,WalkFront,27,-.036f);
            void Solid(Vector3 centre,Vector3 size)
            {
                var b=obstacles.AddComponent<BoxCollider>();b.center=centre;b.size=size;
            }
            void NeighborLot(float x,float z)
            {
                // Already-rendered house facades in front.py were outside the old test wall.
                Slab(x-6.64f,x-1.42f,WalkFront,z,0);
                Solid(new Vector3(x,1.36f,z+4),new Vector3(14.4f,2.77f,8));
            }
            NeighborLot(-15.27f,-5.83f);NeighborLot(30.58f,-5.17f);
            // Existing utility poles are solid too; no new visible scenery.
            for(int x=-60;x<=66;x+=21)
                Solid(new Vector3(x,3.645f,-30.83f),new Vector3(.25f,7.43f,.25f));
            // Outer limit only. Place its inner faces exactly at +/- 12500 m.
            Solid(new Vector3(-Limit-.5f,3,0),new Vector3(1,8,2*Limit+2));
            Solid(new Vector3( Limit+.5f,3,0),new Vector3(1,8,2*Limit+2));
            Solid(new Vector3(0,3,-Limit-.5f),new Vector3(2*Limit+2,8,1));
            Solid(new Vector3(0,3, Limit+.5f),new Vector3(2*Limit+2,8,1));
        }

        internal static bool CanStand(Vector3 p)
        {
            if(!In(p.x,-Limit+.36f,Limit-.36f)||!In(p.z,-Limit+.36f,Limit-.36f))return false;
            return !Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.52f,.275f,1,QueryTriggerInteraction.Ignore);
        }

        // Candidate pose each short vehicle substep. Keep both real chassis hulls (wheel clearance
        // and orientation), ignore the vehicle/player's own layers, and report a real obstacle contact.
        // No nonzero contact normal is invented for the world perimeter or unsupported water.
        internal bool BlocksCar(Vector3 from,Quaternion oldRotation,Vector3 to,Quaternion next,
                                out Vector3 hitPoint,out Vector3 hitNormal)
        {
            hitPoint=to;hitNormal=Vector3.zero;
            Vector3 side=next*Vector3.right*.94f, nose=next*Vector3.forward*2.30f;
            if(Mathf.Abs(to.x)+Mathf.Abs(side.x)+Mathf.Abs(nose.x)>=Limit ||
               Mathf.Abs(to.z)+Mathf.Abs(side.z)+Mathf.Abs(nose.z)>=Limit)return true;
            if(In(to.x,0,18) && In(to.z,4,22))
            {
                // The pool is an actual hole in the deck, never an invisible drivable plane.
                Vector3 axle=next*Vector3.forward*1.375f,track=next*Vector3.right*.794f;
                for(int i=0;i<4;i++)
                {
                    var wheel=to+(i%2==0?track:-track)+(i<2?axle:-axle);
                    if(!Physics.Raycast(wheel+Vector3.up*.35f,Vector3.down,out var support,.85f,1,QueryTriggerInteraction.Ignore) ||
                        support.collider.name=="Detail Pool rim")return true;
                }
            }
            // Radius encloses both shapes even while turning. A full buffer retries unbounded so
            // dense clusters never randomly lose the collider in front of the player.
            var centre=to+Vector3.up*.91f;
            var extent=new Vector3(2.55f,.84f,2.55f);
            int count=Physics.OverlapBoxNonAlloc(centre,extent,candidates,Quaternion.identity,1,QueryTriggerInteraction.Ignore);
            if(count==0)return false;
            var list=candidates;
            if(count==list.Length){list=Physics.OverlapBox(centre,extent,Quaternion.identity,1,QueryTriggerInteraction.Ignore);count=list.Length;}
            for(int i=0;i<count;i++)
            {
                var other=list[i];
                if(other.gameObject==ground)continue; // driving follows the authored grade
                other.transform.GetPositionAndRotation(out var pos,out var rot);
                foreach(var hull in hulls)
                {
                    if(!Physics.ComputePenetration(hull,to,next,other,pos,rot,out var normal,out float depth))continue;
                    if(Physics.ComputePenetration(hull,from,oldRotation,other,pos,rot,out _,out float oldDepth)
                        && depth<=oldDepth)continue; // allow backing out of contact
                    hitPoint=other.ClosestPoint(to+next*hull.center);
                    hitNormal=normal;
                    return true;
                }
            }
            return false;
        }

        public void Dispose()
        {
            buildings?.Dispose();
            roads?.Dispose();
            foreach(var col in disabled)if(col)col.enabled=true;
            foreach(var f in floors)if(f.box){f.box.size=f.size;f.box.center=f.centre;}
            if(ground)Object.Destroy(ground);if(obstacles)Object.Destroy(obstacles);
            if(desertMesh)Object.Destroy(desertMesh);if(rampMesh)Object.Destroy(rampMesh);
        }
    }
}
