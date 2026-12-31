using UnityEngine;

namespace ABQ
{
    // One short-lived planar skid after a real accepted hull contact. Its motion
    // is swept by the same world/water/vehicle policy as ordinary driving.
    internal struct ChassisSlide
    {
        internal Vector3 V;
        float omega, age;
        internal float Yaw=>omega;
        Transform partner;
        internal bool Active=>V.sqrMagnitude>.0009f || Mathf.Abs(omega)>.003f;
        internal void Start(Vector3 velocity,float yawRate,Transform other)
        {
            V=Vector3.ProjectOnPlane(velocity,Vector3.up);
            omega=yawRate;partner=other;age=0;
        }
        internal static Vector3 AlongSurface(Vector3 velocity,Vector3 normal)
        {
            if(normal.sqrMagnitude<.25f)return Vector3.up*velocity.y;
            var n=normal.normalized;
            return velocity-n*Mathf.Min(0,Vector3.Dot(velocity,n));
        }
        // A tail can swing into a wall while the centre is moving away.
        // Keep the intended yaw and find the smallest outward motion that
        // covers the sweep of every box corner about the axle midpoint.
        internal static bool GuideAlongWall(Street street,BoxCollider[] hulls,float wheelbase,float track,
            float middle,Vector3 from,Quaternion rotation,ref Vector3 to,Quaternion next,Vector3 normal,
            float speed,float h,ref CarTraction tyres,out float result)
        {
            result=0;
            if(normal.sqrMagnitude<.25f || Mathf.Abs(normal.y)>.2f || Mathf.Abs(speed)<1)return false;
            var n=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
            var v=Vector3.ProjectOnPlane(next*tyres.Velocity,Vector3.up);
            float into=-Vector3.Dot(v,n);
            if(into>1.3f)return false; // Fresh impacts go through the impulse solver.
            var tangent=v+into*n;
            if(tangent.sqrMagnitude<.64f*v.sqrMagnitude)return false;
            var delta=Quaternion.Inverse(rotation)*n-Quaternion.Inverse(next)*n;
            var extent=new Vector3(Mathf.Abs(delta.x),Mathf.Abs(delta.y),Mathf.Abs(delta.z));
            float sweep=0;
            foreach(var box in hulls)
            {
                float corner=Vector3.Dot(delta,box.center-Vector3.forward*middle)+.5f*Vector3.Dot(extent,box.size);
                sweep=Mathf.Max(sweep,corner);
            }
            float outward=Mathf.Max(-into,sweep/h+.025f);
            float remaining=Mathf.Abs(speed)-.24f*Mathf.Max(0,into);
            if(outward>=remaining)return false;
            var velocity=tangent.normalized*Mathf.Sqrt(remaining*remaining-outward*outward)+n*outward;
            var candidate=from+velocity*h+(rotation*Vector3.forward-next*Vector3.forward)*middle;
            candidate.y=to.y;
            if(street.BlocksCar(hulls,wheelbase,track,from,rotation,candidate,next,out _,out _,out _,middle))return false;
            to=candidate;
            tyres.TouchDown(Quaternion.Inverse(next)*velocity);
            result=Mathf.Sign(speed)*remaining;
            return true;
        }

        internal void Scrape(Vector3 incoming,Vector3 normal,float yaw,Vector3 arm,VehicleMass mass)
        {
            // A glancing scrape carries its tangent rather than stopping the car
            // dead; true head-on strikes still stop, and have no artificial rebound.
            if(normal.sqrMagnitude<.25f || Mathf.Abs(normal.y)>.68f)return;
            var n=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
            var v=Vector3.ProjectOnPlane(incoming,Vector3.up);
            float into=-Vector3.Dot(v,n);
            if(into<=0)return;
            var tangent=Vector3.MoveTowards(v+n*into,Vector3.zero,.36f*into);
            if(tangent.sqrMagnitude<=1f)return;
            // Small separating velocity keeps tyre recovery from immediately
            // wedging the same corner back into the wall.
            float separation=Mathf.Min(.01f*into,.025f);
            float lever=Vector3.Cross(arm,n).y;
            float rotation=lever*mass.Kg*into/(mass.YawMoment+mass.Kg*lever*lever);
            Start(tangent+n*separation,yaw+Mathf.Clamp(rotation,-.85f,.85f),null);
        }
        // Return a rolling car to tyre control as soon as its wheels can follow
        // the skid. Transfer both components, including sideways velocity.
        internal bool Resume(Transform root,int direction,ref CarTraction tyres,out float speed)
        {
            speed=0;
            if(age<.045f || Mathf.Abs(omega)>1.5f)return false;
            var local=Quaternion.Inverse(Quaternion.Euler(0,root.eulerAngles.y,0))*V;
            if(local.z*direction<=0 || Mathf.Abs(local.x)>.58f*Mathf.Abs(local.z))return false;
            speed=direction*V.magnitude;
            tyres.TouchDown(local);
            tyres.Yaw=omega;
            this=default;
            return true;
        }

        internal void Advance(Transform root,Street street,BoxCollider[] hulls,float wheelbase,float track,
            float middle,VehicleMass mass,int driveDirection,float dt,Walk walk,ICrashBody owner)
        {
            if(!Active || dt<=0)return;
            int n=Mathf.Max(1,Mathf.CeilToInt(dt*Mathf.Max(120,V.magnitude/.20f)));float h=dt/n;
            for(int i=0;i<n && Active;i++)
            {
                root.GetPositionAndRotation(out var from,out var rotation);
                var next=Quaternion.AngleAxis(omega*h*Mathf.Rad2Deg,Vector3.up)*rotation;
                var to=from+V*h;
                // Rotate around the axle midpoint (not the coach bumper midpoint).
                to+=(rotation*Vector3.forward-next*Vector3.forward)*middle;
                to.y+=Street.Height(to)-Street.Height(from);
                bool hit=street.BlocksCar(hulls,wheelbase,track,from,rotation,to,next,out var point,out var normal,out var blocked,middle,owner);
                // The original partner is already separating. A different car
                // or a wall can still catch the moving body during its skid.
                if(hit && (!blocked || blocked!=partner))
                {
                    CrashContact.Sweep(owner,walk.CrashTarget(blocked,out _),from,rotation,to,next,point,normal,h);
                    // A second impact starts a new slide on both bodies. Do
                    // not clear the new post-impact velocity below.
                    if(blocked && walk.RoadImpact(root,blocked,point,normal,V))return;
                }
                if(!hit)root.SetPositionAndRotation(to,next);
                else if(!blocked && normal.sqrMagnitude>.25f && Mathf.Abs(normal.y)<.68f)
                {
                    var nWall=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
                    V-=nWall*Mathf.Min(0,Vector3.Dot(V,nWall));
                    omega=0;
                }
                else if(!blocked || blocked!=partner){this=default;return;}

                // Tyres across the slide scrub harder than wheels rolling in
                // gear. A parked vehicle resists the push on its parking brake.
                var f=Vector3.ProjectOnPlane(root.forward,Vector3.up).normalized;
                float longitudinal=Vector3.Dot(V,f);
                var sideways=V-longitudinal*f;
                float cross=Mathf.Min(sideways.magnitude/h,mass.Grip*.88f);
                float brake=driveDirection*longitudinal>0?.11f:.68f;
                float along=mass.Drag(V.magnitude)+mass.ServiceBrake*brake*
                    Mathf.Sqrt(Mathf.Max(0,1-cross*cross/(mass.Grip*mass.Grip)));
                V=f*Mathf.MoveTowards(longitudinal,0,along*h)+Vector3.MoveTowards(sideways,Vector3.zero,cross*h);
                omega=Mathf.MoveTowards(omega,0,mass.MaxYawAcceleration*.71f*h);
                age+=h;
            }
            if(!Active)this=default;
        }
    }

    internal sealed partial class Car
    {
        internal ChassisSlide Slide;
        internal Vector3 RoadVelocity=>Slide.Active?Slide.V:Root.rotation*tyres.Velocity;
        internal float RoadYaw=>Slide.Active?Slide.Yaw:tyres.Yaw;
        internal void AdvanceSlide(float dt)
        {
            if(!Slide.Active)return;
            int drive=Seated && Running?direction:0;
            if(drive!=0 && Slide.Resume(Root,drive,ref tyres,out float recovered))
            {
                speed=recovered;
                return;
            }
            Slide.Advance(Root,street,model.Hulls,model.Wheelbase,model.HalfTrack,0,RoadMass,drive,dt,walk,this);
            int steps=Mathf.CeilToInt(dt*120);
            for(int i=0;i<steps;i++)Suspend(Position,Root.rotation,0,0,dt/steps,i==steps-1);
            model.Axles(steer,wheelAngle,Speed,RoadYaw,Rpm,dt,Handbrake,0,Slide.V.magnitude);
        }
    }

    internal sealed partial class RvDrive
    {
        internal ChassisSlide Slide;
        internal Vector3 RoadVelocity=>Slide.Active?Slide.V:root.rotation*tyres.Velocity;
        internal float RoadYaw=>Slide.Active?Slide.Yaw:tyres.Yaw;
        internal Vector3 AxleCentre=>root.position+root.forward*Middle;
        internal void AdvanceSlide(float dt)
        {
            crashDebris?.Advance(dt);
            if(!Slide.Active)return;
            int drive=occupied && Running?(gear==0?-1:1):0;
            if(drive!=0 && Slide.Resume(root,drive,ref tyres,out float recovered))
            {
                Speed=recovered;
                return;
            }
            Slide.Advance(root,street,hulls,Base,Track,Middle,VehicleMass.Coach,drive,dt,walk,this);
            float rolling=Vector3.Dot(Slide.V,root.forward);
            spin=Mathf.Repeat(spin+rolling/Radius*Mathf.Rad2Deg*dt,360);
            art.Wheels(spin,tyres.WheelAngle*Mathf.Rad2Deg,travel,rearOffset);
        }
    }

    public sealed partial class Walk
    {
        internal bool RoadImpact(Transform mover,Transform target,Vector3 point,Vector3 normal,Vector3 incoming)
        {
            if(!target || !mover || normal.sqrMagnitude<.25f || Mathf.Abs(normal.y)>.68f)return false;
            Car ca=null,cb=null;
            foreach(var c in Vehicles){if(c.Root==mover)ca=c;else if(c.Root==target)cb=c;}
            bool ar=Rv!=null && Rv.Root==mover,br=Rv!=null && Rv.Root==target;
            if((ca!=null || ar) && target.TryGetComponent<TrafficContact>(out var streetCar))
            {
                var agent=streetCar.Car;
                Vector3 axis=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
                Vector3 travel=Vector3.ProjectOnPlane(incoming,Vector3.up);
                Vector3 centre=ar?Rv.Drive.AxleCentre:mover.position;
                var mass=ar?VehicleMass.Coach:ca.RoadMass;
                float yaw=ar?Rv.Drive.RoadYaw:ca.RoadYaw;
                float offset=Vector3.Cross(point-centre,axis).y;
                float lever=Vector3.Cross(point-target.position,axis).y;
                float closingSpeed=Vector3.Dot(agent.VelocityAt(point)-travel,axis)-yaw*offset;
                if(closingSpeed<=.38f)return false;
                bool loose=ca!=null && ca.FreeContact;
                float response=loose?ca.NormalResponse(point,axis):1/mass.Kg+offset*offset/mass.YawMoment;
                float impulse=closingSpeed/(response+(1+lever*lever*.49f)/agent.Mass);
                agent.ReleaseBody(agent.Motion,point,-axis*impulse);
                if(loose)ca.PushBody(point,axis*impulse);
                else if(ar)Rv.Drive.Slide.Start(travel+axis*(impulse/mass.Kg),yaw+impulse*offset/mass.YawMoment,target);
                else ca.Slide.Start(travel+axis*(impulse/mass.Kg),yaw+impulse*offset/mass.YawMoment,target);
                return true;
            }
            if((ca==null && !ar) || (cb==null && !br) ||
                (ar || br) && Rv.Drive.Airborne || ca!=null && ca.Airborne && !ca.FreeContact ||
                cb!=null && cb.Airborne && !cb.FreeContact)return false;
            var a=ar?VehicleMass.Coach:ca.RoadMass;
            var b=br?VehicleMass.Coach:cb.RoadMass;
            var existing=br?Rv.Drive.RoadVelocity:cb.RoadVelocity;
            Vector3 n=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
            var va=Vector3.ProjectOnPlane(incoming,Vector3.up);
            var vb=Vector3.ProjectOnPlane(existing,Vector3.up);
            // Impulse effective mass includes the lever arm: offset contacts
            // turn the body rather than giving two vehicles identical damage motion.
            var ac=ar?Rv.Drive.AxleCentre:mover.position;
            var bc=br?Rv.Drive.AxleCentre:target.position;
            float wa=ar?Rv.Drive.RoadYaw:ca.RoadYaw,wb=br?Rv.Drive.RoadYaw:cb.RoadYaw;
            float armA=Vector3.Cross(point-ac,n).y,armB=Vector3.Cross(point-bc,n).y;
            bool freeA=ca!=null && ca.FreeContact,freeB=cb!=null && cb.FreeContact;
            float contactA=freeA?Vector3.Dot(((ICrashBody)ca).VelocityAt(point),n):Vector3.Dot(va,n)+wa*armA;
            float contactB=freeB?Vector3.Dot(((ICrashBody)cb).VelocityAt(point),n):Vector3.Dot(vb,n)+wb*armB;
            float closing=contactB-contactA;
            if(closing<=.8f)return false;
            float j;
            if(freeA || freeB)
            {
                float invA=freeA?ca.NormalResponse(point,n):1/a.Kg+armA*armA/a.YawMoment;
                float invB=freeB?cb.NormalResponse(point,n):1/b.Kg+armB*armB/b.YawMoment;
                j=closing/(invA+invB);
            }
            else j=VehicleMass.ContactImpulse(a,b,armA,armB,closing);
            var afterA=va+n*(j/a.Kg);var afterB=vb-n*(j/b.Kg);
            if(freeA)ca.PushBody(point,n*j);
            else if(ar)Rv.Drive.Slide.Start(afterA,wa+j*armA/a.YawMoment,target);
            else ca.Slide.Start(afterA,wa+j*armA/a.YawMoment,target);
            if(freeB)cb.PushBody(point,-n*j);
            else if(br)Rv.Drive.Slide.Start(afterB,wb-j*armB/b.YawMoment,mover);
            else {cb.StopAfterVehicleContact();cb.Slide.Start(afterB,wb-j*armB/b.YawMoment,mover);}
            return true;
        }
    }
}

