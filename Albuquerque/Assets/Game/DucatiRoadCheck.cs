#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEditor.SceneManagement;

namespace ABQ
{
    // One deterministic PhysX exercise of the actual prefab. Runs only in a
    // batch editor, without changing a saved scene, player profile or clock.
    public sealed partial class Ducati848Vehicle
    {
        public static void CheckRoad()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Run the road check in a batch editor");
            var log=new StringBuilder("run,t,speed,lean,pitch,yaw,x,y,z,vertical,rate,lift,front,rear,slide,fallen,grip,heading,gear\n");
            var old=Physics.simulationMode;
            var failures=new System.Collections.Generic.List<string>();
            void Need(bool condition,string name){if(!condition)failures.Add(name);}
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Physics.simulationMode=SimulationMode.Script;
            try
            {
                var road=new GameObject("Road check");
                var slab=road.AddComponent<BoxCollider>();
                slab.center=new Vector3(525,-.54f,320);slab.size=new Vector3(1050,1,700);
                var b=Instantiate(Resources.Load<GameObject>("Vehicles/Ducati848")).GetComponent<Ducati848Vehicle>();
                if(!b.rb)b.Awake();
                var dt=Time.fixedDeltaTime;
                float age=0;
                float Pitch()=>Mathf.Asin(Mathf.Clamp(b.transform.forward.y,-1,1))*Mathf.Rad2Deg;
                void Step(string run,Controls c)
                {
                    b.SetControl(c);b.ConsumeEdges();
                    b.FixedUpdate();
                    Physics.Simulate(dt);age+=dt;
                    var p=b.rb.position;
                    var w=Quaternion.Inverse(b.rb.rotation)*b.rb.angularVelocity;
                    float heading=Quaternion.LookRotation(b.FlatForward).eulerAngles.y;
                    log.Append(FormattableString.Invariant($"{run},{age:F3},{b.PlanarSpeed:F3},{b.Lean:F3},{Pitch():F3},{b.transform.eulerAngles.y:F3},{p.x:F3},{p.y:F3},{p.z:F3},{b.rb.linearVelocity.y:F3},{w.x:F3},{b.lift:F2},{(b.FrontGround?1:0)},{(b.RearGround?1:0)},{b.slide:F2},{(b.Fallen?1:0)},{b.RearGrip:F2},{heading:F2},{b.Gear}\n"));
                }
                void Start(float speed,float x=408,float z=320)
                {
                    b.Park(new Vector3(x,-.025f,z),90);
                    b.StartRide(74.5f);
                    age=0;
                    for(int i=0;i<60;i++)Step("start",default);
                    b.rb.linearVelocity=speed*Vector3.right;age=0;
                    Need(b.Running && b.FrontGround && b.RearGround,"engine and wheel support");
                }
                Start(8);
                float rise=10,peak=0,land=10;int rearFrames=0;
                for(int i=0;i<160;i++)
                {
                    Step("lift",new Controls{Throttle=1,Pitch=i<100?-1:1});
                    if(Pitch()>25)rise=Mathf.Min(age,rise);
                    if(i>=100 && b.FrontGround)land=Mathf.Min(age-100*dt,land);
                    if(!b.FrontGround && b.RearGround)rearFrames++;
                    peak=Mathf.Max(peak,Pitch());
                }
                Debug.Log($"ABQ BIKE lift rise={rise:F2} peak={peak:F1} rear={rearFrames*dt:F2} land={land:F2} end={Pitch():F1}");
                Need(!b.Fallen && rise<1 && peak>27 && peak<43 && rearFrames*dt>1 && land<.85f && b.FrontGround && b.RearGround,"powered lift and forward recovery");
                Start(19);
                float brakeReturn=10;
                for(int i=0;i<130;i++)
                {
                    Step("backBrake",new Controls{Throttle=i<75?1:0,Pitch=-1,RearBrake=i<75?0:1});
                    if(i>=75 && b.FrontGround)brakeReturn=Mathf.Min(age-75*dt,brakeReturn);
                }
                Need(!b.Fallen && brakeReturn<.65f && b.FrontGround && b.RearGround,"rear brake lowers nose");
                Start(22);
                float left=0,right=0,maxBank=0;
                for(int i=0;i<335;i++)
                {
                    float steer=i<60?-1:i<70?0:i<130?1:i<136?0:i<215?-1:i<222?0:i<285?1:0;
                    Step("slalom",new Controls{Throttle=1,Steer=steer});
                    if(i<60)left=Mathf.Max(left,b.Lean);
                    if(i>70 && i<130)right=Mathf.Min(right,b.Lean);
                    maxBank=Mathf.Max(maxBank,Mathf.Abs(b.Lean));
                }
                Debug.Log($"ABQ BIKE steer left={left:F1} right={right:F1} max={maxBank:F1} recovered={b.Lean:F1}");
                Need(!b.Fallen && left>19 && right< -19 && maxBank<46 && Mathf.Abs(b.Lean)<6,"slalom and release");
                Start(14);
                float pivot=0;
                for(int i=0;i<105;i++)
                {
                    Step("pivot",new Controls{Steer=i<57?-1:0,RearBrake=i<57?1:0,Brake=i<57?1:0,Throttle=i<57?0:1});
                    if(i==56)pivot=Mathf.DeltaAngle(90,b.transform.eulerAngles.y);
                }
                Debug.Log($"ABQ BIKE rear slide={pivot:F1} end={b.Lean:F1} speed={b.PlanarSpeed:F1}");
                Need(!b.Fallen && pivot< -68f && Mathf.Abs(b.Lean)<7,"sliding turn and exit");
                Start(0);
                for(int i=0;i<150;i++)Step("launch",new Controls{Throttle=1});
                Need(!b.Fallen && b.Speed>10 && Mathf.Abs(Pitch())<8,"stock launch");
                var cement=new GameObject("Street__FtCement").AddComponent<MeshRenderer>();
                cement.sharedMaterial=b.GetComponentInChildren<MeshRenderer>().sharedMaterial;
                new LaunchRamp(road.transform);
                Physics.SyncTransforms();
                foreach(bool stunt in new[]{false,true})
                {
                    Start(stunt?39:25,Street.LaunchStart-14,Street.LaunchZ);
                    float seconds=0,altitude=0,spin=0,headingError=0;
                    bool landed=false;
                    for(int i=0;i<320;i++)
                    {
                        bool back=stunt && (b.rb.position.x<Street.LaunchEnd || !landed && seconds<2.8f);
                        Step(stunt?"stunt":"ramp",new Controls{Throttle=1,Pitch=back?-1:0});
                        altitude=Mathf.Max(altitude,b.rb.position.y);
                        if(b.InFlight)
                        {
                            seconds+=dt;
                            spin-=(Quaternion.Inverse(b.rb.rotation)*b.rb.angularVelocity).x*dt*Mathf.Rad2Deg;
                            headingError=Mathf.Max(headingError,Vector3.Angle(b.FlatForward,Vector3.right));
                        }
                        if(seconds>.3f && b.FrontGround && b.RearGround)landed=true;
                        if(b.Fallen)break;
                    }
                    Debug.Log($"ABQ BIKE jump stunt={stunt} airborne={seconds:F2} height={altitude:F1} spin={spin:F1} heading={headingError:F1} landing={landed} fallen={b.Fallen}");
                    if(!stunt)Need(landed && seconds>1f && altitude>5 && !b.Fallen,"ordinary ramp landing");
                    else Need(landed && !b.Fallen && seconds>1.5f && spin>275 && headingError<12 &&
                        Mathf.Abs(Pitch())<8 && b.PlanarSpeed>12,"back rotation, stable heading and landing");
                }
                b.Crash(14,"impact:fixture");
                b.rb.position=new Vector3(493,.42f,320);
                b.rb.rotation=Quaternion.Euler(0,90,-84);
                b.rb.angularVelocity=b.rb.linearVelocity=Vector3.zero;
                b.fallAge=1.5f;
                Need(b.BeginRecovery(),"fallen bike recovery entry");
                for(int i=0;i<=75;i++)b.RecoverPose(i/75f);
                Need(!b.Fallen && !b.StandDown && Mathf.Abs(b.Lean)<1 && b.rb.isKinematic,"lift into mount");
                b.StartRide(74.5f);
                for(int i=0;i<64;i++)Step("remount",default);
                Need(b.Mounted && b.Running && b.FrontGround && b.RearGround && !b.Fallen,"ride again");
                Need(b.StopRide() && b.Tune(ServicePart.Engine,2),"parked tuning");
                b.ToggleLock();b.tank.RestoreLitres(12.25);
                var state=JsonUtility.FromJson<SavedDucati>(JsonUtility.ToJson(b.CaptureParked()));
                b.Tune(ServicePart.Engine,0);b.ToggleLock();b.tank.RestoreLitres(1);
                b.RestoreParked(state);
                Need(state.Valid() && b.Locked && b.EngineLevel==2 && b.FuelLitres==12.25 && b.StandDown,"parked save restore");
                var moved=GameState.FromOldLayout(new Vector3(240,3,279.9f));
                Need(Mathf.Abs(moved.x-CityBuildings.SchoolCentre.x)<.001f && moved.y==3 &&
                    GameState.FromOldLayout(moved)==moved && GameState.FromOldLayout(new Vector3(240,0,320)).x==240 &&
                    GameState.FromOldLayout(new Vector3(110,-.039f,-.7f))==FuelStations.CentreAt(0),"landmark migration");
                PauseMenu.CheckSchoolMapLocations();
                if(failures.Count>0)throw new InvalidOperationException("ABQ BIKE failed "+string.Join(", ",failures));
                Debug.Log("ABQ BIKE PASS road, rear contact, cornering, brake, jumps and layout");
            }
            finally
            {
                Physics.simulationMode=old;
                var args=Environment.GetCommandLineArgs();int arg=Array.IndexOf(args,"-logFile");
                if(arg>=0 && arg+1<args.Length)File.WriteAllText(Path.ChangeExtension(args[arg+1],"csv"),log.ToString());
            }
        }
    }
}
#endif
