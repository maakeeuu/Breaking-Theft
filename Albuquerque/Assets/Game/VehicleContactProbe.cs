using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed partial class Car
    {
        // Start each short approach with a known velocity, then use the real
        // substeps, road colliders, damage, coast and recovery paths.
        internal void ProbeApproach(Vector3 start,float approach)
        {
            if(!Probe.Active)return;
            start.y=Street.Height(start);
            Root.SetPositionAndRotation(start,Quaternion.Euler(0,90,0));
            unattended=true;
            ResetSkid();
            speed=approach;
            tyres.TouchDown(Vector3.forward*speed);
            Physics.SyncTransforms();
        }

        internal bool ProbeDrift(BoxCollider kerb,float turn,out float lateral,out float rise)
        {
            lateral=rise=0;
            if(!Probe.Active)return false;
            kerb.enabled=false;
            ProbeApproach(new Vector3(-7500,0,-5800),36);
            float road=Position.y;
            unattended=false;
            state=State.Driving;
            Running=true;
            direction=gear=1;
            const float dt=1f/120;
            for(int i=0;i<240;i++)
            {
                Dynamics(new Vector2(turn,0),true,dt);
                if(Airborne || OnSide || Condition<1)return false;
                // Put a low kerb just ahead of the sliding tyres at full slip.
                if(!kerb.enabled && Mathf.Abs(slip)>10.5f)
                {
                    var side=Root.right*Mathf.Sign(slip);
                    var centre=Position+side*(model.HalfTrack+1.15f);
                    centre.y=road+.10f;
                    kerb.transform.SetPositionAndRotation(centre,Root.rotation);
                    kerb.size=new Vector3(1,.20f,18);
                    kerb.enabled=true;
                    Physics.SyncTransforms();
                }
                if(Position.y-road>rise){rise=Position.y-road;lateral=Mathf.Abs(slip);}
            }
            kerb.enabled=false;
            Power(false);
            state=State.Parked;
            return rise>.08f && lateral>9.5f && speed>5 && Mathf.Abs(Position.y-road)<.01f;
        }

        internal bool ProbeSideHit(BoxCollider wall)
        {
            if(!Probe.Active)return false;
            ProbeApproach(new Vector3(-7500,0,-5800),30);
            tyres.TouchDown(new Vector3(18,0,24));
            wall.transform.SetPositionAndRotation(Position+Root.right*1.65f+Vector3.up,Root.rotation);
            wall.size=new Vector3(1,2,18);
            wall.enabled=true;
            Physics.SyncTransforms();
            for(int i=0;i<12 && !Airborne;i++)Coast(1f/120);
            wall.enabled=false;
            return Condition<1 && Airborne && freeBody && spin.magnitude>3;
        }

        internal bool ProbeRock(float roll,float steer)
        {
            if(!Probe.Active)return false;
            ProbeApproach(new Vector3(80,0,-22.7f),0);
            rolledOver=rocking=unattended=false;
            state=State.Driving;
            tilt=lean=airPitch=airYaw=0;
            airRoll=roll;
            float startX=Position.x;
            // Begin the slide just above the actual panel. A fixed roof start
            // height gives the shorter pickup a separate, damaging free fall.
            float support=0;
            foreach(var hull in model.Hulls)
                support=Mathf.Max(support,Mathf.Abs(roll)>150?hull.center.y+hull.size.y*.5f:
                    hull.size.x*.5f-hull.center.x*Mathf.Sign(roll));
            StartFlight(Position+Vector3.up*(support+.025f),Root.rotation,Vector3.right*12,0,0);
            const float dt=1f/120;
            var input=new Vector2(steer,0);
            for(int i=0;i<720 && !rolledOver;i++)Dynamics(input,false,dt);
            float slide=Position.x-startX;
            var rest=new Pose(Position,Root.rotation);
            // Holding a turn through the crash must not count as a new command.
            for(int i=0;i<60;i++)Dynamics(input,false,dt);
            bool stayed=rolledOver && Position==rest.position && Quaternion.Angle(rest.rotation,Root.rotation)<.05f;
            Dynamics(Vector2.zero,false,dt);
            float angle=0,elapsed=0;
            for(int i=0;i<720 && OnSide;i++)
            {
                var previous=Root.rotation;
                Dynamics(input,false,dt);
                elapsed+=dt;
                angle=Mathf.Max(angle,Quaternion.Angle(previous,Root.rotation));
            }
            Debug.Log($"ABQ ROCK {DisplayName} roll={roll} steer={steer} slide={slide:F2} stayed={stayed} time={elapsed:F2} maxStep={angle:F1} up={Root.up.y:F3} health={Condition:F4} {ProbeMotion}");
            state=State.Parked;
            return stayed && slide>3 && slide<13 && !OnSide && !Airborne && !Running &&
                Root.up.y>.99f && elapsed>.4f && angle<7 && Condition==1;
        }

        internal bool ProbeEscape()
        {
            if(!Probe.Active || !OnSide)return false;
            // Put a driver in the settled car, then exercise the E input path.
            controller.enabled=false;
            unattended=false;
            state=State.Driving;
            walk.menu.HandsBusy=true;
            walk.transform.SetPositionAndRotation(model.Body.position,model.Body.rotation);
            Probe.UseHatch=true;
            try { Advance(1f/60,1f/60); }
            finally { Probe.UseHatch=false; }
            bool exited=!Occupied && controller.enabled && !walk.menu.HandsBusy;
            controller.enabled=false;
            return exited && Street.CanStand(walk.transform.position);
        }

        internal float ProbeFullThrottle(out float sprint)
        {
            sprint=0;
            if(!Probe.Active)return 0;
            ProbeApproach(new Vector3(-7500,0,-3855),0);
            unattended=false;
            state=State.Driving;
            Running=true;
            direction=gear=1;
            gas=brake=shiftWait=0;
            const float dt=1f/60;
            for(int i=1;i<=75*60;i++)
            {
                Dynamics(Vector2.up,false,dt);
                if(sprint==0 && speed>=100/3.6f)sprint=i*dt;
                if(speed>=MaximumSpeed-.001f || crashClosing>0)break;
            }
            float result=speed;
            Power(false);
            state=State.Parked;
            speed=0;
            ResetSkid();
            return result;
        }

        internal bool ProbeRoof(Vector3 p)
        {
            if(!Probe.Active)return false;
            ProbeApproach(p,0);
            airRoll=175f;
            StartFlight(Position+Vector3.up*2.15f,Root.rotation,Vector3.right*3,0,.15f);
            for(int i=0;i<720 && Airborne;i++)Coast(1f/120);
            return OnSide && Root.up.y<-.9f && !Running;
        }

        internal string ProbeMotion=>$"v={FlightVelocity:F2} spin={spin:F2} quiet={quietTime:F2}";
    }

    public sealed partial class PauseMenu
    {
        internal bool ProbeService(Car target,bool tuning)
        {
            if(!Probe.Active)return false;
            OpenWorkshop();
            workshopTab=tuning?1:0;
            return WorkshopTarget==target && workshopOpen;
        }
    }

    public sealed partial class Probe
    {
        void RockOnly()
        {
            walker.enabled=false;
            foreach(var car in walker.Vehicles)
            {
                foreach(float sign in new[]{-1f,1f})
                {
                    Check(car.ProbeRock(90*sign,sign),$"{car.DisplayName} side {sign}");
                    Check(car.ProbeRock(180,sign),$"{car.DisplayName} roof {sign}");
                }
                car.Root.position=new Vector3(-1300,0,-1000);
            }
        }

        void DriftOnly()
        {
            walker.enabled=false;
            var obstacle=new GameObject("QA drift kerb").AddComponent<BoxCollider>();
            foreach(var car in walker.Vehicles)
            {
                string label=car.IsJesse?"Camino":"Mesa";
                foreach(float turn in new[]{-1f,1f})
                {
                    bool ok=car.ProbeDrift(obstacle,turn,out float lateral,out float rise);
                    Check(ok,$"{label} drift {turn} lateral={lateral:F2} m/s rise={rise:F3} m");
                    if(!ok)return;
                }
                var diagonal=new Vector3(-.8f,0,-.6f);
                Check(Car.ImpactRoll(car.IsJesse,diagonal,Vector3.forward*40)==0 &&
                      Car.ImpactRoll(car.IsJesse,Vector3.left,new Vector3(8,0,24))==0,
                      label+" glancing contact stays grounded");
                Check(car.ProbeSideHit(obstacle),label+" severe side impact starts rotation");
                car.Root.position=new Vector3(-1300,0,-1000);
            }
            Object.Destroy(obstacle.gameObject);
        }

        IEnumerator VehicleContactOnly()
        {
            var cam=walker.view;
            var menu=walker.menu;
            walker.enabled=false;
            walker.GetComponent<CharacterController>().enabled=false;
            CapturingHead=true;
            walker.Sky.Advance(950,new Vector3(200,2,-25),1);
            void Aim(Car car)
            {
                var centre=car.Position+car.Root.up*.65f;
                Vector3 eye=centre+new Vector3(4,1.65f,5.6f);
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(centre-eye));
                cam.fieldOfView=53;
                HDCamera.GetOrCreate(cam).Reset();
                car.World.UpdateDistricts(cam,eye,false,false);
            }
            const float dt=1f/120;
            var underLip=new Vector3(Street.LaunchEnd-.5f,0,Street.LaunchZ);
            Check(Street.BodyHeight(underLip,.355f)<.2f,"wheel below ramp lip stays below deck");
            foreach(var car in walker.Vehicles)
            {
                string label=car.IsJesse?"Camino":"Mesa";
                float stock=car.ProbeFullThrottle(out float stockSprint);
                Check(stock>=car.MaximumSpeed-.01f && stockSprint>0,$"{label} stock {stock*3.6f:F1} km/h 0-100 {stockSprint:F2}s");
                var step=new GameObject("QA 20 cm parking stop");
                var collider=step.AddComponent<BoxCollider>();
                var road=new Vector3(80,0,-22.7f);
                road.y=Street.Height(road);
                step.transform.position=road+Vector3.up*.10f;
                collider.size=new Vector3(.65f,.2f,3.8f);
                car.ProbeApproach(road-Vector3.right*4,4);
                float rise=0;
                for(int i=0;i<320;i++)
                {
                    car.Coast(dt);
                    rise=Mathf.Max(rise,car.Position.y-road.y);
                }
                Check(car.Position.x>83 && rise>.08f && car.Condition==1,$"{label} passes step x={car.Position.x:F2} rise={rise:F3}");
                collider.enabled=false;
                Object.Destroy(step);

                Check(car.ProbeRoof(new Vector3(95,0,-22.7f)),label+" settles on roof");
                var under=car.CabinFrame.Find("Lower chassis").GetComponent<MeshRenderer>();
                Check(!under.forceRenderingOff && under.sharedMaterial && under.sharedMaterial.GetTexture("_BaseColorMap") &&
                    under.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)<12000,label+" finished underside when exposed");
                var focus=car.Position-car.Root.up*.18f;
                var below=focus-car.Root.up*3.35f+car.Root.right*1.35f+car.Root.forward*1.28f;
                cam.transform.SetPositionAndRotation(below,Quaternion.LookRotation(focus-below,car.Root.right));
                cam.fieldOfView=53;
                HDCamera.GetOrCreate(cam).Reset();
                car.World.UpdateDistricts(cam,below,false,false);
                yield return Snap(label+"Chassis");
                Check(car.Repair(ServicePart.All) && !car.OnSide,label+" roof recovery");
                Check(under.forceRenderingOff,label+" flat-road chassis detail disabled");
                foreach(float offset in new[]{0f,2.4f,2.62f})
                {
                    car.ProbeApproach(new Vector3(Street.LaunchStart-5,0,Street.LaunchZ+offset),23);
                    bool flew=false,shot=false;
                    float low=1,maxJump=0;
                    for(int i=0;i<120*16;i++)
                    {
                        var before=car.Position;
                        car.Coast(dt);
                        low=Mathf.Min(low,car.Root.up.y);
                        maxJump=Mathf.Max(maxJump,Mathf.Abs(car.Position.y-before.y));
                        flew|=car.Airborne;
                        if(!shot && low<.15f && offset==2.4f)
                        {
                            Aim(car);yield return Snap(label+"Roll");shot=true;
                        }
                        if(flew && !car.Airborne)break;
                    }
                    Debug.Log($"ABQ ROLL {label} offset={offset:F2} minUp={low:F3} maxYStep={maxJump:F3} finalUp={car.Root.up.y:F3} x={car.Position.x:F1} speed={car.Speed:F2} airborne={car.Airborne} overturned={car.OnSide}");
                    Check(flew && !car.Airborne && maxJump<.22f,$"{label} continuous ramp departure and landing {offset}");
                    if(car.Airborne){Debug.Log("ABQ ROLL timeout "+car.ProbeMotion);yield break;}
                    if(offset==0)
                        Check(!car.OnSide && low>.85f && car.Speed>12,label+" central jump carries speed");
                    if(!car.OnSide)continue;
                    var pose=new Pose(car.Position,car.Root.rotation);
                    for(int i=0;i<360;i++)car.Coast(dt);
                    Check(pose.position==car.Position && Quaternion.Angle(pose.rotation,car.Root.rotation)<.05f &&
                        car.OnSide && car.CanService && !car.Running && !car.Tune(ServicePart.Engine,3),label+" remains overturned and blocks tuning");
                    Aim(car);yield return Snap(label+"Rest"+(int)(offset*100));
                    Check(car.ProbeEscape(),label+" clear pedestrian exit");
                    CapturingHead=false;
                    Check(menu.ProbeService(car,false),label+" nearest workshop target");
                    if(!car.IsJesse)yield return Snap("Recovery");
                    Check(car.Repair(ServicePart.All) && car.Root.up.y>.999f && !car.OnSide,label+" explicit service recovery");
                    Check(car.Tune(ServicePart.Engine,3) && car.MaximumSpeed==Car.SpeedLimit(car.IsJesse,3),label+" installs full engine");
                    menu.SetPaused(false);
                    if(car.IsJesse)
                    {
                        Check(menu.ProbeService(car,true),"tuning panel");
                        yield return Snap("Service");
                        menu.SetPaused(false);
                    }
                    CapturingHead=true;
                    break;
                }
                Check(car.EngineLevel==3,label+" offset launch reaches stable rollover and recovery");
                float tuned=car.ProbeFullThrottle(out float tunedSprint);
                Check(Mathf.Abs(tuned-stock*1.30f)<.01f && tunedSprint>0 && tunedSprint<stockSprint,
                    $"{label} tuned {tuned*3.6f:F1} km/h 0-100 {tunedSprint:F2}s");
                car.Root.position=new Vector3(-1300,0,-1000);
            }
            CapturingHead=false;
        }
    }
}
