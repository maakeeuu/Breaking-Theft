using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Rev2 origin is the centre of its bumpers, not the midpoint of the wheelbase.
    internal sealed partial class RvDrive : System.IDisposable, ICrashBody, IFuelReceiver
    {
        internal const float MaximumSpeed=132f/3.6f;
        const float Front=3.390f, Rear=-1.131f, Track=1f, Radius=.475f;
        const float Base=Front-Rear, Middle=(Front+Rear)*.5f;
        const float Length=4.852f, Width=1.224f, Gravity=9.81f;
        static readonly string[] Gears={"R","1","2","3","4"};
        static readonly float[] Ratios={352f,327f,208f,142f,95f};
        readonly Walk walk;
        readonly Cast driver;
        readonly Transform root;
        readonly RvArt art;
        readonly Street street;
        readonly BoxCollider[] hulls;
        readonly FuelTank tank=new();
        readonly CarAudio audio;
        readonly DesertDust dust;
        readonly Light[] beams=new Light[2];
        CarTraction tyres;
        GroundRide ride;
        Vector4 travel;
        float rearOffset;
        LaunchRamp.Edge lip;
        bool occupied;
        bool? manualLight;
        float start,change,reverseDelay,gas,brake,contact,spin;
        float pitch,roll,bounce,pitchRate,rollRate,bounceRate;
        Vector3 launch;
        float vertical,airYaw;
        AirControls airControls;
        Vector3 airRates;
        float airBank,airTilt;
        int gear=1;
        FlightView flightView;
        DriveCamera driveCamera;
        internal DriveCamera CameraState=>driveCamera;
        CrashDebris crashDebris;
        float follow,orbit,look,lookDelay,reach,takeoffYaw,savedFov,savedNear;
        int savedMask;

        float roadSpeed;
        internal float Speed
        {
            get=>Slide.Active?Vector3.Dot(Slide.V,root.forward):roadSpeed;
            private set=>roadSpeed=value;
        }
        internal bool Running { get; private set; }
        internal bool Airborne { get; private set; }
        internal bool Cranking=>start>0;
        public double FuelLitres=>tank.Litres;
        Transform IFuelReceiver.Root=>root;
        public Vector3 FuelPort=>art.Body.TransformPoint(new Vector3(-1.232f,1.08f,-2.62f));
        public bool PumpReady=>root.gameObject.activeInHierarchy && !occupied && walk.Rv?.Inside==false &&
            !Running && !Cranking && CanExit && Mathf.Abs(Speed)<.08f;
        internal bool AtPump=>CanExit && street.Stations.CanReach(this);
        public FuelTank.Offer PumpQuote()=>tank.Quote(walk.menu.Ledger.For(driver.IsJesse),true);
        public bool PumpPurchase(FuelTank.Offer offer,FuelStations.Outlet hose)=>!offer.Delivery &&
            hose!=null && hose.Accepts(this) && tank.Purchase(walk.menu.Ledger,driver.IsJesse,offer);
        internal float Steering=>tyres.Steer;
        internal float Rpm { get; private set; }
        internal bool CanExit=>!Slide.Active && !Airborne && Mathf.Abs(Speed)<.15f;
        internal string Gear=>Running?Gears[gear]:CanExit?"P":"N";
        bool Lights=>Running && (manualLight??(walk.Sky.Sun.y<.13f));

        internal RvDrive(Walk walk,Transform root,RvArt art)
        {
            this.walk=walk;
            driver=walk.GetComponent<Cast>();
            this.root=root;
            this.art=art;
            street=walk.MesaCar.World;
            hulls=root.GetComponents<BoxCollider>();
            street.RegisterVehicle(root);
            audio=new CarAudio(root.gameObject,true);
            var axle=new GameObject("RV • axle midpoint").transform;
            axle.SetParent(root,false);
            axle.localPosition=new Vector3(0,0,Middle);
            dust=new DesertDust(axle,walk.view.transform,Track,Base*.5f);
            for(int i=0;i<2;i++)
            {
                float side=i==0?-1:1;
                var lamp=new GameObject("RV • dipped beam").transform;
                lamp.SetParent(art.Body,false);
                lamp.localPosition=new Vector3(side*.992f,1.006f,4.76f);
                lamp.localRotation=Quaternion.Euler(6,4*side,0);
                var light=beams[i]=lamp.gameObject.AddComponent<Light>();
                light.type=LightType.Spot;
                lamp.gameObject.AddComponent<HDAdditionalLightData>().EnableShadows(false);
                light.lightUnit=LightUnit.Candela;
                light.intensity=14500;
                light.spotAngle=52;
                light.innerSpotAngle=27;
                light.range=36;
                light.shapeRadius=.12f;
                light.color=new Color(1,.89f,.69f);
                light.enabled=false;
            }
        }

        internal void Door(bool open)=>audio.Door(open);
        internal void ToggleLights()=>manualLight=!Lights;

        internal bool RequestFuel()
        {
            if(!occupied || !CanExit || !tank.Empty || AtPump)return false;
            var ledger=walk.menu.Ledger;
            bool jesse=driver.IsJesse;
            return tank.Purchase(ledger,jesse,tank.Quote(ledger.For(jesse),false));
        }

        internal void Begin(bool startEngine=true)
        {
            if(occupied)return;
            occupied=true;
            var cam=walk.view;
            savedFov=cam.fieldOfView;
            savedNear=cam.nearClipPlane;
            savedMask=cam.cullingMask;
            follow=root.eulerAngles.y;
            orbit=look=lookDelay=0;
            flightView=default;driveCamera=default;
            reach=11;
            HDCamera.GetOrCreate(cam).Reset();
            if(startEngine)ToggleEngine();
        }

        internal void ToggleEngine()
        {
            if(!occupied || !CanExit)return;
            if(Running || Cranking)
            {
                audio.CancelStart();
                Running=false;
                start=Rpm=0;
            }
            else if(!tank.Empty)
            {
                start=1.05f;
                audio.StartEngine();
            }
            gear=1;
            gas=brake=change=reverseDelay=0;
        }

        internal void End()
        {
            if(!occupied)return;
            occupied=Running=Airborne=false;
            Speed=start=Rpm=gas=brake=change=reverseDelay=contact=0;
            pitch=roll=bounce=pitchRate=rollRate=bounceRate=0;
            tyres=default;
            manualLight=null;
            audio.CancelStart();
            audio.Horn(false);
            audio.Drive(0,0,0,default,false,false,1,1,false);
            dust.Tick(5);
            art.Wheels(spin,0,travel,rearOffset);
            art.Suspension(0,0,0);
            SetLights(false);
            var cam=walk.view;
            cam.cullingMask=savedMask;
            cam.nearClipPlane=savedNear;
            cam.fieldOfView=savedFov;
            HDCamera.GetOrCreate(cam).Reset();
        }

        void SetLights(bool stop)
        {
            bool heads=Lights;
            if(beams[0].enabled!=heads)beams[0].enabled=beams[1].enabled=heads;
            art.Lights(heads,stop,Running && gear==0);
        }

        internal void Tick(float dt,Vector2 input,bool handbrake,bool horn,float pitchCommand,float service=0)
        {
            if(!occupied || dt<=0)return;
            float powered=Running?dt:Cranking?Mathf.Max(0,dt-start):0;
            if(Cranking)
            {
                start=Mathf.Max(0,start-dt);
                Running=!Cranking;
            }
            if(Running)
            {
                tank.Burn(powered,Speed,MaximumSpeed);
                if(tank.Empty)Running=false;
            }
            // Sample even a narrow kerb at highway speed, as on the Mesa.
            int steps=Mathf.CeilToInt(dt*Mathf.Max(120,Mathf.Abs(Speed)/.28f));
            float h=dt/steps;
            for(int i=0;i<steps;i++)Step(input,handbrake,h,pitchCommand,service);
            art.Wheels(spin,tyres.WheelAngle*Mathf.Rad2Deg,travel,rearOffset);
            art.Suspension(pitch,roll,bounce+Middle*Mathf.Sin(pitch*Mathf.Deg2Rad));
            bool stopping=brake>.08f || handbrake;
            SetLights(stopping);
            audio.Horn(horn);
            var road=ride.Feedback(VehicleMass.Coach,tyres.FrontSkid,tyres.RearSkid,tyres.WheelSpin,!Airborne);
            audio.Drive(Rpm,gas,Mathf.Abs(Speed),road,Running,false,dt,gear==0?-1:gear,Airborne);
            if(Airborne)dust.Tick(dt);
            else dust.Vehicle(Speed,tyres.Slip,road,handbrake,stopping,dt);
        }

        void Transmission(float pedal,bool hand,float h,float service)
        {
            change=Mathf.Max(0,change-h);
            int direction=gear==0?-1:1;
            bool slowing=pedal*(Speed==0?direction:Speed)<0;
            if(slowing && Running && !hand && Speed==0)
            {
                reverseDelay+=h;
                if(reverseDelay>.28f)
                {
                    gear=gear==0?1:0;
                    reverseDelay=0;
                    slowing=false;
                }
            }
            else reverseDelay=0;
            float target=Running && !slowing && !hand && contact<=0?Mathf.Abs(pedal):0;
            gas=Mathf.MoveTowards(gas,target,h*(target>gas?2.55f:8));
            brake=Mathf.MoveTowards(brake,Mathf.Max(service,slowing?Mathf.Abs(pedal):0),h*7.7f);
            float revs=Mathf.Abs(Speed+tyres.WheelSpin)*Ratios[gear];
            if(Running && gear>0 && change<=0)
            {
                int old=gear;
                if(gear<4 && revs>Mathf.Lerp(2200,4100,gas))gear++;
                else if(gear>1 && revs<Mathf.Lerp(1000,1760,gas))gear--;
                if(old!=gear)change=.28f;
            }
            float rpm=Airborne?720+gas*3500:Mathf.Clamp(revs+gas*320,720+gas*540,4450);
            Rpm=Running?Mathf.Lerp(Rpm,rpm,1-Mathf.Exp(-9*h)):0;
        }

        ScrapeTrail scrapeTrail;
        ContactHistory contacts;
        float ICrashBody.Mass=>VehicleMass.Coach.Kg;
        ref ContactHistory ICrashBody.Contacts=>ref contacts;
        Vector3 ICrashBody.VelocityAt(Vector3 point)=>Airborne?launch+Vector3.up*vertical:
            RoadVelocity+Vector3.Cross(Vector3.up*RoadYaw,point-AxleCentre);

        void ICrashBody.Strike(in CrashContact hit)
        {
            if(occupied && hit.Primary && (hit.Rub || hit.Scrape>hit.Closing*1.25f))audio.Scrape(hit.Scrape);
            if(hit.Rub)
            {
                if(!scrapeTrail.Accept(root.InverseTransformPoint(hit.Point),Time.time,out _))return;
            }
            else
            {
                if(hit.Primary)audio.Impact(hit.Dose);
                CrushPanel(hit.Point,hit.Inward,hit.Strength);
            }
            if(occupied)driveCamera.Hit(root.InverseTransformDirection(hit.Inward),hit.Dose,hit.Scrape);
            if(hit.Primary && (hit.Scrape>4 || hit.Dose>6))
                (crashDebris??=new CrashDebris(walk.view.transform)).Emit(hit.Point,-hit.Inward,
                    Airborne?launch:RoadVelocity,hit.Dose,hit.Scrape);
        }

        void Step(Vector2 input,bool hand,float h,float pitchCommand=0,float service=0)
        {
            if(Slide.Active)return;
            contact=Mathf.Max(0,contact-h);
            root.GetPositionAndRotation(out var from,out var rotation);
            var yaw=Quaternion.Euler(0,rotation.eulerAngles.y,0);
            float before=Speed;
            Transmission(input.y,hand,h,service);
            var to=from;
            var next=yaw;
            bool deckSupported=false;
            if(Airborne)Fly(ref to,ref next,h,input.x,pitchCommand,hand);
            else
            {
                float v=Mathf.Abs(Speed);
                bool ramp=Street.RampSurface(from,out float deck,out var grade);
                float slope=Vector3.Dot(yaw*Vector3.forward,grade);
                float cosine=1/Mathf.Sqrt(1+slope*slope);
                var mass=VehicleMass.Coach;
                float drag=mass.Drag(v)+Mathf.Abs(tyres.Yaw*Speed)*.038f+Mathf.Abs(tyres.Slip)*.24f;
                float drive=gear==0?-mass.WheelForce*.59f/mass.Kg:mass.Push(v);
                float clutch=1-.52f*Mathf.Sin(Mathf.PI*change/.28f);
                float thrust=!hand && Running && contact<=0 && input.y*Speed>=0 &&
                    (service>0 || brake<.1f)?drive*gas*clutch:0;
                if(Running && !hand)
                    drag+=(1-gas)*(1-brake)*clutch*Mathf.InverseLerp(2,15,v)*.21f;
                if(ramp && Speed!=0)Speed-=Gravity*slope*cosine*h;
                deckSupported=ramp;
                tyres.SetContact(ramp?TyrePatch.Paved:ride.Footprint(from+yaw*Vector3.forward*Middle,yaw,
                    Base,Track,mass,tyres.FrontShift,tyres.LateralLoad,h));
                Speed=tyres.ApplyForces(mass,Speed,thrust,Mathf.Max(brake,hand?.70f:0),1,drag,Base,0,h);
                Speed=Mathf.Clamp(Speed,-6,MaximumSpeed);

                // Do not cancel the longer wheelbase with artificial steering lock.
                tyres.Step(input.x,Speed,gas,brake,hand,false,false,Base,1.08f,0,0,h,true);
                if(Speed!=0)
                {
                    next=yaw*Quaternion.AngleAxis(tyres.Yaw*h*Mathf.Rad2Deg,Vector3.up);
                    var velocity=tyres.Velocity;
                    velocity.z*=cosine;
                    // Rebase the axle-centred tyre model to the asymmetric shell.
                    var delta=next*velocity*h+(yaw*Vector3.forward-next*Vector3.forward)*Middle;
                    to+=delta;
                    if(ramp)
                    {
                        to.y=deck+Vector3.Dot(grade,delta);
                        if(!Street.IsRamp(to) && to.y>Street.Height(to)+.20f)
                        {
                            Airborne=true;
                            lip=new LaunchRamp.Edge(to,grade,0,Mathf.Abs((yaw*Vector3.forward).x)*Base*.5f);
                            launch=delta/h;
                            vertical=Vector3.Dot(grade,launch);
                            airYaw=tyres.Yaw;
                            takeoffYaw=next.eulerAngles.y;
                            airControls=new AirControls(VehicleMass.Coach,Base,Track,true);
                            airRates=Vector3.zero;
                            airTilt=airBank=0;
                            tyres.Lift();
                        }
                        next=SurfaceRotation(next,grade);
                    }

                }
                else next=rotation;
            }

            if((to!=from || Airborne) && street.BlocksCar(hulls,Base,Track,from,rotation,to,next,out var point,out var normal,out var vehicle,Middle,this))
            {
                CrashContact.Sweep(this,walk.CrashTarget(vehicle,out _),from,rotation,to,next,point,normal,h);
                if(!vehicle && !Airborne && !Street.IsRamp(from) &&
                    ChassisSlide.GuideAlongWall(street,hulls,Base,Track,Middle,from,rotation,ref to,next,
                        normal,Speed,h,ref tyres,out var guided))
                    Speed=guided;
                else
                {
                    var axleVelocity=(to-from+(next*Vector3.forward-rotation*Vector3.forward)*Middle)/h;
                    if(!Airborne && !walk.RoadImpact(root,vehicle,point,normal,axleVelocity) && !vehicle)
                        Slide.Scrape(axleVelocity,normal,tyres.Yaw,point-AxleCentre,VehicleMass.Coach);
                    contact=.19f;
                    launch=Airborne?Vector3.ProjectOnPlane(ChassisSlide.AlongSurface(launch,normal),Vector3.up):Vector3.zero;
                    airYaw=Speed=gas=0;
                    tyres.ClearMotion();
                    to=from;
                    next=rotation;
                }
            }
            GroundRide.Targets ground=default;
            if(!Airborne && !deckSupported)ground=Settle(ref to,ref next,h);
            else {ride.Lift();travel=Vector4.zero;}
            if(to!=from || next!=rotation || Airborne)root.SetPositionAndRotation(to,next);
            float rolling=Airborne?Speed:tyres.Velocity.z;
            spin=Mathf.Repeat(spin+rolling/Radius*Mathf.Rad2Deg*h,360);
            if(!Airborne)rearOffset=Mathf.Repeat(rearOffset+(hand?-rolling:tyres.WheelSpin)*Mathf.Rad2Deg*h/Radius,360);
            float accel=Mathf.Clamp((Speed-before)/h,-10,8);
            var body=VehicleMass.Coach;
            float lean=Airborne?0:Mathf.Clamp(tyres.LateralLoad*body.RollPerG/Gravity,-5.7f,5.7f);
            body.Spring(ref pitch,ref pitchRate,ground.Pitch-accel*body.PitchPerG/Gravity,1,h);
            body.Spring(ref roll,ref rollRate,ground.Roll+lean,.85f,h);
            float roadRate=ground.Rise/h;
            bounceRate-=roadRate;
            body.Spring(ref bounce,ref bounceRate,ground.Heave,1.24f,h);
            bounceRate+=roadRate;
            bounce=Mathf.Clamp(bounce,-.10f,.11f);
        }

        static Quaternion SurfaceRotation(Quaternion yaw,Vector3 slope)
        {
            float pitch=-Mathf.Atan(Vector3.Dot(yaw*Vector3.forward,slope))*Mathf.Rad2Deg;
            float roll=Mathf.Atan(Vector3.Dot(yaw*Vector3.right,slope))*Mathf.Rad2Deg;
            return yaw*Quaternion.Euler(pitch,0,roll);
        }

        // The coach root sits on the mean axle plane. During a jump, use the
        // four actual wheel contact points to decide when the body has landed.
        // A centre-height test can settle one end early on a kerb or an uneven
        // road and makes the cabin appear to snap level.
        float WheelClearance(Vector3 centre,Quaternion orientation)
        {
            float clearance=float.PositiveInfinity;
            foreach(float axle in new[]{Front,Rear})
                foreach(float side in new[]{-Track,Track})
                {
                    var point=centre+orientation*(Vector3.forward*axle+Vector3.right*side);
                    clearance=Mathf.Min(clearance,point.y-Street.WheelHeight(point,Radius));
                }
            return clearance;
        }

        GroundRide.Targets Settle(ref Vector3 to,ref Quaternion next,float h)
        {
            // Keep the walkable cabin and door on the wheel plane. The sprung
            // shell and each hub carry only their displacement from that plane.
            var yaw=Quaternion.Euler(0,next.eulerAngles.y,0);
            float oldPitch=Mathf.DeltaAngle(0,root.eulerAngles.x)+pitch;
            float oldRoll=Mathf.DeltaAngle(0,root.eulerAngles.z)+roll;
            float bodyY=AxleCentre.y+bounce;
            var target=ride.Sample(to+yaw*Vector3.forward*Middle,yaw,Base,Track,Radius,
                bodyY,oldPitch,oldRoll,h,1,true);
            var hubs=ride.Offsets;
            float rise=(hubs.x+hubs.y-hubs.z-hubs.w)/(2*Base);
            float bank=(hubs.y+hubs.w-hubs.x-hubs.z)/(4*Track);
            float planePitch=-Mathf.Atan(rise)*Mathf.Rad2Deg,planeRoll=Mathf.Atan(bank)*Mathf.Rad2Deg;
            to.y=target.Height-rise*Middle;
            next=yaw*Quaternion.Euler(planePitch,0,planeRoll);
            float z=rise*Base*.5f,x=bank*Track;
            travel=hubs-new Vector4(z-x,z+x,-z-x,-z+x);
            pitch=oldPitch-planePitch;roll=oldRoll-planeRoll;
            bounce=Mathf.Clamp(bodyY+target.Rise-target.Height,-.1f,.11f);
            target.Pitch-=planePitch;target.Roll-=planeRoll;
            return target;
        }

        void Fly(ref Vector3 to,ref Quaternion next,float h,float steering,float pitchCommand,bool turn)
        {
            next*=Quaternion.AngleAxis(airYaw*h*Mathf.Rad2Deg,Vector3.up);
            airYaw*=Mathf.Exp(-1.7f*h);
            to+=launch*h;
            to.y+=(vertical-.5f*Gravity*h)*h;
            vertical-=Gravity*h;
            bool onLip=lip.Support(ref to,ref launch,ref vertical,next,Length,Width,h,Gravity,out var plane);
            if(!onLip && occupied)
            {
                // A long coach can trim a jump, with less authority and less
                // clearance than a car. Measure the envelope at the bumpers.
                airControls.Drive(ref airRates,steering,pitchCommand,turn,h);
                airRates*=Mathf.Exp(-.18f*h);
                next*=Quaternion.AngleAxis(airRates.y*h*Mathf.Rad2Deg,Vector3.up);
                airTilt=Mathf.Clamp(airTilt+airRates.x*h*Mathf.Rad2Deg,-18,18);
                airBank=Mathf.Clamp(airBank+airRates.z*h*Mathf.Rad2Deg,-23,23);
                if(Mathf.Abs(airTilt)>=18)airRates.x=0;
                if(Mathf.Abs(airBank)>=23)airRates.z=0;
            }
            var local=Quaternion.Inverse(next)*launch;
            Speed=local.z;
            float wheelClearance=WheelClearance(to,next);
            if(!onLip && vertical<0 && wheelClearance<=0)
            {
                audio.Land(-vertical);
                bounceRate=-Mathf.Min(1.7f,-vertical*.35f);
                tyres.TouchDown(local);
                tyres.Yaw=airYaw+airRates.y;
                Speed=Mathf.Sign(local.z)*tyres.Velocity.magnitude;
                if(Speed*(gear==0?-1:1)<0)gear=Speed<0?0:1;
                Airborne=false;
                vertical=0;
                to.y-=wheelClearance;
                return;
            }
            if(onLip)next=SurfaceRotation(next,plane);
            else
            {
                float desired=-Mathf.Atan2(vertical,Mathf.Max(6,launch.magnitude))*Mathf.Rad2Deg;
                float airPitch=Mathf.MoveTowardsAngle(root.eulerAngles.x,Mathf.Clamp(desired+airTilt,-27,24),38*h);
                float bank=Mathf.MoveTowardsAngle(root.eulerAngles.z,airBank,65*h);
                float clearance=Mathf.Max(0,wheelClearance);
                float reach=Length*Mathf.Abs(Mathf.Sin(airPitch*Mathf.Deg2Rad))+
                    Width*Mathf.Abs(Mathf.Sin(bank*Mathf.Deg2Rad));
                float support=Mathf.Min(1,clearance/Mathf.Max(.01f,reach));
                next*=Quaternion.Euler(Mathf.DeltaAngle(0,airPitch)*support,0,Mathf.DeltaAngle(0,bank)*support);
            }
        }

        internal void View(float dt)
        {
            if(!occupied || dt<=0)return;
            var cam=walk.view;
            float mx=Probe.Active?0:Input.GetAxisRaw("Mouse X")*2.35f*walk.menu.Sensitivity;
            float my=Probe.Active?0:Input.GetAxisRaw("Mouse Y")*1.93f*walk.menu.Sensitivity;
            bool rear=!Probe.Active && !walk.menu.Phone.Visible && !walk.menu.Phone.Open && Input.GetMouseButton(2);
            if(driveCamera.ChangeRear(rear))HDCamera.GetOrCreate(cam).Reset();
            orbit=Mathf.DeltaAngle(0,orbit+mx);
            look=Mathf.Clamp(look-my,-18,36);
            if(Mathf.Abs(mx)+Mathf.Abs(my)>.01f)lookDelay=1.35f;
            else lookDelay-=dt;
            if(lookDelay<0 && Mathf.Abs(Speed)>.6f)
            {
                float settle=1-Mathf.Exp(-3.1f*dt);
                orbit=Mathf.LerpAngle(orbit,0,settle);
                look=Mathf.Lerp(look,0,settle);
            }
            float velocity=Airborne?launch.magnitude:Speed;
            driveCamera.TrackSlide(Slide,root,ref velocity,out float drift,tyres.SlideAngle);
            driveCamera.Step(velocity,drift,tyres.LateralLoad,Airborne,lookDelay>0 || rear,dt);
            float facing=flightView.Follow(root.eulerAngles.y+driveCamera.Chase,takeoffYaw,launch,vertical,Airborne,dt);
            follow=driveCamera.Follow(follow,facing,true,dt);
            var pivot=root.position+Vector3.up*(2.06f+flightView.Height)+
                Quaternion.Euler(0,follow,0)*Vector3.right*driveCamera.Side;
            float pitch=19+(rear?0:look)+flightView.Pitch+driveCamera.Pitch;
            float azimuth=follow+(rear?180:orbit)+driveCamera.Yaw;
            var rotation=Quaternion.Euler(pitch,azimuth,driveCamera.Roll);
            float max=10.6f+1.5f*driveCamera.Pullback+flightView.Pullback;
            float length=Car.ClearBoom(pivot,rotation*Vector3.back,max);
            reach=Mathf.Min(length,Mathf.MoveTowards(reach,length,dt*6.6f));
            // Rise over the roof if the rear is parked against a wall.
            float tight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(8,4.9f,reach));
            if(tight>0)
            {
                pitch=Mathf.Lerp(pitch,Mathf.Max(pitch,69),tight);
                rotation=Quaternion.Euler(pitch,azimuth,driveCamera.Roll);
                length=Car.ClearBoom(pivot,rotation*Vector3.back,Mathf.Max(reach,5.3f));
            }
            else length=reach;
            cam.cullingMask=~0;
            cam.nearClipPlane=.09f;
            cam.fieldOfView=driveCamera.Fov+12*tight;
            cam.transform.SetPositionAndRotation(pivot+rotation*Vector3.back*length,rotation);
        }

        public void Dispose()
        {
            crashDebris?.Dispose();
            audio.Dispose();
            dust.Dispose();
            foreach(var beam in beams)if(beam)Object.Destroy(beam.gameObject);
        }
    }
}
