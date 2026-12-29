#if UNITY_EDITOR
using System;
using UnityEngine;

namespace ABQ
{
    // One small editor fixture, no scene generation or saved-game access.
    public static class GroundDriveCheck
    {
        const float H=1f/120;
        static readonly Quaternion East=Quaternion.Euler(0,90,0);
        static Vector3 Start(float z)=>new(-7500,0,z);
        static void Need(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException("ABQ GROUND failure: "+detail);
        }

        static void DriveResponse()
        {
            Need(DrivePad.Stick(.1f)==0 && DrivePad.Stick(-.1f)==0 &&
                DrivePad.Stick(.6f)==-DrivePad.Stick(-.6f) && DrivePad.Stick(1)==1,"stick dead zone");
            Need(DrivePad.Trigger(-1,true)==0 && DrivePad.Trigger(0,false)==0 &&
                DrivePad.Trigger(1,true)==1 && DrivePad.Trigger(1,false)==1,"trigger endpoints");
            for(int i=1;i<=10;i++)
            {
                float travel=.1f*i;
                float right=DrivePad.Trigger(travel,false),left=DrivePad.Trigger(2*travel-1,true);
                Need(Mathf.Abs(left-right)<.0001f && DrivePad.Pedal(1,left,false,out float brake)==1 &&
                    brake==left && DrivePad.Pedal(right,1,true,out float stop)==-1 && stop==right,"independent pedals "+i);
            }
            Need(DrivePad.Pedal(0,1,false,out float service)==-1 && service==0 &&
                DrivePad.Pedal(1,0,true,out service)==1 && service==0,"single pedal direction changes");
            Need(DrivePad.MenuKey(true)!=KeyCode.JoystickButton7 &&
                DrivePad.MenuKey(true)!=DrivePad.RearKey(true) && DrivePad.MenuKey(false)!=DrivePad.RearKey(false),
                "pause, rear and direct Sony R2 are distinct");
            Need(DrivePad.LookRate(new Vector2(.1f,.1f))==Vector2.zero &&
                DrivePad.LookRate(Vector2.right).x>170 && DrivePad.LookRate(Vector2.left).x< -170 &&
                DrivePad.LookRate(Vector2.up).y>90,"radial right stick and look directions");
            var glance=ChassisSlide.AlongSurface(new Vector3(16,-4,3),Vector3.back);
            Need(glance==new Vector3(16,-4,0) &&
                ChassisSlide.AlongSurface(glance+Vector3.back,Vector3.back)==glance+Vector3.back,"parallel velocity");
            var a=VehicleMass.Mesa;var b=VehicleMass.Coach;
            float impulse=VehicleMass.ContactImpulse(a,b,0,0,14);
            float v=14-impulse/a.Kg;
            Need(Mathf.Abs(v-impulse/b.Kg)<.0001f && v>0,"impact rebound");
            float turn=0;
            foreach(int fps in new[]{30,60,144})
            {
                var controls=new AirControls(a,2.75f,.794f);
                var q=Quaternion.identity;Vector3 spin=default;
                int subs=Mathf.CeilToInt(120f/fps);
                for(int i=0;i<fps*subs;i++)
                    q=controls.Integrate(q,ref spin,i<fps*subs/2?.65f:0,0,false,1f/(fps*subs));
                float angle=-Mathf.DeltaAngle(0,q.eulerAngles.z);
                Need(angle>10 && spin.z<0 && (turn==0 || Mathf.Abs(turn-angle)<.4f),"air inertia "+fps);
                turn=angle;
            }
            Debug.Log($"ABQ GROUND input, air inertia 30/60/144={turn:F2}deg, glancing exit={glance}, pair={v:F2}m/s");
        }

        static void Surfaces()
        {
            var slab=new GameObject("QA long desert seam").AddComponent<BoxCollider>();
            try
            {
                slab.size=new Vector3(12435,.5f,50.35f);
                slab.center=new Vector3(6282.5f,-.30f,-54.825f);
                Physics.SyncTransforms();
                for(int i=0;i<80;i++)
                {
                    var p=new Vector3(267.4f+i*.12f,0,-29.06f-i*.013f);
                    Need(Street.WheelHeight(p,.355f)<=-.0499f && Street.WheelHeight(p,.335f)<=-.0499f,
                        "raised tyre on flat desert seam "+p);
                }
            }
            finally{UnityEngine.Object.DestroyImmediate(slab.gameObject);}
            Need(Street.TyreSurface(Start(-3855))==RoadCompound.Pavement,"asphalt");
            Need(Street.TyreSurface(Start(-3845.9f))==RoadCompound.Gravel,"gravel");
            Need(Street.TyreSurface(Start(-3825))==RoadCompound.Sand,"sand");
            Need(Street.TyreSurface(JesseHouseSite.Centre+new Vector3(8,0,6))==RoadCompound.Grass,"lawn");
            Need(Street.TyreSurface(new Vector3(178,0,Street.LaunchZ))==RoadCompound.Pavement,"launch ramp");
            GroundRide ride=default;
            var mixed=ride.Footprint(Start(-3846.9f),East,2.75f,.794f,VehicleMass.Mesa,0,0,H);
            var split=ride.Feedback(VehicleMass.Mesa,1,1,0,true);
            Need(split.Loose==5 && split.Dust==5 && Mathf.Abs(split.LooseShare-.5f)<.01f &&
                split.Smoke(0,20)==0 && split.Smoke(1,20)>.8f,"paved right tyres smoke while left tyres raise dust");
            var still=ride.Feedback(VehicleMass.Mesa,1,0,0,true);
            var spinning=ride.Feedback(VehicleMass.Mesa,1,0,8,true);
            Need(CarAudio.ScrubLevel(0,still)==0 && CarAudio.ScrubLevel(0,spinning)>.9f &&
                spinning.Smoke(1,0)>.4f && spinning.Smoke(3,0)==0,"stationary drive axle spin only");
            var flying=ride.Feedback(VehicleMass.Mesa,1,1,8,false);
            Need(flying.Down==0 && CarAudio.ScrubLevel(20,flying)==0 && flying.Smoke(1,20)==0,"no airborne tyre effects");
            var heavyLeft=ride.Footprint(Start(-3846.9f),East,2.75f,.794f,VehicleMass.Mesa,.12f,8,.12f);
            Need(ride.Feedback(VehicleMass.Mesa,1,1,0,true).LooseShare>split.LooseShare,"road noise follows outside load");
            var w=ride.Loads;
            Need(mixed.Front>.76f && mixed.Front<1 && mixed.Split>.15f &&
                heavyLeft.Front<mixed.Front && w.x>w.y && w.x>w.z,"split grip and weight transfer");
            float maxStep=0,last=heavyLeft.Front;
            for(int i=0;i<60;i++)
            {
                var patch=ride.Footprint(Start(-3846.9f+i*.12f),East,2.75f,.794f,VehicleMass.Mesa,0,0,H);
                maxStep=Mathf.Max(maxStep,Mathf.Abs(last-patch.Front));
                last=patch.Front;
            }
            Debug.Log($"ABQ GROUND split={mixed.Split:F3} outer/front load={w.x:F3} maxGripStep={maxStep:F3}");
            Need(maxStep<.065f && last<.56f,"progressive shoulder transition");
        }

        static void Road(int id)
        {
            bool pickup=id==1,coach=id==2;
            var mass=coach?VehicleMass.Coach:VehicleMass.ForCar(pickup);
            float wheelbase=coach?4.521f:pickup?2.974f:2.75f,track=coach?1:pickup?.734f:.794f;
            float Straight(float z,bool brake,out float peakSpin)
            {
                GroundRide ride=default;
                CarTraction tyres=default;
                float speed=brake?60/3.6f:0,distance=0;
                peakSpin=0;
                for(int i=0;i<(brake?900:360);i++)
                {
                    var p=Start(z)+Vector3.right*distance;
                    tyres.SetContact(ride.Footprint(p,East,wheelbase,track,mass,tyres.FrontShift,tyres.LateralLoad,H));
                    var v=speed;
                    float pedal=Mathf.Min(1,(i+1)*H*(brake?7.5f:3.2f));
                    speed=tyres.ApplyForces(mass,v,brake?0:mass.Push(v)*pedal,brake?pedal:0,
                        1,mass.Drag(v),wheelbase,0,H);
                    tyres.Step(0,speed,brake?0:pedal,brake?pedal:0,false,false,pickup,wheelbase,1,0,0,H,coach);
                    peakSpin=Mathf.Max(peakSpin,Mathf.Abs(tyres.WheelSpin));
                    distance+=H*(speed+v)*.5f;
                    Need(speed>=0 && (!brake || speed<=v) && Mathf.Abs(tyres.Yaw)<.00001f,"straight forces");
                    if(brake && speed==0)return distance;
                }
                Need(!brake,"stopping distance");
                return speed*3.6f;
            }
            float stop=Straight(-3855,true,out _),looseStop=Straight(-3825,true,out _);
            float dry=Straight(-3855,false,out float spin),sand=Straight(-3825,false,out float looseSpin);
            Debug.Log($"ABQ GROUND kg={mass.Kg} stop60 asphalt/sand={stop:F2}/{looseStop:F2}m speed3s={dry:F1}/{sand:F1}km/h peakSpin={spin:F2}/{looseSpin:F2}m/s");
            Need(stop>14 && stop<30 && looseStop>stop*1.25f && dry>sand && sand>5,"surface response "+id);
            if(!coach)Need(spin<.05f && looseSpin>.25f,"driven wheelspin "+id);
            if(coach)return;
            CarTraction t=default;
            float slideSpeed=20;
            for(int i=0;i<54;i++)
            {
                slideSpeed=t.ApplyForces(mass,slideSpeed,0,.7f,1,mass.Drag(slideSpeed),wheelbase,0,H);
                t.Step(1,slideSpeed,0,0,true,false,pickup,wheelbase,1,0,0,H);
            }
            var coast=t;
            float entry=Mathf.Abs(t.SlideAngle);
            for(int i=0;i<27;i++)
            {
                t.ApplyForces(mass,slideSpeed,0,0,1,0,wheelbase,0,H);
                coast.ApplyForces(mass,slideSpeed,0,0,1,0,wheelbase,0,H);
                t.Step(-1,slideSpeed,0,0,false,false,pickup,wheelbase,1,0,0,H);
                coast.Step(0,slideSpeed,0,0,false,false,pickup,wheelbase,1,0,0,H);
            }
            float opposed=Mathf.Abs(t.SlideAngle);
            for(int i=0;i<180;i++)t.Step(0,slideSpeed,0,0,false,false,pickup,wheelbase,1,0,0,H);
            Debug.Log($"ABQ GROUND kg={mass.Kg} drift={entry:F1} coast={Mathf.Abs(coast.SlideAngle):F1} counter={opposed:F1} settled={t.SlideAngle:F3}deg");
            Need(entry>10 && entry<35 && opposed<Mathf.Abs(coast.SlideAngle)*.8f &&
                Mathf.Abs(t.SlideAngle)<.1f,"drift recovery "+id);
        }

        static void Kerb(int id)
        {
            bool coach=id==2;
            var mass=coach?VehicleMass.Coach:VehicleMass.ForCar(id==1);
            float length=coach?4.521f:id==1?2.974f:2.75f,track=coach?1:id==1?.734f:.794f;
            float radius=coach?.475f:id==1?.335f:.355f;
            var origin=Start(-3855);origin.y=Street.Height(origin);
            var box=new GameObject("QA left tyre step").AddComponent<BoxCollider>();
            try
            {
                box.size=new Vector3(.84f,.18f,.54f);
                box.transform.position=origin+new Vector3(0,.09f,track);
                Physics.SyncTransforms();
                GroundRide ride=default;
                float y=origin.y,dy=0,pitch=0,dp=0,roll=0,dr=0;
                float fl=0,bl=0,right=0,peakRoll=0,maxDelta=0,afterEdge=0;
                int frontFrame=-1,rearFrame=-1;
                for(int i=0;i<420;i++)
                {
                    var p=origin+Vector3.right*(-4+5*i*H);
                    var t=ride.Sample(p,East,length,track,radius,y,pitch,roll,H,1,coach);
                    Need(!t.Unsupported,"one kerb cannot detach the whole car");
                    var v=ride.Offsets+Vector4.one*(t.Height-origin.y);
                    fl=Mathf.Max(fl,v.x);bl=Mathf.Max(bl,v.z);
                    right=Mathf.Max(right,Mathf.Max(Mathf.Abs(v.y),Mathf.Abs(v.w)));
                    if(v.x>.13f && frontFrame<0)frontFrame=i;
                    if(v.z>.13f && rearFrame<0)rearFrame=i;
                    float along=p.x+length*.5f-origin.x;
                    if(along>.42f+radius)afterEdge=Mathf.Max(afterEdge,v.x);
                    float last=y;
                    mass.Spring(ref pitch,ref dp,t.Pitch,1,H);
                    mass.Spring(ref roll,ref dr,t.Roll,.88f,H);
                    mass.Spring(ref y,ref dy,t.Height+t.Heave,1.22f,H);
                    maxDelta=Mathf.Max(maxDelta,Mathf.Abs(y-last));
                    peakRoll=Mathf.Max(peakRoll,Mathf.Abs(roll));
                }
                Debug.Log($"ABQ GROUND kg={mass.Kg} left={fl:F3}/{bl:F3}m right={right:F4}m axleDelay={(rearFrame-frontFrame)*H:F2}s droopGap={afterEdge:F3}m roll={peakRoll:F2}deg stepY={maxDelta:F4}m settled={y-origin.y:F4}m");
                Need(frontFrame>0 && Mathf.Abs((rearFrame-frontFrame)*H-length/5)<.025f &&
                    Mathf.Abs(fl-.18f)<.005f && Mathf.Abs(bl-.18f)<.005f && right<.005f,"independent wheel heights "+id);
                Need(afterEdge>.005f && maxDelta<.012f && peakRoll>.45f && peakRoll<8 &&
                    Mathf.Abs(y-origin.y)<.003f && Mathf.Abs(roll)<.08f,"damped suspension "+id);
                var clear=origin+Vector3.right*14;
                var free=ride.Sample(clear,East,length,track,radius,origin.y+.2f,0,0,H,1,coach);
                Need(free.Unsupported,"all tyres at rebound stop over a drop");
                var deck=new Vector3(Street.LaunchEnd-1,0,Street.LaunchZ);
                Need(Street.RampSurface(deck,out deck.y,out var grade),"deck height");
                Need(Street.BodySurface(deck,radius,out float floor,out var normal) && floor>=deck.y &&
                     Mathf.Abs(Vector3.Dot(normal,Vector3.right+grade.x*Vector3.up))<.0001f,"contact normal follows the deck");
            }
            finally{UnityEngine.Object.DestroyImmediate(box.gameObject);}
        }

        public static void Run()
        {
            var args=Environment.GetCommandLineArgs();
            int key=Array.IndexOf(args,"-abqGroundPart");
            string scope=key>=0 && key+1<args.Length?args[key+1]:"all";
            Need(scope=="all" || scope=="surface" || scope=="road" || scope=="kerb","test scope");
            if(scope=="all" || scope=="surface")Surfaces();
            if(scope=="all" || scope=="road")
            {
                DriveResponse();
                CarTractionCheck.Run();
                for(int id=0;id<3;id++)Road(id);
            }
            if(scope=="all" || scope=="kerb")for(int id=0;id<3;id++)Kerb(id);
            Debug.Log("ABQ GROUND PASS "+scope);
        }

        public static void CheckVehicles()
        {
            Run();
            CrashDriveCheck.Run();
        }
    }
}
#endif
