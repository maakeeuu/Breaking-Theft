using System.Collections;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        internal void StageStationCustomers()
        {
            if(!Probe.Active || !Probe.MeasureVehicles)return;
            job=Job.Done;
            schoolPhase=SchoolPhase.Completed;
            schoolPayReceived=true;
        }
    }

    // Only dispatched by the existing isolated -abqTest player harness.
    internal struct MassRun
    {
        internal float thirty,sixty,stop,stopSeconds,coast,turn,yawEarly,lean;
        internal bool TurnIn(bool coach)=>coach
            ? turn>40 && turn<62 && yawEarly>1.3f && yawEarly<5
            : turn>100 && turn<116 && yawEarly>7.5f && yawEarly<9.5f;
        internal string Summary=>$"0-30={thirty:F2}s 0-60={sixty:F2}s 60-0={stop:F2}m/{stopSeconds:F2}s coast5s={coast:F1}km/h turn2s={turn:F2}deg yaw250ms={yawEarly:F2}deg peakRoll={lean:F2}deg";
        internal static MassRun Measure(System.Action<float> reset,System.Action<Vector2,float> advance,
            System.Func<float> speed,System.Func<Vector3> pos,System.Func<float> yaw,System.Func<float> roll)
        {
            const float dt=1f/60,initial=60f/3.6f;
            MassRun m=default;
            reset(0);
            for(int i=1;i<=3600;i++)
            {
                advance(Vector2.up,dt);
                if(m.thirty==0 && speed()>=30/3.6f)m.thirty=i*dt;
                if(speed()>=initial){m.sixty=i*dt;break;}
            }
            reset(initial);
            for(int i=1;i<=600;i++){
                var from=pos();advance(Vector2.down,dt);
                m.stop+=Vector3.Distance(from,pos());
                if(speed()<=.001f){m.stopSeconds=i*dt;break;}
            }
            reset(initial);
            for(int i=0;i<300;i++)advance(Vector2.zero,dt);
            m.coast=speed()*3.6f;
            reset(initial);
            float heading=yaw();
            for(int i=1;i<=120;i++){
                advance(Vector2.right,dt);
                if(i==15)m.yawEarly=Mathf.DeltaAngle(heading,yaw());
                m.lean=Mathf.Max(m.lean,Mathf.Abs(roll()));
            }
            m.turn=Mathf.DeltaAngle(heading,yaw());
            return m;
        }
    }

    internal sealed partial class Car
    {
        internal void ImpactFixture(Vector3 position,float v)
        {
            if(!Probe.Active)return;
            state=State.Parked;Running=Airborne=rolledOver=freeBody=rocking=false;
            ride=default;
            tilt=lean=bounce=tiltRate=leanRate=bounceRate=airPitch=airRoll=airYaw=verticalSpeed=0;
            spin=airVelocity=Vector3.zero;
            gas=brake=shiftWait=directionWait=crashClosing=0;direction=gear=1;
            contactTime=groundCooldown=0;contacts=default;Slide=default;
            ProbeApproach(position,v);
            unattended=v!=0;
        }
        internal bool DropFromPlates(Vector3 start)
        {
            if(!Probe.Active)return false;
            const float dt=1f/120,step=.20f;
            ImpactFixture(start,5);
            float road=Position.y;
            var support=new GameObject("QA axle supports");
            try
            {
                support.transform.position=Position;
                for(int i=-1;i<=1;i+=2)
                {
                    var box=support.AddComponent<BoxCollider>();
                    box.size=new Vector3(.80f,step,3.2f);
                    box.center=new Vector3(i*model.Wheelbase*.5f,step*.5f,0);
                }
                Physics.SyncTransforms();
                Root.position+=Vector3.up*step;
                float drop=0,flight=0,last=Position.y;
                bool loaded=false;
                for(int i=0;i<60;i++)
                {
                    Coast(dt);
                    float y=Position.y+bounce;
                    if(i==2)loaded=!Airborne && Mathf.Abs(y-road-step)<.015f;
                    drop=Mathf.Max(drop,last-y);
                    last=y;
                    if(Airborne)flight+=dt;
                    else if(flight>0)break;
                }
                Debug.Log($"ABQ DROP {DisplayName} loaded={loaded} air={flight:F3}s maxYStep={drop:F4}m remaining={last-road:F3}m");
                return loaded && flight>.04f && flight<.35f && drop<.038f && !Airborne && !OnSide && Mathf.Abs(last-road)<.08f;
            }
            finally{support.SetActive(false);Object.Destroy(support);}
        }

        internal MassRun MassRoadTest()
        {
            if(!Probe.Active)return default;
            // The horizontal and southbound roads meet here, leaving room for the turn.
            Vector3 start=new(-10222,0,-3850);
            void Reset(float v)
            {
                Slide=default;
                ProbeApproach(start,v);
                unattended=Airborne=rolledOver=freeBody=false;
                state=State.Driving;Running=true;direction=gear=1;
                gas=brake=shiftWait=directionWait=contactTime=groundCooldown=0;contacts=default;
                tilt=lean=bounce=tiltRate=leanRate=bounceRate=0;
            }
            return MassRun.Measure(Reset,(u,dt)=>Dynamics(u,false,dt),()=>Speed,()=>Position,()=>Heading,()=>lean);
        }

        internal bool ScrapeRecoveryTest()
        {
            if(!Probe.Active)return false;
            const float h=1f/120;
            var start=new Vector3(-4100,0,-4100);
            ImpactFixture(start,18);
            unattended=false;
            state=State.Driving;Running=true;direction=1;
            Root.rotation=Quaternion.Euler(0,96,0);
            var barrier=new GameObject("QA glancing contact").AddComponent<BoxCollider>();
            barrier.size=new Vector3(80,3,.4f);
            barrier.transform.position=Position+new Vector3(15,1,-2.5f);
            Physics.SyncTransforms();
            try
            {
                for(int i=0;i<180 && !Slide.Active;i++)Dynamics(Vector2.zero,false,h);
                if(!Slide.Active)return false;
                float initial=Speed, heading=Heading, recovered=0;
                var point=Position;
                for(int i=1;i<=120;i++)
                {
                    AdvanceSlide(h);
                    Dynamics(Vector2.left,false,h);
                    if(!Slide.Active && recovered==0)recovered=i*h;
                }
                float turn=Mathf.DeltaAngle(Heading,heading);
                Debug.Log($"ABQ MASS SCRAPE {Root.name} control={recovered:F3}s speed={initial:F2}->{Speed:F2}m/s steerAway={turn:F2}deg distance={Vector3.Distance(point,Position):F2}m");
                return recovered>0 && recovered<.25f && !Slide.Active && !Airborne && !OnSide &&
                    initial>14 && Speed>initial*.70f && Speed<=initial && turn>8 && Position.x>point.x+10;
            }
            finally
            {
                barrier.enabled=false;
                Object.Destroy(barrier.gameObject);
            }
        }
    }
    internal sealed partial class RvDrive
    {
        internal void ImpactFixture(Vector3 position,float v)
        {
            if(!Probe.Active)return;
            position.y=Street.Height(position);
            root.SetPositionAndRotation(position,Quaternion.Euler(0,90,0));
            Slide=default;contacts=default;
            Running=Airborne=false;Speed=v;gear=1;gas=brake=change=reverseDelay=contact=0;
            pitch=roll=bounce=pitchRate=rollRate=bounceRate=0;
            tyres=default;tyres.TouchDown(Vector3.forward*v);
            Physics.SyncTransforms();
        }
        internal void CoastFixture(float dt){if(Probe.Active)Step(Vector2.zero,false,dt);}
        internal MassRun MassRoadTest()
        {
            if(!Probe.Active)return default;
            // The horizontal and southbound roads meet here, leaving room for the turn.
            Vector3 start=new(-10222,0,-3850);
            void Reset(float v)
            {
                Slide=default;
                start.y=Street.Height(start);
                root.SetPositionAndRotation(start,Quaternion.Euler(0,90,0));
                Running=true;Airborne=false;Speed=v;gear=1;gas=brake=change=reverseDelay=contact=0;
                tyres=default;tyres.TouchDown(Vector3.forward*v);
                pitch=roll=bounce=pitchRate=rollRate=bounceRate=0;
                Physics.SyncTransforms();
            }
            return MassRun.Measure(Reset,(u,dt)=>{Step(u,false,dt*.5f);Step(u,false,dt*.5f);},
                ()=>Speed,()=>root.position,()=>root.eulerAngles.y,()=>roll);
        }
    }
    public sealed partial class Probe
    {
        static bool CombinedBraking(int index)
        {
            const float h=1f/120;
            bool pickup=index==1,coach=index==2;
            var mass=coach?VehicleMass.Coach:VehicleMass.ForCar(pickup);
            float wheelbase=coach?4.521f:pickup?2.974f:2.75f;
            float v=20,maxUse=0,lateral=0;
            CarTraction t=default;
            for(int i=0;i<120;i++)
            {
                float brake=i>=60?1:0;
                float before=v;
                v=t.ApplyForces(mass,v,0,brake,1,0,wheelbase,0,h);
                t.Step(1,v,0,brake,false,false,pickup,wheelbase,1,0,0,h,coach);
                if(brake==0)continue;
                float x=(before-v)/(h*Mathf.Max(mass.ServiceBrake,mass.Grip));
                float y=t.LateralLoad/mass.CornerGrip;
                maxUse=Mathf.Max(maxUse,x*x+y*y);
                lateral=Mathf.Max(lateral,Mathf.Abs(y));
            }
            Debug.Log($"ABQ MASS BRAKE TURN kg={mass.Kg} peakSquaredUse={maxUse:F4} lateral={lateral:F3} finalSpeed={v:F2}m/s");
            return maxUse<=1.002f && v<18.2f && lateral>.15f;
        }

        void MeasureBarrier()
        {
            foreach(var vehicle in walker.Vehicles)
            {
                Check(vehicle.ScrapeRecoveryTest(),"steering returns at speed after real barrier scrape");
                vehicle.Root.position=new Vector3(-3600,0,-4200);
            }
        }

        IEnumerator StationRoute()
        {
            walker.menu.StageStationCustomers();
            var origin=FuelStations.CentreAt(0);
            var station=walker.MesaCar.World.Stations;
            var actor=walker.GetComponent<Cast>();
            var cap=walker.GetComponent<CharacterController>();
            var fuel=walker.Fuel;
            var coach=walker.Rv.Drive;
            var start=origin+new Vector3(5.24f,.025f,-7.214f);
            var hose=station.AtHand(start);
            Check(hose!=null,"live eastbound dispenser");
            if(hose==null)yield break;
            void Stand(Vector3 feet)
            {
                cap.enabled=false;
                walker.transform.position=feet;
                cap.enabled=true;
                Physics.SyncTransforms();
            }
            void Tick(int frames,bool use=false)
            {
                for(int i=0;i<frames;i++)fuel.Tick(1f/60,true,i==0 && use,true);
            }
            foreach(IFuelReceiver vehicle in new IFuelReceiver[]{walker.MesaCar,coach,walker.JesseCar})
            {
                bool jesse=vehicle is Car c && c.IsJesse;
                if(actor.IsJesse!=jesse)Check(actor.SwitchTo(jesse),"switch to the correct pump customer");
                var buyer=walker.menu.Ledger.For(jesse);
                int money=buyer.Cash+buyer.Bank;
                var parked=origin+new Vector3(8.65f,0,-4.59f);
                if(vehicle is Car car)
                {
                    car.ImpactFixture(parked,0);
                    var state=car.CaptureCar();
                    state.fuel=30;
                    car.RestoreCar(state);
                }
                else {coach.ImpactFixture(parked,0);coach.RestoreTank(30);}
                var root=vehicle.Root;
                root.rotation=Quaternion.identity;
                Physics.SyncTransforms();
                Stand(start);
                string label=vehicle is Car auto?auto.DisplayName:"RV";
                Check(!FuelStations.NearPump(parked) && station.CanReach(vehicle) && hose.Accepts(vehicle),
                    label+" filler reachable even with the centre outside the old box");
                var offer=vehicle.PumpQuote();
                Tick(50,true);
                Check(fuel.Carrying && !hose.loop.gameObject.activeSelf,label+" lifts handle");
                root.position+=Vector3.right*6;
                Tick(2);
                Check(!fuel.Active && !vehicle.PumpPurchase(offer,hose) && vehicle.FuelLitres==30 &&
                    buyer.Cash+buyer.Bank==money && hose.loop.gameObject.activeSelf,label+" moving car cancels without payment");
                root.position=parked;
                root.rotation=Quaternion.Euler(0,180,0);
                Check(!hose.Accepts(vehicle),label+" wrong side blocked");
                root.rotation=Quaternion.identity;
                Stand(start);
                Tick(54,true);
                var port=vehicle.FuelPort;
                Stand(new Vector3(port.x-.66f,start.y,port.z-.17f));
                Tick(80,true);
                Check(fuel.Active && !fuel.Carrying && fuel.Fraction>0 && fuel.Fraction<1 &&
                    vehicle.FuelLitres==30 && buyer.Cash+buyer.Bank==money,label+" inserts and starts before payment");
                if(!Application.isEditor && !AuditLogicOnly)
                {
                    var cam=walker.view;
                    var eye=port+new Vector3(-1.58f,.67f,1.8f);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(port-eye));
                    cam.fieldOfView=46;
                    walker.Sky.Advance(855,eye,1);
                    walker.MesaCar.World.UpdateDistricts(cam,eye,false,false);
                    UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                    yield return CaptureActualCamera(jesse?"CaminoFuel":vehicle is RvDrive?"RvFuel":"MesaFuel");
                }
                Tick(420);
                Check(fuel.Carrying && vehicle.FuelLitres==50 && money-buyer.Cash-buyer.Bank==13 &&
                    !vehicle.PumpPurchase(offer,hose),label+" fills 20 litres exactly once");
                Stand(start);
                Tick(54,true);
                Check(!fuel.Active && !walker.menu.HandsBusy && hose.loop.gameObject.activeSelf &&
                    (hose.grip.position-hose.dock).sqrMagnitude<.00001f,label+" returns nozzle and releases movement");
                root.position+=Vector3.right*40;
                yield return null;
            }
        }

        // Same live collision queries as free driving. No fabricated Strike()
        // callbacks, body rotations after contact or artificial recovery input.
        IEnumerator MultiImpact()
        {
            var cars=walker.Vehicles;
            var rv=walker.Rv.Drive;
            var origin=new Vector3(-1500,0,-1600);
            const float dt=1f/120;
            foreach(var car in cars)
            {
                Check(car.DropFromPlates(origin),car.DisplayName+" leaves both supports and lands without snapping");
                car.ImpactFixture(origin+Vector3.forward*(car.IsJesse?30:60),0);
            }
            yield return null;
            foreach(var target in cars)
            {
                var mover=cars[0]==target?cars[1]:cars[0];
                rv.ImpactFixture(origin+Vector3.right*8.15f,0);
                target.ImpactFixture(origin,0);
                mover.ImpactFixture(origin-Vector3.right*7,16);
                int first=-1,second=-1;
                for(int i=0;i<160;i++)
                {
                    if(first<0)mover.Coast(dt);
                    else {mover.AdvanceSlide(dt);target.AdvanceSlide(dt);}
                    if(first<0 && target.Slide.Active)first=i;
                    if(rv.Slide.Active){second=i;break;}
                }
                Debug.Log($"ABQ CHAIN {target.DisplayName} first={first} second={second} gap={(second-first)*dt:F3}s rv={rv.Slide.V.x:F2}m/s");
                Check(first>0 && second>first && (second-first)*dt<.42f && rv.Slide.V.x>.2f,
                    target.DisplayName+" carries a second impact into the coach");
                rv.ImpactFixture(origin+Vector3.forward*40,0);
                mover.ImpactFixture(origin-Vector3.right*12,0);
                target.ImpactFixture(origin,0);
                bool roof=target.ProbeRoof(origin);
                var floor=target.CabinFrame.Find("Lower chassis").GetComponent<MeshRenderer>();
                Check(!floor.forceRenderingOff && floor.sharedMaterial.GetTexture("_BaseColorMap") &&
                    floor.GetComponent<MeshFilter>().sharedMesh.subMeshCount==1,target.DisplayName+" exposes one finished underbody mesh");
                var rest=target.Position;
                mover.ImpactFixture(rest-Vector3.right*8,11);
                bool woke=false;
                float delta=0;
                for(int i=0;i<900;i++)
                {
                    if(!woke)mover.Coast(dt);
                    else mover.AdvanceSlide(dt);
                    woke|=target.Airborne;
                    target.Coast(dt);
                    delta=Mathf.Max(delta,target.Position.x-rest.x);
                    if(woke && !target.Airborne && !mover.Slide.Active)break;
                }
                Debug.Log($"ABQ ROOF HIT {target.DisplayName} roof={roof} woke={woke} dx={delta:F3}m up={target.Root.up.y:F3}");
                Check(roof && woke && delta>.12f && delta<10 && !target.Airborne && target.OnSide && target.Root.up.y<-.7f,
                    target.DisplayName+" hit on roof moves, stops and stays inverted");
                yield return null;
            }
        }

        IEnumerator VehicleMassOnly()
        {
            walker.enabled=false;
            var cars=walker.Vehicles;
            if(walker.Rv?.Drive==null || cars==null || cars.Count!=2)
            {
                Check(false,"vehicle fixture requires Mesa, El Camino and RV");
                yield break;
            }
            var args=System.Environment.GetCommandLineArgs();
            if(System.Array.IndexOf(args,"-abqStreetDamage")>=0)
            {
                yield return TestStreetDamage();
                yield break;
            }
            if(System.Array.IndexOf(args,"-abqPiermontRide")>=0)
            {
                foreach(var vehicle in cars)
                {
                    vehicle.MeasurePiermont(Check);
                    var target=vehicle.Position+Vector3.up*.62f;
                    var eye=target+vehicle.Root.TransformDirection(new Vector3(4.5f,.84f,-3.3f));
                    var cam=walker.view;
                    walker.Sky.Advance(850,target,1);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                    cam.fieldOfView=41;
                    UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                    vehicle.World.UpdateDistricts(cam,eye,false,false);
                    yield return CaptureActualCamera(vehicle.IsJesse?"CaminoDownhill":"MesaDownhill");
                    vehicle.ImpactFixture(new Vector3(-3600,0,-4200),0);
                    yield return null;
                }
                walker.Rv.Drive.MeasurePiermont(Check);
                yield break;
            }
            if(System.Array.IndexOf(args,"-abqStationRoute")>=0)
            {
                yield return StationRoute();
                yield break;
            }
            if(System.Array.IndexOf(args,"-abqMultiImpact")>=0)
            {
                yield return MultiImpact();
                yield break;
            }
            int drive=System.Array.IndexOf(args,"-abqDriveControls");
            if(drive>=0)
            {
                yield return DriveControlsOnly(drive+1<args.Length?args[drive+1]:"all");
                yield break;
            }
            if(System.Array.IndexOf(args,"-abqScrapeOnly")>=0)
            {
                MeasureBarrier();
                yield break;
            }
            // Keep the other real chassis off the measurement route.
            var a=cars[0].MassRoadTest();
            cars[0].Root.position=new Vector3(-3600,0,-4200);
            yield return null;
            var b=cars[1].MassRoadTest();
            cars[1].Root.position=new Vector3(-3650,0,-4200);
            yield return null;
            var c=walker.Rv.Drive.MassRoadTest();
            Debug.Log("ABQ MASS Mesa "+a.Summary);
            Debug.Log("ABQ MASS ElCamino "+b.Summary);
            Debug.Log("ABQ MASS RV "+c.Summary);
            foreach(var (m,isCoach) in new[]{(a,false),(b,false),(c,true)})
                Check(m.sixty>m.thirty && m.thirty>0 && m.stop>13 && m.stop<45 && m.stopSeconds>1.3f &&
                    m.coast>35 && m.coast<60 && m.TurnIn(isCoach) && m.lean>.5f,
                    "60 km/h launch/coast/service brake/corner measured on real chassis: "+m.Summary);
            Check(c.sixty>a.sixty*1.6f && a.sixty>b.sixty*1.06f,"stock drive mass and engine separate all three launches");
            Check(c.stop>a.stop*1.19f && c.stop>b.stop*1.19f,"coach braking distance differs from passenger cars");
            Check(c.turn<a.turn*.83f && c.turn<b.turn*.83f,"long coach cannot out-turn either car");
            for(int i=0;i<3;i++)Check(CombinedBraking(i),"braking and cornering share tyre capacity "+i);
            MeasureBarrier();
            const float dt=1f/120;
            var car=cars[0];var coach=walker.Rv.Drive;var otherCar=cars[1];
            otherCar.ImpactFixture(new Vector3(-3550,0,-4100),0);
            float carPushed=0,rvPushed=0;
            foreach(bool parkedCoach in new[]{true,false})
            {
                var target=new Vector3(-1500,0,-1600);var start=target-Vector3.right*9.5f;
                car.ImpactFixture(parkedCoach?start:target,parkedCoach?8:0);
                coach.ImpactFixture(parkedCoach?target:start,parkedCoach?0:8);
                float before=0;
                for(int i=0;i<240 && !car.Slide.Active;i++)
                {
                    before=parkedCoach?car.Speed:coach.Speed;
                    if(parkedCoach)car.Coast(dt);else coach.CoastFixture(dt);
                }
                float cv=car.Slide.V.x,rv=coach.Slide.V.x;
                if(parkedCoach)rvPushed=rv;else carPushed=cv;
                float input=(parkedCoach?car.RoadMass.Kg:VehicleMass.Coach.Kg)*before;
                float output=car.RoadMass.Kg*cv+VehicleMass.Coach.Kg*rv;
                var troot=parkedCoach?walker.Rv.Root:car.Root;var at=troot.position;
                for(int i=0;i<420;i++){car.AdvanceSlide(dt);coach.AdvanceSlide(dt);}
                float moved=troot.position.x-at.x;
                Debug.Log($"ABQ MASS COLLISION parkedCoach={parkedCoach} approach={before:F2} carAfter={cv:F2} coachAfter={rv:F2} targetSlide={moved:F3}m impulseMomentumError={Mathf.Abs(input-output):F1}kgm/s");
                Check(before>6.5f && cv>1 && rv>1 && Mathf.Abs(input-output)<input*.03f &&
                    moved>.07f && !car.Slide.Active && !coach.Slide.Active,
                    "actual hull contact transfers momentum and both road vehicles settle");
            }
            Check(carPushed>rvPushed*2.7f,"same-speed coach impact moves a parked car faster than a car moves a parked coach");
            // Compare symmetric and real asymmetric support against actual pool colliders.
            // Find a witness, not a hardcoded trigger that could pass in an empty scene.
            bool witness=false;
            for(float x=3;x<=16 && !witness;x+=.25f)
                for(float z=6;z<20 && !witness;z+=.1f){
                    var pivot=new Vector3(x,0,z);
                    bool old=Street.PoolSupports(4.521f,1,pivot,Quaternion.identity,0);
                    bool real=Street.PoolSupports(4.521f,1,pivot,Quaternion.identity,1.1295f);
                    if(old && !real){
                        witness=true;
                        Debug.Log($"ABQ MASS POOL formerly supported phantom axle at x={x:F2} z={z:F2}; real axle unsupported");
                    }
                }
            Check(witness,"real pool edge distinguishes coach's offset axle from symmetric sedan sampling");

        }
    }
}
