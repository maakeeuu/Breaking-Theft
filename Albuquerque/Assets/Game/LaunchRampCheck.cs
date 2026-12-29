#if UNITY_EDITOR
using System;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ABQ
{
    // Batch-only. Build the runtime street in a disposable scene, never save it.
    public static class LaunchRampCheck
    {
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run in a separate batch editor");
            EditorSceneManager.OpenScene("Assets/WhiteResidence.unity");
            var test = new GameObject("Lower hull clearance") { layer = 9 };
            var box = test.AddComponent<BoxCollider>();
            var world = new Street(test.transform);
            var hull = new[] { box };
            Physics.SyncTransforms();
            var deck = GameObject.Find("Launch ramp deck").GetComponent<MeshCollider>();
            var pump = new Vector3(267, -.039f, 338);
            if (!FuelStations.OnLot(pump) || !FuelStations.NearPump(pump) ||
                Mathf.Abs(Street.WheelHeight(pump)-pump.y)>.005f ||
                PiermontDistrict.Sample(pump,out _,out _) || !RoadNetwork.IsPaved(pump+Vector3.back*13))
                throw new Exception("Sol Mesa approach or fuel interaction is disconnected");
            foreach (float x in new[]{ Street.LaunchStart-1, Street.LaunchEnd+15 })
            {
                var point = new Vector3(x,0,Street.LaunchZ);
                if (PiermontDistrict.Sample(point,out _,out _) ||
                    !RoadNetwork.TryHeight(point,out float road) || Mathf.Abs(Street.WheelHeight(point)-road)>.005f)
                    throw new Exception("Ramp is disconnected from the frontage road at "+point);
            }
            for (int i=0; i<=38; ++i)
            {
                var point = new Vector3(Street.LaunchStart+.25f+.5f*i, 0, Street.LaunchZ);
                if (!deck.Raycast(new Ray(point + Vector3.up*8,Vector3.down),out var hit,10) ||
                    Mathf.Abs(hit.point.y-Street.Height(point))>.003f)
                    throw new Exception("Ramp collider mismatch at "+point);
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
                Sweep(new Vector3(Street.LaunchStart-83,0,Street.LaunchZ),Vector3.right*.2f,515,90);
                Sweep(new Vector3(Street.LaunchEnd+15,0,Street.LaunchZ),Vector3.right*.25f,276,90);
                Sweep(new Vector3(16,0,-22),Vector3.forward*.05f,100,0);
            }
            foreach (var group in new[]{("Vehicle",22),("Steps",32),("LCR",7)})
            {
                var clips=Resources.LoadAll<AudioClip>(group.Item1);
                if (clips.Length!=group.Item2) throw new Exception("Unexpected clip count for "+group.Item1);
                foreach(var clip in clips)
                    if(clip.frequency!=48000 || clip.channels!=1 || clip.samples<1000)
                        throw new Exception("Invalid import "+clip.name);
            }
            Debug.Log("ABQ CHECK passed: ramp mesh, both lower hulls at approach, landing and house curb, 61 mono clips");
        }
    }
}
#endif
