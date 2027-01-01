using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed partial class Car
    {
        internal void CourseApproach(Vector3 at,float velocity=0)
        {
            if(!Probe.Active)return;
            ImpactFixture(at,velocity);
            if(Condition<1 || DentedParts>0)Repair(ServicePart.All);
            ImpactFixture(at,velocity);
            state=State.Driving;
            Running=true;unattended=false;direction=gear=1;
        }
        internal void CourseThrottle(float dt,float steer=0,float throttle=1)
        {
            if(Probe.Active)Dynamics(new Vector2(steer,throttle),false,dt);
        }
        internal void CoursePark()
        {
            if(!Probe.Active)return;
            Power(false);state=State.Parked;
            ImpactFixture(new Vector3(-7040,0,-5800),0);
        }
    }

    public sealed partial class Probe
    {
        IEnumerator CourseRoute()
        {
            walker.enabled=false;
            GetComponent<CharacterController>().enabled=false;
            walker.Flow.Manual=walker.Crowd.Manual=true;
            walker.Flow.Reset();walker.Crowd.Reset();
            var cam=walker.view;
            var world=walker.MesaCar.World;
            const float dt=1f/60;
            int launches=0;
            for(int i=0;i<LaunchRamp.Sites.Length;i++)
            {
                var s=LaunchRamp.Sites[i];
                Vector3 At(float x,float y,float z)=>s.World(x,z)+Vector3.up*y;
                void Light(int minute)
                {
                    transform.position=At(-12,.01f,-11);
                    walker.Sky.Advance(minute,transform.position,1);
                    Physics.SyncTransforms();
                }
                IEnumerator Photo(string title,Vector3 eye,Vector3 target,float fov)
                {
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                    cam.fieldOfView=fov;
                    HDCamera.GetOrCreate(cam).Reset();
                    world.UpdateDistricts(cam,eye,false,false);
                    yield return CaptureActualCamera(title+i);
                }
                Light(848);
                yield return Photo("View",At(-38,3.54f,-1.34f),At(6,1.66f,0),43);
                yield return Photo("Cargo",At(s.Last+12,7,-13),At(s.Last-5,1.93f,0),44);
                yield return Photo("Yard",At(54,22,-39),At(12,1,1),37);
                if(i==0)
                {
                    yield return Photo("Sign",At(-237,1.62f,-3.9f),At(-229,1.18f,-4.9f),35);
                    yield return Photo("Steel",At(10,1.7f,-6.8f),At(15,1.63f,-1.5f),46);
                    yield return Photo("Edge",At(6,1.904f,.8f),At(11,1.851f,0),50);
                    Light(10);
                    yield return Photo("Dark",At(-31,3.11f,-2),At(5,1,0),42);
                    Light(848);
                }
                foreach(var car in walker.Vehicles)
                {
                    car.CourseApproach(s.World(-251));
                    bool fly=false,land=false,shot=false;
                    float air=0,apex=0,run=0,v=0,z=0;
                    for(int t=0;t<27*60;t++)
                    {
                        car.CourseThrottle(dt);
                        var p=car.Position;
                        z=Mathf.Max(z,Mathf.Abs(p.z-s.Z));
                        if(car.Airborne)
                        {
                            if(!fly){fly=true;v=car.Speed;}
                            air+=dt;apex=Mathf.Max(apex,p.y);
                            if(!shot && p.x>=s.Start+33)
                            {
                                shot=true;
                                yield return Photo(car.IsJesse?"Camino":"Mesa",p+new Vector3(8.15f,3.175f,-9.6f),
                                    p-Vector3.up*1.215f,47);
                            }
                        }
                        else if(fly && !land)
                        {
                            land=true;run=p.x-s.End;
                        }
                        if(land && (!car.Airborne && p.x>s.End+run+14 || car.OnSide) ||
                           fly && p.x>s.Start+250 || t>85 && car.Speed<.15f && !car.Airborne)break;
                    }
                    Debug.Log($"ABQ COURSE launch={i} car={car.DisplayName} speed={v*3.6f:F1} air={air:F2} apex={apex:F2} jump={run:F2} side={z:F2} x={car.Position.x-s.Start:F1} condition={car.Condition:F2} up={car.Root.up.y:F2}");
                    Check(land && !car.OnSide && car.Root.up.y>.86f && air>1 &&
                        run+20>s.Last+1 && z<4 && car.Position.x<s.Start+260,"jump and landing "+i+" "+car.DisplayName);
                    launches++;
                    car.CoursePark();
                }
                // Independent downward casts check that a short jump hits real freight.
                float highest=-1;
                for(float x=24;x<s.Last;x+=.241f)
                for(int row=-2;row<=2;row++)
                    if(Physics.Raycast(At(x,10,row*1.416f),Vector3.down,out var hit,13,1,QueryTriggerInteraction.Ignore))
                        highest=Mathf.Max(hit.point.y,highest);
                if(i==1)
                    for(int reel=0;reel<4;reel++)
                        Check(Physics.Raycast(At(34.75f,10,(reel-1.5f)*2.832f),Vector3.down,out var top,
                            12,1,QueryTriggerInteraction.Ignore) && top.point.y>3.7f && top.point.y<4.2f,
                            "cable reel "+reel+" at "+top.point);
                Check(highest>3.7f && highest<5.55f,"obstacle height "+i+" "+highest);
            }
            var marker=LaunchRamp.Sites[0].World(-74,5.913f);
            var mesa=walker.MesaCar;
            mesa.CourseApproach(marker-Vector3.right*6,11);
            for(int t=0;t<64;t++)mesa.CourseThrottle(dt);
            Check(mesa.Position.x>marker.x+2 && !Physics.CheckSphere(marker+Vector3.up*.51f,.12f,1),
                "street drum breaks away on impact");
            mesa.CoursePark();
            Debug.Log($"ABQ COURSE complete. Passed = {!failed}; launches={launches}; evidence={folder}");
            Application.Quit(failed?1:0);
        }
    }
}
