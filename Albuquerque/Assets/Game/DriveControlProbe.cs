using System.Collections;
using UnityEngine;

namespace ABQ
{
    internal sealed partial class Mesa
    {
        // Read actual mesh transforms. Removing the rest pose and taking
        // the axle axis cancels rolling even when the tread is upside down.
        internal float MountedWheelAngle(int index)
        {
            var rest=elCamino?wheelRest[index]:index%2==1?RightWheelFlip:Quaternion.identity;
            var local=Quaternion.Inverse(axlePlane)*wheels[index].localRotation*Quaternion.Inverse(rest);
            var axis=local*Vector3.right;
            return Mathf.Atan2(-axis.z,axis.x)*Mathf.Rad2Deg;
        }
    }

    internal sealed partial class Car
    {
        internal bool MeasurePedals()
        {
            if(!Probe.Active)return false;
            Vector3 start=new(-7500,0,-3855);
            float Run(float pedal,int fps,out float pitch,float service=0)
            {
                ImpactFixture(start,pedal>0 && service==0?0:20);
                state=State.Driving;Running=true;unattended=false;direction=gear=1;
                tilt=lean=bounce=tiltRate=leanRate=bounceRate=0;
                brake=gas=shiftWait=directionWait=0;
                for(int i=0;i<fps;i++)Dynamics(new Vector2(0,pedal),false,1f/fps,0,service);
                pitch=tilt;
                return Speed;
            }
            float quarter=Run(-.25f,60,out float soft),half=Run(-.5f,60,out float mid);
            float full=Run(-1,60,out float hard);
            float low=Run(-.5f,30,out _),high=Run(-.5f,144,out _);
            float gentle=Run(.5f,60,out _),floor=Run(1,60,out float squat);
            float overlap=Run(.5f,60,out _,1);
            bool mixed=direction==1 && Mathf.Abs(gas-.5f)<.001f && brake>.99f && overlap>full && overlap<20;
            Debug.Log($"ABQ PEDALS {DisplayName} overlap gas={gas:F2} brake={brake:F2} speed={overlap:F3} gear={direction}");
            Debug.Log($"ABQ PEDALS {DisplayName} 20m/s brake25/50/100={quarter:F3}/{half:F3}/{full:F3} pitch={soft:F2}/{mid:F2}/{hard:F2} gas50/100={gentle:F3}/{floor:F3} squat={squat:F2} delta30-144={Mathf.Abs(low-high):F4}");
            ImpactFixture(start,0);
            return mixed && quarter>half+1 && half>full+2 && soft>0 && mid>soft && hard>mid &&
                   gentle>0 && floor>gentle && squat<0 && Mathf.Abs(low-high)<.04f;
        }

        internal bool MeasureNoseDrop()
        {
            if(!Probe.Active)return false;
            ImpactFixture(new Vector3(80,0,-22.7f),4);
            airPitch=33;
            airRoll=airYaw=tilt=lean=bounce=tiltRate=leanRate=bounceRate=0;
            StartFlight(Position+Vector3.up*5,Root.rotation,Vector3.right*4+Vector3.down*2,0,0);
            for(int i=0;i<360 && Airborne && DentedParts==0;i++)Coast(1f/120);
            Debug.Log($"ABQ DROP {DisplayName} up={Root.up.y:F3} groups={DentedParts} hit={LandingSpeed:F2} condition={Condition:F3}");
            return Root.up.y>.6f && DentedParts>0 && Condition<1 && LandingSpeed>3;
        }

        internal bool MeasureEngine()
        {
            if(!Probe.Active)return false;
            ImpactFixture(new Vector3(-7500,0,-3855),0);
            float stock=ProbeFullThrottle(out float first);
            bool ok=Mathf.Abs(stock-SpeedLimit(IsJesse,0))<.01f && first>0;
            for(int level=1;level<=3;level++)
            {
                if(!Tune(ServicePart.Engine,level))return false;
                float gain=level==1?1.15f:level==2?1.30f:1.50f;
                ok&=Mathf.Abs(MaximumSpeed-stock*(1+.1f*level))<.01f;
                for(int i=0;i<5;i++)
                {
                    float v=stock*i*.2f;
                    MotorForces(IsJesse,v,1,0,1,out float baseDrive,out float baseDrag);
                    MotorForces(IsJesse,v,1,level,1,out float drive,out float drag);
                    ok&=Mathf.Abs((drive-drag)/(baseDrive-baseDrag)-gain)<.0001f;
                }
            }
            float tuned=ProbeFullThrottle(out float last);
            Debug.Log($"ABQ DRIVE ENGINE {DisplayName} km/h={stock*3.6f:F1}->{tuned*3.6f:F1} 0-100={first:F2}->{last:F2}s");
            ok&=Mathf.Abs(tuned-stock*1.30f)<.01f && last>0 && last<first*.80f;
            return Tune(ServicePart.Engine,0) && ok;
        }

        internal bool MeasureSteering()
        {
            if(!Probe.Active)return false;
            var run=MassRoadTest();
            const float h=1f/120;
            float peak=0;
            float Swerve(int sign,int rate)
            {
                CarTraction t=default;
                float heading=0;
                for(int i=0;i<rate*2;i++)
                {
                    float steer=i<rate/2?sign:i<rate?-sign:0;
                    t.Step(steer,25,0,0,false,false,IsJesse,model.Wheelbase,1,0,0,1f/rate);
                    peak=Mathf.Max(peak,Mathf.Abs(t.Yaw));
                    heading+=t.Yaw/rate;
                }
                return heading*Mathf.Rad2Deg;
            }
            float left=Swerve(-1,60),right=Swerve(1,120);
            for(int i=0;i<120;i++)Dynamics(Vector2.zero,false,h);
            Debug.Log($"ABQ DRIVE STEER {DisplayName} initial={run.yawEarly:F2}deg 2s={run.turn:F2}deg roll={run.lean:F2}deg peakYaw90={peak*Mathf.Rad2Deg:F2}deg/s residual={turnRate:F4} symmetry={left+right:F3}");
            return run.TurnIn(false) && Mathf.Abs(turnRate)<.01f && Mathf.Abs(left+right)<.8f &&
                peak>.54f && peak<.62f && !OnSide;
        }

        internal bool MeasureKeyWheels()
        {
            if(!Probe.Active)return false;
            const float h=1f/120;
            void Begin(float kmh)
            {
                ImpactFixture(new Vector3(-7500,0,-3855),kmh/3.6f);
                state=State.Driving;Running=true;unattended=false;
            }
            void Hold(int side,int ticks)
            {
                for(int i=0;i<ticks;i++)Dynamics(new Vector2(side,1),false,h);
            }
            Begin(90);
            float start=Heading;
            Hold(-1,12);
            float tap=model.MountedWheelAngle(0);
            Hold(0,60);
            float trim=Mathf.DeltaAngle(start,Heading);
            bool settled=Mathf.Abs(model.MountedWheelAngle(0))<.1f && Mathf.Abs(turnRate)<.01f;
            Begin(60);
            Hold(-1,54);
            float left=model.MountedWheelAngle(0);
            Hold(1,18);
            bool reversed=turnRate>0 && model.MountedWheelAngle(1)>0;
            Hold(1,18);
            float frontL=model.MountedWheelAngle(0),frontR=model.MountedWheelAngle(1);
            float rear=Mathf.Max(Mathf.Abs(model.MountedWheelAngle(2)),Mathf.Abs(model.MountedWheelAngle(3)));
            Debug.Log($"ABQ KEY WHEELS {DisplayName} 90kmh tap100ms={tap:F2} heading600ms={trim:F2} settled={settled} 60kmh left={left:F2} reversed150ms={reversed} frontL={frontL:F2} frontR={frontR:F2} rear={rear:F3}");
            return tap< -8 && trim< -2 && trim> -6 && settled && left< -20 && reversed &&
                frontL>16 && frontR>frontL+2 && frontR<30 && rear<.05f && !OnSide;
        }

        internal bool MeasureHandling(Car other)
        {
            if(!Probe.Active)return false;
            const float h=1f/120,initial=60f/3.6f;
            // The horizontal and southbound roads meet here, leaving room for the turn.
            Vector3 start=new(-10222,0,-3850);
            int untouched=other.HandlingLevel;
            float factory=0,previous=0;
            bool ok=true;
            for(int level=0;level<=3;level++)
            {
                ImpactFixture(start,0);
                if(!Tune(ServicePart.Handling,level))return false;
                float gain=1+.1f*level;
                ok&=Mathf.Abs(HandlingFactor-gain)<.0001f && other.HandlingLevel==untouched;
                CarTraction t=default;
                for(int i=0;i<240;i++)
                    t.Step(1,initial,0,0,false,false,IsJesse,model.Wheelbase,1,0,0,h,handling:HandlingFactor);
                if(level==0)factory=t.Yaw;
                ok&=factory>0 && Mathf.Abs(t.Yaw/factory-gain)<.002f;
                // Exercise the real call site too. Let it coast and scrub speed.
                ImpactFixture(start,initial);
                state=State.Driving;Running=true;unattended=false;direction=gear=1;
                gas=brake=shiftWait=directionWait=tilt=lean=bounce=tiltRate=leanRate=bounceRate=0;
                float heading=Heading;
                for(int i=0;i<240;i++)Dynamics(Vector2.right,false,h);
                float turn=Mathf.DeltaAngle(heading,Heading);
                ok&=turn>previous+4 && !OnSide;
                previous=turn;
                Debug.Log($"ABQ DRIVE HANDLING {DisplayName} level={level} yaw60={t.Yaw*Mathf.Rad2Deg:F2}deg/s gain={t.Yaw/factory:F3} coast2s={turn:F2}deg");
            }
            ImpactFixture(start,0);
            string json=JsonUtility.ToJson(CaptureCar());
            var saved=JsonUtility.FromJson<SavedCar>(json);
            ok&=saved.Valid() && saved.handling==3 && !Tune(ServicePart.Handling,4);
            var old=JsonUtility.FromJson<SavedCar>(json.Replace("\"handling\":3,",""));
            RestoreCar(old);
            ok&=old.Valid() && HandlingLevel==0;
            RestoreCar(saved);
            ok&=HandlingLevel==3 && other.HandlingLevel==untouched;
            saved.handling=4;ok&=!saved.Valid();
            saved.handling=-1;ok&=!saved.Valid();
            return Tune(ServicePart.Handling,0) && ok;
        }

        internal bool MeasureFlight(int mode,ref Vector2 baseline)
        {
            if(!Probe.Active)return false;
            const float h=1f/120;
            bool edgeRun=mode==4,tuned=mode==5;
            var approach=new Vector3(Street.LaunchStart-5,0,Street.LaunchZ+(edgeRun?Street.LaunchHalfWidth-.22f:0));
            ImpactFixture(approach,0);
            if(!Tune(ServicePart.Handling,tuned?3:0))return false;
            ImpactFixture(approach,27);
            state=State.Driving;Running=true;unattended=rocking=false;direction=1;gear=2;
            tilt=lean=bounce=tiltRate=leanRate=bounceRate=airPitch=airRoll=0;
            brake=gas=shiftWait=directionWait=0;
            for(int i=0;i<300 && !freeBody;i++)Dynamics(Vector2.zero,false,h);
            if(!freeBody)return false;
            Vector3 initial=FlightVelocity;
            Quaternion attitude=Root.rotation;
            float steer=mode==1 || mode==3 || tuned?1:mode==-1?-1:0;
            float pitch=mode==2?1:mode==-2?-1:0;
            float peak=0;
            for(int i=0;i<48;i++)
            {
                var old=Root.rotation;
                Dynamics(new Vector2(steer,1),mode==3,h,pitch);
                peak=Mathf.Max(peak,Quaternion.Angle(old,Root.rotation));
            }
            Vector3 delta=(Quaternion.Inverse(attitude)*Root.rotation).eulerAngles;
            float roll=Mathf.DeltaAngle(0,delta.z),nose=Mathf.DeltaAngle(0,delta.x),yaw=Mathf.DeltaAngle(0,delta.y);
            float drift=Vector3.Distance(FlightVelocity,initial-Vector3.up*(Gravity*48*h));
            bool ok=freeBody && drift<.002f && peak<(edgeRun?2.1f:.75f);
            if(mode==3)ok&=yaw>2 && yaw<8 && Mathf.Abs(roll)<2;
            else if(edgeRun)ok&=Mathf.Abs(roll)>15;
            else if(steer!=0)
            {
                if(tuned)ok&=Mathf.Abs(roll-baseline.x)<.05f;
                if(mode==1)baseline.x=roll;
                ok&=-roll*steer>5 && -roll*steer<12;
                var letGo=Root.rotation;
                for(int i=0;i<60;i++)Dynamics(Vector2.zero,false,h);
                float continued=-steer*Mathf.DeltaAngle(0,(Quaternion.Inverse(letGo)*Root.rotation).eulerAngles.z);
                for(int i=0;i<6;i++)Dynamics(Vector2.left*steer,false,h);
                float early=-steer*Vector3.Dot(spin,Root.forward);
                for(int i=0;i<48;i++)Dynamics(Vector2.left*steer,false,h);
                float late=-steer*Vector3.Dot(spin,Root.forward);
                ok&=freeBody && continued>10 && continued<28 && early>0 && late<0;
                Debug.Log($"ABQ DRIVE COAST {DisplayName} mode={mode} extra0.5s={continued:F2}deg counter50ms={early:F2} counter450ms={late:F2}rad/s");
            }
            else if(pitch!=0)ok&=(nose-baseline.y)*pitch>3 && (nose-baseline.y)*pitch<9;
            else
            {
                baseline.y=nose;
                float travel=wheelTravel.x;
                for(int i=0;i<540 && Airborne;i++)Dynamics(Vector2.zero,false,h);
                ok&=!Airborne && !OnSide && Root.up.y>.97f && Speed>10 && travel>.04f;
                float compressed=bounce,rebound=0;
                for(int i=0;i<144;i++)
                {
                    Dynamics(Vector2.zero,false,h);
                    compressed=Mathf.Min(compressed,bounce);
                    rebound=Mathf.Max(rebound,bounce);
                }
                ok&=compressed<-.012f && compressed>=-.096f && Mathf.Abs(bounce)<.003f;
                float deviation=Mathf.Abs(Position.z-approach.z);
                ok&=deviation<.15f;
                Debug.Log($"ABQ DRIVE LAND {DisplayName} droop={travel:F3}m compression={-compressed:F3}m rebound={rebound:F4}m settled={bounce:F4}m lateral={deviation:F4}m");
            }
            Debug.Log($"ABQ DRIVE AIR {DisplayName} mode={mode} roll={roll:F2} pitch={nose:F2} yaw={yaw:F2} velocityError={drift:F5} maxStep={peak:F2} ok={ok}");
            return ok;
        }

        internal bool MeasureFullFlip()
        {
            if(!Probe.Active)return false;
            const float h=1f/120;
            var approach=new Vector3(Street.LaunchStart-5,0,Street.LaunchZ);
            ImpactFixture(approach,0);
            if(!Tune(ServicePart.Handling,0))return false;
            ImpactFixture(approach,20);
            state=State.Driving;Running=true;unattended=false;
            airYaw=airPitch=airRoll=lean=tilt=0;
            followYaw=Heading;reach=7;flightView=default;driveCamera=default;
            StartFlight(Position+Vector3.up*85,Root.rotation,Vector3.right*20,0,0);
            float total=0,maxCameraYaw=0,horizon=0;
            for(int i=0;i<432;i++)
            {
                Quaternion before=Root.rotation;
                Dynamics(Vector2.zero,false,h,1);
                total+=Mathf.DeltaAngle(0,(Quaternion.Inverse(before)*Root.rotation).eulerAngles.x);
                if(i%4!=3)continue;
                View(h*4);
                var cam=walk.view.transform;
                maxCameraYaw=Mathf.Max(maxCameraYaw,Mathf.Abs(Mathf.DeltaAngle(90,cam.eulerAngles.y)));
                horizon=Mathf.Max(horizon,Mathf.Abs(cam.right.y));
            }
            Debug.Log($"ABQ DRIVE FLIP {DisplayName} 3.6s={total:F1}deg maxCameraYaw={maxCameraYaw:F2} horizon={horizon:F4}");
            return freeBody && total>360 && total<550 && maxCameraYaw<1 && horizon<.01f && freeWheelSpeed>0;
        }
    }

    internal sealed partial class RvDrive
    {
        internal bool MeasureCoachFlight()
        {
            if(!Probe.Active)return false;
            const float h=1f/120;
            ImpactFixture(new Vector3(Street.LaunchStart-5,0,Street.LaunchZ),27);
            occupied=Running=true;
            gear=3;
            try
            {
                for(int i=0;i<300 && !Airborne;i++)Step(Vector2.zero,false,h);
                if(!Airborne)return false;
                for(int i=0;i<78;i++)Step(Vector2.right,false,h,1);
                float bank=Mathf.DeltaAngle(0,root.eulerAngles.z);
                Debug.Log($"ABQ DRIVE AIR RV roll={bank:F2} pitchInput={airTilt:F2}");
                if(!Airborne || bank>=-.8f || bank< -6 || airTilt<.7f || airTilt>5)return false;
                for(int i=0;i<600 && Airborne;i++)Step(Vector2.zero,false,h);
                return !Airborne && Speed>10 && root.up.y>.98f;
            }
            finally{occupied=Running=false;}
        }
    }

    public sealed partial class PauseMenu
    {
        internal bool ProbeHandlingRow(Car target)
        {
            if(!Probe.Active || !ProbeService(target,true))return false;
            workshopFocus=TuneRows.Length-1;
            var (part,label)=TuneRows[workshopFocus];
            if(part!=ServicePart.Handling || TuneLevel(target,part)!=3)return false;
            // Width and height checks use the same fonts and pixel conversion
            // as Label. This also runs without a readable window backbuffer.
            Measure();
            bool Fits(string text,Font font,int size,float width,float height)
            {
                if(!font)return false;
                var fontStyle=new GUIStyle { font=font,fontSize=Mathf.RoundToInt(size*scale) };
                var need=fontStyle.CalcSize(new GUIContent(text));
                var room=Pixels(new Rect(0,0,width,height));
                Debug.Log($"ABQ DRIVE F1 {text} size={need} room={room.size}");
                return need.x>0 && need.y>0 && need.x<=room.width && need.y<=room.height;
            }
            float w=span*.66f;
            return TuneRowTop(workshopFocus)+67<TuneSummaryTop && TuneSummaryTop+85+66<550 &&
                top+35+108+98+550<sh-105 &&
                Fits(label,display,21,w-420,35) && Fits($"+{Car.HandlingPercent(target.HandlingLevel)}%",display,21,210,35) &&
                Fits("3 / 3",display,22,135,35) && Fits(HandlingHint,sans,19,w-50,52);
        }
    }

    public sealed partial class Probe
    {
        IEnumerator DriveControlsOnly(string scope)
        {
            if(scope=="reference")
            {
                var cam=walker.view;
                CapturingHead=true;
                walker.Sky.Advance(850,new Vector3(80,0,-22.7f),1);
                foreach(var car in walker.Vehicles)
                {
                    Check(car.MeasurePedals(),car.DisplayName+" proportional braking, pitch and frame rate");
                    Check(car.MeasureNoseDrop(),car.DisplayName+" actual nose impact before tyre contact");
                    var target=car.Root.TransformPoint(new Vector3(0,.64f,1.35f));
                    var eye=target+new Vector3(4,1.75f,3.8f);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                    cam.fieldOfView=45;
                    UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                    car.World.UpdateDistricts(cam,eye,false,false);
                    yield return CaptureActualCamera(car.IsJesse?"CaminoNose":"MesaNose");
                    car.ImpactFixture(new Vector3(-3600,0,-4200),0);
                    Check(car.Repair(ServicePart.All) && car.DentedParts==0,car.DisplayName+" restores panels");
                }
                yield break;
            }
            bool steering=scope=="all" || scope=="steer";
            bool engine=scope=="all" || scope=="engine";
            bool handling=scope=="all" || scope=="flightHandling" || scope=="handling" || scope=="steer";
            bool air=scope=="all" || scope=="flightHandling" || scope=="air";
            bool panel=scope=="panel" || (handling && scope!="steer");
            Check(steering || engine || air || handling || panel,"known drive control scope");
            foreach(var car in walker.Vehicles)
            {
                if(steering)Check(car.MeasureSteering(),car.DisplayName+" responsive turn, release and reversal");
                if(scope=="steer")
                {
                    Check(car.MeasureKeyWheels(),car.DisplayName+" A/D tap, wheel mesh reversal and rear alignment");
                    CapturingHead=true;
                    walker.Sky.Advance(850,car.Root.position,1);
                    var target=car.Root.TransformPoint(new Vector3(.28f,.61f,1.30f));
                    var eye=target+car.Root.TransformDirection(new Vector3(3.35f,1.05f,3.8f));
                    var cam=walker.view;
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                    cam.fieldOfView=44;
                    UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(cam).Reset();
                    car.World.UpdateDistricts(cam,eye,false,false);
                    yield return CaptureActualCamera(car.IsJesse?"CaminoTurn":"MesaTurn");
                }
                if(engine)Check(car.MeasureEngine(),car.DisplayName+" engine upgrades and road limit");
                if(handling)
                    Check(car.MeasureHandling(car.IsJesse?walker.MesaCar:walker.JesseCar),car.DisplayName+" steering stages and save roundtrip");
                if(air)
                {
                    Vector2 baseline=default;
                    foreach(int mode in new[]{0,1,-1,2,-2,3,4,5})
                        Check(car.MeasureFlight(mode,ref baseline),car.DisplayName+" ramp and flight "+mode);
                    Check(car.MeasureFullFlip(),car.DisplayName+" sustained flip and horizon");
                }
                car.ImpactFixture(new Vector3(car.IsJesse?-3600:-3650,0,-4100),0);
                yield return null;
            }
            var coach=walker.Rv.Drive;
            if(steering)
            {
                var rv=coach.MassRoadTest();
                Debug.Log("ABQ DRIVE STEER RV "+rv.Summary);
                Check(rv.TurnIn(true),"coach turns sooner but remains heavier");
                for(int i=0;i<3;i++)Check(CombinedBraking(i),"braking and cornering share tyre capacity "+i);
            }
            if(air)Check(coach.MeasureCoachFlight(),"coach responds to roll and pitch and lands");
            if(panel)
            {
                var car=walker.Car;
                car.ImpactFixture(walker.transform.position+Vector3.right*3,0);
                CapturingHead=false;
                Check(car.Tune(ServicePart.Handling,3) && walker.menu.ProbeHandlingRow(car),"F1 installed handling level and text bounds");
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqAuditCapture")>=0)
                    yield return Snap("WorkshopHandling");
                walker.menu.SetPaused(false);
            }
        }
    }
}
