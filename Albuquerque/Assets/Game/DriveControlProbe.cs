using System.Collections;
using UnityEngine;

namespace ABQ
{
    internal sealed partial class Car
    {
        internal bool MeasureEngine()
        {
            if(!Probe.Active)return false;
            ImpactFixture(new Vector3(-7500,0,-5800),0);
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
            return run.yawEarly>4 && run.yawEarly<9 && run.turn>74 && run.turn<104 &&
                Mathf.Abs(turnRate)<.01f && Mathf.Abs(left+right)<.8f && peak>.40f && peak<.56f && !OnSide;
        }

        internal bool MeasureFlight(int mode)
        {
            if(!Probe.Active)return false;
            const float h=1f/120;
            var approach=new Vector3(160,0,Street.LaunchZ);
            ImpactFixture(approach,27);
            state=State.Driving;Running=true;unattended=rocking=false;direction=1;gear=2;
            tilt=lean=bounce=tiltRate=leanRate=bounceRate=airPitch=airRoll=0;
            brake=gas=shiftWait=directionWait=0;
            for(int i=0;i<300 && !freeBody;i++)Dynamics(Vector2.zero,false,h);
            if(!freeBody)return false;
            Vector3 initial=FlightVelocity;
            Quaternion attitude=Root.rotation;
            float steer=mode==1 || mode==3?1:mode==-1?-1:0;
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
            bool ok=freeBody && drift<.002f && peak<2.25f;
            if(mode==3)ok&=yaw>18 && Mathf.Abs(roll)<6;
            else if(steer!=0)ok&=roll*steer<-28;
            else if(pitch!=0)ok&=nose*pitch>16;
            else
            {
                for(int i=0;i<540 && Airborne;i++)Dynamics(Vector2.zero,false,h);
                ok&=!Airborne && !OnSide && Root.up.y>.97f && Speed>10;
            }
            Debug.Log($"ABQ DRIVE AIR {DisplayName} mode={mode} roll={roll:F2} pitch={nose:F2} yaw={yaw:F2} velocityError={drift:F5} maxStep={peak:F2} ok={ok}");
            return ok;
        }
    }

    internal sealed partial class RvDrive
    {
        internal bool MeasureCoachFlight()
        {
            if(!Probe.Active)return false;
            const float h=1f/120;
            ImpactFixture(new Vector3(160,0,Street.LaunchZ),27);
            occupied=Running=true;
            gear=3;
            try
            {
                for(int i=0;i<300 && !Airborne;i++)Step(Vector2.zero,false,h);
                if(!Airborne)return false;
                for(int i=0;i<78;i++)Step(Vector2.right,false,h,1);
                float bank=Mathf.DeltaAngle(0,root.eulerAngles.z);
                Debug.Log($"ABQ DRIVE AIR RV roll={bank:F2} pitchInput={airTilt:F2}");
                if(!Airborne || bank>=-5 || airTilt<5)return false;
                for(int i=0;i<600 && Airborne;i++)Step(Vector2.zero,false,h);
                return !Airborne && Speed>10 && root.up.y>.98f;
            }
            finally{occupied=Running=false;}
        }
    }

    public sealed partial class Probe
    {
        IEnumerator DriveControlsOnly(string scope)
        {
            bool steering=scope=="all" || scope=="steer";
            bool engine=scope=="all" || scope=="engine";
            bool air=scope=="all" || scope=="air";
            Check(steering || engine || air,"known drive control scope");
            foreach(var car in walker.Vehicles)
            {
                if(steering)Check(car.MeasureSteering(),car.DisplayName+" responsive turn, release and reversal");
                if(engine)Check(car.MeasureEngine(),car.DisplayName+" engine upgrades and road limit");
                if(air)foreach(int mode in new[]{0,1,-1,2,-2,3})
                    Check(car.MeasureFlight(mode),car.DisplayName+" ramp and flight "+mode);
                car.ImpactFixture(new Vector3(car.IsJesse?-3600:-3650,0,-4100),0);
                yield return null;
            }
            var coach=walker.Rv.Drive;
            if(steering)
            {
                var rv=coach.MassRoadTest();
                Debug.Log("ABQ DRIVE STEER RV "+rv.Summary);
                Check(rv.turn>40 && rv.turn<62 && rv.yawEarly>1.3f && rv.yawEarly<5,"coach turns sooner but remains heavier");
            }
            if(air)Check(coach.MeasureCoachFlight(),"coach responds to roll and pitch and lands");
        }
    }
}
