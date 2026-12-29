using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    internal enum RoadCompound : byte { Pavement, Gravel, Sand, Grass }

    // One physical desert surface. Visual cells are grouped for native culling; no tiles stream or change collision.
    internal sealed class Street : System.IDisposable
    {
        internal const float Limit=12500f;
        const float Desert=-.05f,West=-55,East=60,Far=-28,Curb=-17.5f,WalkFront=-15.65f;
        const float LotW=-5.85f,LotE=21.4f,LotN=20.5f;
        internal const float LaunchStart=165,LaunchEnd=185,LaunchZ=-27.1f,LaunchHalfWidth=2.7f;
        const float TerrainTileSize=2500f;
        static readonly bool OriginalTerrainBatch=Probe.Active &&
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqOriginalTerrain")>=0;
        static readonly bool VerifyTerrainGeometry=Probe.Active &&
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqVerifyTerrainGeometry")>=0;
        readonly GameObject ground=new("Open world ground"), obstacles=new("Open world solids");
        readonly List<BoxCollider[]> vehicleHulls=new();
        Collider[] candidates=new Collider[48];
        readonly List<Collider> disabled=new();
        readonly List<(BoxCollider box,Vector3 centre,Vector3 size)> floors=new();
        readonly List<Mesh> desertMeshes=new();
        Mesh rampMesh;
        sealed class DesertChunk
        {
            internal readonly List<Vector3> verts=new();
            internal readonly List<int> indices=new();
            internal readonly List<Vector2> uv=new();
        }

        // QA only: hash each actual, ordered triangle's corner streams. Sum and
        // XOR of the face hashes do not depend on batch or face iteration order.
        // +0 and -0 have identical geometric meaning; all other float bits enter
        // the hash unchanged, including the tangent's handedness.
        sealed class TerrainStreamFingerprint
        {
            internal ulong Sum,Xor;
            internal int Faces;
            const ulong Offset=14695981039346656037UL;
            const ulong Prime=1099511628211UL;

            static void Mix(ref ulong hash,float value)
            {
                unchecked
                {
                    uint bits=(uint)System.BitConverter.SingleToInt32Bits(value==0f?0f:value);
                    hash=(hash^bits)*Prime;
                }
            }

            internal void Add(Mesh mesh)
            {
                var positions=mesh.vertices;
                var normals=mesh.normals;
                var tangents=mesh.tangents;
                var uv=mesh.uv;
                var indices=mesh.GetIndices(0);
                for(int face=0;face<indices.Length;face+=3)
                {
                    ulong hash=Offset;
                    for(int corner=0;corner<3;corner++)
                    {
                        int id=indices[face+corner];
                        var p=positions[id];var n=normals[id];var t=tangents[id];var u=uv[id];
                        Mix(ref hash,p.x);Mix(ref hash,p.y);Mix(ref hash,p.z);
                        Mix(ref hash,n.x);Mix(ref hash,n.y);Mix(ref hash,n.z);
                        Mix(ref hash,t.x);Mix(ref hash,t.y);Mix(ref hash,t.z);Mix(ref hash,t.w);
                        Mix(ref hash,u.x);Mix(ref hash,u.y);
                    }
                    unchecked { Sum+=hash;Xor^=hash; }
                    Faces++;
                }
            }
        }

        // Assign the original whole quad by its midpoint; never clip or retessellate.
        static (int x,int z) TerrainTile(float x,float z)
        {
#if ABQ_ORIGINAL_TERRAIN_BATCH
            return (0,0);
#else
            if(OriginalTerrainBatch)return (0,0);
            return (Mathf.FloorToInt((x+Limit)/TerrainTileSize),
                    Mathf.FloorToInt((z+Limit)/TerrainTileSize));
#endif
        }
        readonly RoadNetwork roads;
        readonly CityBuildings buildings;
        internal FuelStations Stations=>buildings.Stations;
        readonly DistrictVisibility districts;
        internal void UpdateDistricts(Camera view,Vector3 feet,bool highFps,bool inFlight)
        {
            roads.UpdateVisibility(view);
            districts.Update(view,feet,highFps,inFlight);
        }
        readonly LaunchRamp launch;
        static readonly List<(Bounds area,List<(BoxCollider box,Bounds bounds)> boxes)> pavements=new();

        // The cheap point queries used by dust, foot positions and ground props
        // retain their authored landmarks. Wheel contacts are sampled separately.
        static void CachePavement(Transform root)
        {
            pavements.Clear();
            Physics.SyncTransforms();
            foreach(Transform site in root)
            {
                var boxes=new List<(BoxCollider,Bounds)>();
                Bounds region=default;
                foreach(var box in site.GetComponentsInChildren<BoxCollider>())
                {
                    if(!box.enabled || box.isTrigger || box.gameObject.layer!=0)continue;
                    var bounds=box.bounds;
                    if(bounds.max.y>.14f || bounds.max.y<-.05f || bounds.min.y>.05f)continue;
                    string n=box.name;
                    if(!(n.StartsWith("COL_Curb_") || n.StartsWith("COL_FrontCurb_") ||
                        n.StartsWith("COL_Park_") && n.Contains("_Curb_") ||
                        n.StartsWith("COL_Sidewalk_") || n.StartsWith("COL_ParkingStop") ||
                        n.StartsWith("COL_PeriodStop") || n.StartsWith("COL_DetailStop") ||
                        n.StartsWith("COL_GarageDrive_") || n.StartsWith("COL_A1A_LotSlab_") ||
                        n.StartsWith("COL_School_") ||
                        n is "COL_Walk" or "COL_Apron" or "COL_RearApron" or "COL_LobbyWalkway" or "COL_TunnelSlab"))continue;
                    if(boxes.Count==0)region=bounds;else region.Encapsulate(bounds);
                    boxes.Add((box,bounds));
                }
                if(boxes.Count==0)continue;
                region.Expand(.7f);
                pavements.Add((region,boxes));
            }
        }

        internal static float Height(Vector3 p)
        {
            float y=BaseHeight(p);
            p.y=0;
            foreach(var site in pavements)
            {
                if(!site.area.Contains(p))continue;
                // Cached only for static kerbs. Exact contact below still
                // uses the real oriented collider after the broad test.
                foreach(var (box,bounds) in site.boxes)
                {
                    float top=bounds.max.y;
                    if(top<=y)continue;
                    p.y=top;
                    if(bounds.SqrDistance(p)<.000001f && (box.ClosestPoint(p)-p).sqrMagnitude<.000001f)y=top;
                }
                break;
            }
            return y;
        }

        static bool In(float value,float low,float high)=>value>=low && value<=high;
        static bool Neighbor(Vector3 p,float x,float front)=>Mathf.Abs(p.x-x)<=7.2f && In(p.z,front,front+8);
        static bool SideDrive(Vector3 p,float x,float z)=>In(p.x,x-6.64f,x-1.42f) && In(p.z,WalkFront,z);

        internal static bool IsRamp(Vector3 p)=>In(p.x,LaunchStart,LaunchEnd) && In(p.z,LaunchZ-LaunchHalfWidth,LaunchZ+LaunchHalfWidth);
        internal static bool RampSurface(Vector3 p,out float height,out Vector3 uphill)=>LaunchRamp.Surface(p,out height,out uphill);
        const float StepLimit=.235f;
        static RaycastHit[] supportHits=new RaycastHit[12];

        // Test the whole obstacle, not just the point of contact. The bottom of
        // a wall or a suspended bumper must never become a low step. Gameplay
        // and collision queries use the same height limit relative to the road.
        static bool CanClimb(Bounds bounds,float road)
            =>bounds.max.y<=road+StepLimit+.0001f && bounds.min.y<=road+.10f;

        internal static float WheelHeight(Vector3 p)=>WheelHeight(p,.335f);
        internal static float WheelHeight(Vector3 p,float radius)
        {
            if(RampSurface(p,out float deck,out _))return deck;
            return ContactHeight(p,radius);
        }

        internal static float BodyHeight(Vector3 p,float radius=0)
        {
            // A corner outside the ramp can swing under the high lip. Do not
            // teleport it to the deck while the actual chassis hits the wall.
            if(RampSurface(p,out float deck,out _) && p.y>=deck-.40f)return deck;
            return ContactHeight(p,radius);
        }

        // The airborne solver works in the contact plane, not in a fixed
        // horizontal plane. Only the ramp and raised school lot can exceed
        // the street-wide upper bound, so skip casts high over the desert.
        internal static bool BodySurface(Vector3 p,float radius,out float height,out Vector3 normal)
        {
            if(RampSurface(p,out float deck,out var grade) && p.y>=deck-.40f)
            {
                normal=(Vector3.up-grade).normalized;
                height=deck+radius*(1/normal.y-1);
                return true;
            }
            normal=Vector3.up;
            height=0;
            if(p.y>.28f && (!SchoolGround.NearGrade(p) || p.y>RoadHeight(p)+StepLimit+.025f))return false;
            height=ContactHeight(p,radius);
            return true;
        }

        static float ContactHeight(Vector3 p,float radius)
        {
            // Cast down from above the highest permitted step, even if a
            // rotating hull has already penetrated a few centimetres. Sweeping
            // the tyre sphere gives the correct circular rise at a kerb corner,
            // including diagonal edges, narrow parking stops and sloped faces.
            float road=RoadHeight(p);
            const float lift=StepLimit+.025f;
            p.y=road+lift+radius;
            int count;
            do
            {
                count=radius>0
                    ? Physics.SphereCastNonAlloc(p,radius,Vector3.down,supportHits,lift,1,QueryTriggerInteraction.Ignore)
                    : Physics.RaycastNonAlloc(p,Vector3.down,supportHits,lift,1,QueryTriggerInteraction.Ignore);
                if(count<supportHits.Length)break;
                supportHits=new RaycastHit[supportHits.Length*2];
            }while(true);
            float height=road;
            for(int i=0;i<count;i++)
            {
                ref readonly var hit=ref supportHits[i];
                if(hit.distance<=0 || hit.normal.y<.15f)continue;
                var bounds=hit.collider.bounds;
                // PhysX sweeps near the edge of a kilometre-wide slab can
                // report support above its top. A rolling tyre's bottom
                // cannot rest above the highest point of the supporting shape.
                float foot=Mathf.Min(road+lift-hit.distance,bounds.max.y);
                if(foot>height+.0001f && CanClimb(bounds,road))height=foot;
            }
            return height;
        }

        static float BaseHeight(Vector3 p)
        {
            if(RampSurface(p,out float deck,out _))return deck;
            return RoadHeight(p);
        }

        static float RoadHeight(Vector3 p)
        {
            if(FuelStations.OnLot(p))return -.039f;
            if(SchoolGround.TryGrade(p,out var schoolGrade))return schoolGrade;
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

        // Sample at each tyre, independently of the effect masks. A road
        // crossing or a forecourt takes precedence over an adjacent verge.
        internal static RoadCompound TyreSurface(Vector3 p)
        {
            if(IsRamp(p) || RoadNetwork.IsPaved(p) || CityBuildings.IsPavedLandmark(p))
                return RoadCompound.Pavement;
            if(JesseHouseSite.AuthoredParcel(p))
                return JesseLawn(JesseHouseSite.Centre-p)?RoadCompound.Grass:RoadCompound.Pavement;

            // FtGravel beds and poured driveways from SourceArt/Recipes/front.py.
            if(In(p.x,West,East) && In(p.z,-29.65f,27))
            {
                if(p.z<=WalkFront || SideDrive(p,-15.27f,-5.83f) || SideDrive(p,30.58f,-5.17f) ||
                   Neighbor(p,-15.27f,-5.83f) || Neighbor(p,30.58f,-5.17f))return RoadCompound.Pavement;
                if(!In(p.x,LotW,LotE))return RoadCompound.Gravel;
                if(p.z>LotN)return RoadCompound.Sand;
                if(p.x<2.95f && p.z< -5.08f || p.x<4.66f && p.z< -9.22f || p.x>10 && p.z< -3.24f)
                    return RoadCompound.Gravel;
                return RoadCompound.Pavement;
            }
            if(In(p.x,-65,65) && In(p.z,-80,-29.65f) || RoadNetwork.WithinVerge(p))
                return RoadCompound.Gravel;
            return RoadCompound.Sand;
        }

        static bool JesseLawn(Vector3 local)
        {
            // Parcel faces north. Exclude the sidewalk, house, courtyard and
            // full garage approach before checking the curved pedestrian walks.
            float x=local.x,z=local.z;
            if(z<=-10.65f || In(x,11.85f,18.45f) && z<=3.76f ||
               In(x,-6.08f,6.76f) && In(z,-3.48f,10.85f) ||
               In(x,-9.35f,-6.08f) && In(z,4.5f,10.85f) ||
               In(x,6.76f,9.26f) && In(z,.1f,6.39f) ||
               In(x,9.38f,11.75f) && In(z,3.3f,6.05f))return false;
            if(z>3.3f)return true;
            var point=new Vector2(x,z);
            // Cubic control points and half widths from author_landscape.py.
            bool OnWalk(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float radius)
            {
                if(z<a.y-radius || z>d.y+radius)return false;
                var previous=a;
                for(int i=1;i<=8;i++)
                {
                    float t=i*.125f,u=1-t;
                    var end=a*(u*u*u)+b*(3*u*u*t)+c*(3*u*t*t)+d*(t*t*t);
                    var offset=point-previous;
                    var segment=end-previous;
                    float f=Mathf.Clamp01(Vector2.Dot(offset,segment)/segment.sqrMagnitude);
                    if((offset-segment*f).sqrMagnitude<=radius*radius)return true;
                    previous=end;
                }
                return false;
            }
            if(x< -6)return !OnWalk(new(-10.65f,-10.65f),new(-12.2f,-6.8f),new(-9.1f,-2.05f),new(-6.4f,-1.55f),.525f);
            if(x<9)return !OnWalk(new(3.35f,-10.65f),new(2.75f,-8.6f),new(-4.65f,-7),new(-4.87f,-3.4f),.615f);
            return !OnWalk(new(9.83f,-10.65f),new(9.96f,-8.45f),new(9.54f,-6.22f),new(9.8f,-3.59f),.48f) &&
                   !OnWalk(new(9.8f,-3.59f),new(9.8f,-1.44f),new(10.9f,.05f),new(10.77f,3.3f),.46f);
        }

        // Dry dust is reserved for the open desert and gravel shoulders. The
        // authored street, sidewalk, residence lot, pool and neighboring driveways
        // stay clean, so the effect never reads as a road/indoor fog layer.
        internal static bool IsDustSurface(Vector3 p)=>IsDustSurface(p,false);

        internal static bool IsDustSurface(Vector3 p,bool includeShoulders)
        {
            if(IsRamp(p))return false;
            if(!In(p.x,-Limit,Limit) || !In(p.z,-Limit,Limit))return false;
            if(CityBuildings.IsPavedLandmark(p))return false;
            if(includeShoulders?RoadNetwork.TryHeight(p,out _):RoadNetwork.IsPaved(p))return false;
            if(JesseHouseSite.AuthoredParcel(p))return false; // no desert dust on this real house, lawn and paving
            if(In(p.x,West,East) && In(p.z,-29.65f,WalkFront))return false;
            if(In(p.x,LotW,LotE) && In(p.z,WalkFront,LotN))return false;
            if(Neighbor(p,-15.27f,-5.83f) || Neighbor(p,30.58f,-5.17f) ||
               SideDrive(p,-15.27f,-5.83f) || SideDrive(p,30.58f,-5.17f))return false;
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
            RegisterVehicle(vehicle);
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
            CachePavement(buildings.Root);
            districts=new DistrictVisibility(buildings.Root);
            launch=new LaunchRamp(ground.transform);

            var chunks=new Dictionary<(int x,int z),DesertChunk>();
            void Slab(float x0,float x1,float z0,float z1,float y)
            {
                var b=ground.AddComponent<BoxCollider>();
                b.center=new Vector3((x0+x1)*.5f,y-.25f,(z0+z1)*.5f);
                b.size=new Vector3(x1-x0,.5f,z1-z0);
            }
            void Sand(float x0,float x1,float z0,float z1)
            {
                // Keep every original 200m visual cell, its winding and world-space
                // UVs. Only group its renderer by a coarse spatial tile. The physical
                // slab remains one box over this exact rectangle.
                const float Cell=200f;
                for(float x=x0;x<x1;x+=Cell)
                {
                    float nx=Mathf.Min(x+Cell,x1);
                    for(float z=z0;z<z1;z+=Cell)
                    {
                        float nz=Mathf.Min(z+Cell,z1);
                        SchoolGround.Carve(x,nx,z,nz,VisualCell);
                    }
                }
                SchoolGround.Carve(x0,x1,z0,z1,(a,b,c,d)=>Slab(a,b,c,d,Desert));
            }
            void VisualCell(float x,float nx,float z,float nz)
            {
                var key=TerrainTile((x+nx)*.5f,(z+nz)*.5f);
                if(!chunks.TryGetValue(key,out var chunk))
                {chunk=new DesertChunk();chunks.Add(key,chunk);}
                int i=chunk.verts.Count;
                void Vertex(Vector3 v){chunk.verts.Add(v);chunk.uv.Add(new Vector2(v.x,v.z)*.53f);}
                Vertex(new Vector3(x,Desert,z));Vertex(new Vector3(x,Desert,nz));
                Vertex(new Vector3(nx,Desert,nz));Vertex(new Vector3(nx,Desert,z));
                chunk.indices.Add(i);chunk.indices.Add(i+1);chunk.indices.Add(i+2);
                chunk.indices.Add(i);chunk.indices.Add(i+2);chunk.indices.Add(i+3);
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
            var sand=Resources.Load<Material>("Horizon/Arroyo");
            if(!sand)sand=GameObject.Find("Backyard__YSand").GetComponent<Renderer>().sharedMaterial;
            // Preserve the unsplit renderer's probe sampling origin at the centre
            // of the 25km surface rather than moving it to each new chunk's bounds.
            var anchor=new GameObject("Open desert probe anchor").transform;
            anchor.SetParent(ground.transform,false);
            anchor.localPosition=new Vector3(0,Desert,0);
            int totalVertices=0,totalTriangles=0;
            var fingerprint=VerifyTerrainGeometry?new TerrainStreamFingerprint():null;
            // MeshCollider adopts a sibling MeshFilter at creation time.
            // Create the curb collider before releasing any desert mesh data.
            var driveway=ground.AddComponent<MeshCollider>();
            foreach(var entry in chunks)
            {
                var chunk=entry.Value;
                string label=$"Open desert {entry.Key.x},{entry.Key.z}";
                var mesh=new Mesh{name=label,indexFormat=chunk.verts.Count>65534?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(chunk.verts);mesh.SetUVs(0,chunk.uv);mesh.SetTriangles(chunk.indices,0);
                mesh.RecalculateNormals();mesh.RecalculateTangents();
                desertMeshes.Add(mesh);
                var obj=desertMeshes.Count==1?ground:new GameObject(label);
                if(obj!=ground)obj.transform.SetParent(ground.transform,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;
                var surface=obj.AddComponent<MeshRenderer>();
                surface.sharedMaterial=sand;surface.probeAnchor=anchor;
                surface.shadowCastingMode=ShadowCastingMode.Off;
                totalVertices+=mesh.vertexCount;totalTriangles+=(int)mesh.GetIndexCount(0)/3;
                fingerprint?.Add(mesh);
                // Terrain collision uses slabs. No CPU vertex reader remains.
                mesh.UploadMeshData(true);
            }
            if(Probe.Active)Debug.Log($"ABQ TERRAIN renderChunks={desertMeshes.Count} vertices={totalVertices} triangles={totalTriangles}");
            if(fingerprint!=null)
                Debug.Log($"ABQ TERRAIN FINGERPRINT faces={fingerprint.Faces} sum={fingerprint.Sum:x16} xor={fingerprint.Xor:x16}");

            Slab(-65,65,-80,-29.65f,Desert);
            Slab(West,East,-29.65f,Far,-.022f);Slab(West,East,Far,-17.92f,-.095f);
            Slab(West,East,-17.92f,Curb,-.085f);
            Slab(West,4.09f,Curb,-17.28f,0);Slab(10.57f,East,Curb,-17.28f,0);
            rampMesh=new Mesh{name="Lowered driveway curb"};
            rampMesh.vertices=new[]{new Vector3(4.09f,-.08f,Curb),new Vector3(4.09f,0,-17.28f),
                new Vector3(10.57f,0,-17.28f),new Vector3(10.57f,-.08f,Curb)};
            rampMesh.triangles=new[]{0,1,2,0,2,3};
            driveway.sharedMesh=rampMesh;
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

        internal void RegisterVehicle(Transform vehicle)
        {
            var hulls=vehicle.GetComponents<BoxCollider>();
            if(hulls.Length>0)vehicleHulls.Add(hulls);
        }

        internal static bool CanStand(Vector3 p)
        {
            if(!In(p.x,-Limit+.36f,Limit-.36f)||!In(p.z,-Limit+.36f,Limit-.36f))return false;
            Physics.SyncTransforms();
            return !Physics.CheckCapsule(p+Vector3.up*.39f,p+Vector3.up*1.52f,.275f,1|(1<<9),QueryTriggerInteraction.Ignore);
        }

        internal static bool PoolSupports(float wheelbase,float halfTrack,Vector3 to,Quaternion next,float axleMidpoint)
        {
            float reach=halfTrack+wheelbase*.5f+Mathf.Abs(axleMidpoint);
            if(In(to.x,-reach,18+reach) && In(to.z,4-reach,22+reach))
            {
                // The pool is an actual hole in the deck, never an invisible drivable plane.
                Vector3 axle=next*Vector3.forward*(wheelbase*.5f),track=next*Vector3.right*halfTrack;
                for(int i=0;i<4;i++)
                {
                    var wheel=to+next*Vector3.forward*axleMidpoint+(i%2==0?track:-track)+(i<2?axle:-axle);
                    if(!In(wheel.x,0,18) || !In(wheel.z,4,22))continue;
                    wheel.y=RoadHeight(wheel);
                    if(!Physics.Raycast(wheel+Vector3.up*.35f,Vector3.down,out var support,.85f,1,QueryTriggerInteraction.Ignore) ||
                        support.collider.name=="Detail Pool rim")return false;
                }
            }
            return true;
        }

        // Candidate pose each short vehicle substep. Keep both real chassis hulls (wheel clearance
        // and orientation), ignore the vehicle/player's own layers, and report a real obstacle contact.
        // No nonzero contact normal is invented for the world perimeter or unsupported water.
        internal bool BlocksCar(BoxCollider[] hulls,float wheelbase,float halfTrack,Vector3 from,Quaternion oldRotation,Vector3 to,Quaternion next,
                                out Vector3 hitPoint,out Vector3 hitNormal,out Transform hitVehicle,float axleMidpoint=0)
        {
            hitPoint=to;hitNormal=Vector3.zero;hitVehicle=null;
            float halfWidth=.94f,halfLength=2.30f,top=1.75f;
            foreach(var hull in hulls)
            {
                var middle=hull.center;
                var size=hull.size;
                (halfWidth,halfLength)=VehicleWorldPolicy.ExtendEnvelope(halfWidth,halfLength,middle,size);
                top=Mathf.Max(top,middle.y+size.y*.5f);
            }
            Vector3 side=next*Vector3.right*halfWidth, nose=next*Vector3.forward*halfLength;
            var roof=next*Vector3.up*(top*.5f);
            var centre=to+roof;
            if(Mathf.Abs(centre.x)+Mathf.Abs(roof.x)+Mathf.Abs(side.x)+Mathf.Abs(nose.x)>=Limit ||
               Mathf.Abs(centre.z)+Mathf.Abs(roof.z)+Mathf.Abs(side.z)+Mathf.Abs(nose.z)>=Limit)return true;
            if(!PoolSupports(wheelbase,halfTrack,to,next,axleMidpoint))return true;
            // The broad phase rotates with the chassis. An upright query above
            // the pivot would miss walls beside a rolling or inverted roof.
            var extent=new Vector3(halfWidth,top*.5f,halfLength)+Vector3.one*.015f;
            int count;
            while((count=Physics.OverlapBoxNonAlloc(centre,extent,candidates,next,1,QueryTriggerInteraction.Ignore))==candidates.Length)
                candidates=new Collider[candidates.Length*2];
            float road=RoadHeight(to);
            for(int i=0;i<count;i++)
            {
                var other=candidates[i];
                if(other.gameObject==ground || CanClimb(other.bounds,road))continue;
                if(other==launch.Deck && !LaunchRamp.ApproachingWall(from,to))continue;
                other.transform.GetPositionAndRotation(out var pos,out var rot);
                foreach(var hull in hulls)
                {
                    if(!Physics.ComputePenetration(hull,to,next,other,pos,rot,out var normal,out float depth))continue;
                    if(Physics.ComputePenetration(hull,from,oldRotation,other,pos,rot,out _,out float oldDepth)
                        && depth<=oldDepth)continue; // allow backing out of contact
                    var mid=to+next*hull.center;
                    var near=other is MeshCollider mesh && !mesh.convex
                        ? other.ClosestPointOnBounds(mid):other.ClosestPoint(mid);
                    hitPoint=CrashProfile.Contact(mid,hull.size*.5f,next,normal,near);
                    hitNormal=normal;
                    return true;
                }
            }
            // Registered vehicle roots are kinematic. Compare their current
            // transforms directly rather than rely on a stale physics broadphase.
            float radius=Mathf.Sqrt(halfWidth*halfWidth+halfLength*halfLength+top*top);
            foreach(var otherVehicle in vehicleHulls)
            {
                if(otherVehicle.Length==0 || !otherVehicle[0] || otherVehicle[0].transform==hulls[0].transform)continue;
                // Include the RV's tall roof when either vehicle is on its side.
                if((otherVehicle[0].transform.position-to).sqrMagnitude>(radius+6.5f)*(radius+6.5f))continue;
                foreach(var other in otherVehicle)
                {
                    if(!other || !other.enabled)continue;
                    other.transform.GetPositionAndRotation(out var pos,out var rot);
                    foreach(var hull in hulls)
                    {
                        if(!Physics.ComputePenetration(hull,to,next,other,pos,rot,out var normal,out float depth))continue;
                        if(Physics.ComputePenetration(hull,from,oldRotation,other,pos,rot,out _,out float oldDepth) && depth<=oldDepth)continue;
                        Vector3 local=other.transform.InverseTransformPoint(to+next*hull.center)-other.center;
                        Vector3 half=other.size*.5f;
                        local=new Vector3(Mathf.Clamp(local.x,-half.x,half.x),Mathf.Clamp(local.y,-half.y,half.y),Mathf.Clamp(local.z,-half.z,half.z));
                        var near=other.transform.TransformPoint(other.center+local);
                        hitPoint=CrashProfile.Contact(to+next*hull.center,hull.size*.5f,next,normal,near);
                        hitNormal=normal;hitVehicle=other.transform;
                        return true;
                    }
                }
            }
            return false;
        }

        public void Dispose()
        {
            pavements.Clear();
            districts?.Dispose();
            launch?.Dispose();
            buildings?.Dispose();
            roads?.Dispose();
            foreach(var col in disabled)if(col)col.enabled=true;
            foreach(var f in floors)if(f.box){f.box.size=f.size;f.box.center=f.centre;}
            if(ground)Object.Destroy(ground);if(obstacles)Object.Destroy(obstacles);
            foreach(var mesh in desertMeshes)if(mesh)Object.Destroy(mesh);
            desertMeshes.Clear();if(rampMesh)Object.Destroy(rampMesh);
        }
    }
}
