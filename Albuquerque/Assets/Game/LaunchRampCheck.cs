#if UNITY_EDITOR
using System;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ABQ
{
    // Batch-only. Build the runtime street in a disposable scene, never save it.
    public static class LaunchRampCheck
    {
        // Isolated lip regression. Drive the same contact solver as Fly
        // without loading the complete street or unrelated audio banks.
        public static void RunLip()
        {
            foreach(bool pickup in new[]{false,true})
            foreach(bool side in new[]{false,true})
            foreach(float speed in new[]{.02f,.3f,1f,3f,5f,8f,23f})
            {
                var axis=side?Vector3.forward:Vector3.right;
                var rotation=Quaternion.LookRotation(axis);
                var lip=new Vector3(Street.LaunchEnd-(side?2:0),0,
                    Street.LaunchZ+(side?Street.LaunchHalfWidth:0));
                if(!LaunchRamp.Surface(lip,out float top,out var grade))
                    throw new Exception($"Missing edge surface {lip:F6} side={side} region={LaunchRamp.Region(lip.x)} expected {LaunchRamp.Sites[0].World(20):F6}");
                lip.y=top;
                float length=pickup?2.63f:2.45f;
                float halfBase=pickup?1.49f:1.375f;
                float sag=LaunchRamp.Overhang(lip,rotation,halfBase,speed);
                if(!side && speed<1 && sag<.08f)throw new Exception("Unsupported axle stayed rigid");
                var velocity=axis*speed;
                float vertical=Vector3.Dot(velocity,grade);
                var point=lip+axis*.001f+Vector3.up*(Vector3.Dot(grade,axis)*.001f-sag);
                var edge=new LaunchRamp.Edge(point,grade,sag,halfBase);
                const float h=1f/120,gravity=9.81f;
                bool clear=false;
                for(int i=1;i<=360;i++)
                {
                    point+=velocity*h+Vector3.up*((vertical-gravity*h*.5f)*h);
                    vertical-=gravity*h;
                    if(!edge.Support(ref point,ref velocity,ref vertical,rotation,length,1.02f,h,gravity,out var plane))
                    {
                        clear=Vector3.Dot(point-lip,axis)>=length-.001f;
                        if(speed>=8 && (Mathf.Abs(velocity.magnitude-speed)>.001f ||
                            Mathf.Abs(vertical-(Vector3.Dot(axis*speed,grade)-i*h*gravity))>.001f))
                            throw new Exception("Unexpected launch impulse");
                        break;
                    }
                    float clearance=point.y-top-Vector3.Dot(plane,point-lip);
                    if(!float.IsFinite(clearance) || clearance<-.092f || point.y<0)
                        throw new Exception($"Ramp overlap at {point} (speed {speed}, side {side})");
                }
                if(!clear)throw new Exception($"Ramp snag (pickup {pickup}, side {side}, speed {speed})");
                if(!LaunchRamp.ApproachingWall(lip+axis*4-Vector3.up*2,lip+axis*3-Vector3.up*2))
                    throw new Exception("Ramp wall lost its collision from below");
            }
            Debug.Log("ABQ ramp lip passed: 28 end/side exits, slow tip, ballistic speed and wall approach");
        }

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run in a separate batch editor");
            RunLip();
            EditorSceneManager.OpenScene("Assets/WhiteResidence.unity");
            var test = new GameObject("Lower hull clearance") { layer = 9 };
            var box = test.AddComponent<BoxCollider>();
            var world = new Street(test.transform);
            var hull = new[] { box };
            Physics.SyncTransforms();
            var pump = new Vector3(267, -.039f, 338);
            if (!FuelStations.OnLot(pump) || !FuelStations.NearPump(pump) ||
                Mathf.Abs(Street.WheelHeight(pump)-pump.y)>.005f ||
                PiermontDistrict.Sample(pump,out _,out _) || !RoadNetwork.IsPaved(pump+Vector3.back*13))
                throw new Exception("Sol Mesa approach or fuel interaction is disconnected");
            foreach(var site in LaunchRamp.Sites)
            {
                var deck=GameObject.Find(site.Name+"/Launch ramp deck").GetComponent<MeshCollider>();
                foreach(float x in new[]{-245f,-1,site.Last+12})
                {
                    var point=site.World(x);
                    if(PiermontDistrict.Sample(point,out _,out _) || !LaunchRamp.OnPad(point) ||
                        Mathf.Abs(Street.WheelHeight(point)-LaunchRamp.Base)>.005f)
                        throw new Exception("Ramp is disconnected from the apron at "+point);
                }
                for(int i=0;i<40;i++)foreach(float side in new[]{-2.45f,0,2.45f})
                {
                    var point=site.World(.25f+.5f*i,side);
                    if(!deck.Raycast(new Ray(point+Vector3.up*8,Vector3.down),out var hit,10) ||
                        Mathf.Abs(hit.point.y-Street.Height(point))>.003f)
                        throw new Exception("Ramp collider mismatch at "+point);
                }
            }
            foreach (bool pickup in new[]{ false, true })
            {
                box.center = pickup ? new Vector3(0,.52f,-.065f) : new Vector3(0,.55f,0);
                box.size = pickup ? new Vector3(1.83f,.80f,5.08f) : new Vector3(1.86f,.91f,4.52f);
                Physics.SyncTransforms();
                void Sweep(Vector3 start,Vector3 delta,int count,float heading)
                {
                    var q = Quaternion.Euler(0,heading,0);
                    var before = start;
                    before.y = Street.Height(before);
                    for (int i=1;i<=count;i++)
                    {
                        var after = start + i*delta;
                        after.y = Street.Height(after);
                        if(world.BlocksCar(hull, pickup ? 2.98f : 2.75f,.794f,before,q,after,q,out var hit,out _,out _))
                            throw new Exception($"Blocked pickup={pickup} at {after} by obstacle at {hit}");
                        before=after;
                    }
                }
                foreach(var site in LaunchRamp.Sites)
                {
                    Sweep(site.World(-251),Vector3.right*.2f,1355,90);
                    Sweep(site.World(site.Last+4),Vector3.right*.25f,684,90);
                    Sweep(site.World(224,13.4f),Vector3.left*.5f,948,270);
                }
                Sweep(new Vector3(16,0,-22),Vector3.forward*.05f,100,0);
            }
            foreach (var group in new[]{("Vehicle",23),("Steps",32),("LCR",7)})
            {
                var clips=Resources.LoadAll<AudioClip>(group.Item1);
                if (clips.Length!=group.Item2) throw new Exception("Unexpected clip count for "+group.Item1);
                foreach(var clip in clips)
                    if(clip.frequency!=48000 || clip.channels!=1 || clip.samples<1000)
                        throw new Exception("Invalid import "+clip.name);
            }
            Debug.Log("ABQ CHECK passed: 480 ramp samples, both lower hulls at four approaches, landings, return lanes and house curb, 62 mono clips");
        }
    }
}
#endif
