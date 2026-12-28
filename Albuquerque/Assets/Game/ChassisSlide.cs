using UnityEngine;

namespace ABQ
{
    // One short-lived planar skid after a real accepted hull contact. Its motion
    // is swept by the same world/water/vehicle policy as ordinary driving.
    internal struct ChassisSlide
    {
        internal Vector3 V;
        float omega;
        Transform partner;
        internal bool Active=>V.sqrMagnitude>.0009f || Mathf.Abs(omega)>.003f;
        internal void Start(Vector3 velocity,float yawRate,Transform other)
        {
            V=Vector3.ProjectOnPlane(velocity,Vector3.up);
            omega=yawRate;partner=other;
        }
        internal void Scrape(Vector3 incoming,Vector3 normal)
        {
            // A glancing scrape carries its tangent rather than stopping the car
            // dead; true head-on strikes still stop, and have no artificial rebound.
            if(normal.sqrMagnitude<.25f || Mathf.Abs(normal.y)>.68f)return;
            var n=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
            var v=Vector3.ProjectOnPlane(incoming,Vector3.up);
            float into=-Vector3.Dot(v,n);
            if(into<=0)return;
            var tangent=Vector3.MoveTowards(v+n*into,Vector3.zero,.36f*into);
            if(tangent.sqrMagnitude>4f)Start(tangent,0,null);
        }
        internal void Advance(Transform root,Street street,BoxCollider[] hulls,float wheelbase,float track,float middle,float dt)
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
                bool hit=street.BlocksCar(hulls,wheelbase,track,from,rotation,to,next,out _,out _,out var blocked,middle);
                if(!hit)root.SetPositionAndRotation(to,next);
                else if(!blocked || blocked!=partner){this=default;return;}
                // Locked/braked tyres shed the impact momentum. The partner may
                // advance later in this game tick; never pass through its hull.
                V=Vector3.MoveTowards(V,Vector3.zero,6.1f*h);
                omega=Mathf.MoveTowards(omega,0,2.4f*h);
            }
            if(!Active)this=default;
        }
    }

    internal sealed partial class Car
    {
        internal ChassisSlide Slide;
        internal Vector3 RoadVelocity=>Slide.Active?Slide.V:Root.rotation*tyres.Velocity;
        internal void AdvanceSlide(float dt)
        {
            if(!Slide.Active)return;
            Slide.Advance(Root,street,model.Hulls,model.Wheelbase,model.HalfTrack,0,dt);
            if(!Occupied && !Airborne)Suspend(Position,Root.rotation,0,0,Mathf.Min(.0167f,dt),true);
        }
    }

    internal sealed partial class RvDrive
    {
        internal ChassisSlide Slide;
        internal Vector3 RoadVelocity=>Slide.Active?Slide.V:root.rotation*tyres.Velocity;
        internal void AdvanceSlide(float dt)=>Slide.Advance(root,street,hulls,Base,Track,Middle,dt);
    }

    public sealed partial class Walk
    {
        internal bool RoadImpact(Transform mover,Transform target,Vector3 point,Vector3 normal,Vector3 incoming)
        {
            if(!target || !mover || normal.sqrMagnitude<.25f || Mathf.Abs(normal.y)>.68f)return false;
            Car ca=null,cb=null;
            foreach(var c in Vehicles){if(c.Root==mover)ca=c;else if(c.Root==target)cb=c;}
            bool ar=Rv!=null && Rv.Root==mover,br=Rv!=null && Rv.Root==target;
            if((ca==null && !ar) || (cb==null && !br) ||
                (ar || br) && Rv.Drive.Airborne || ca!=null && (ca.Airborne || ca.OnSide) ||
                cb!=null && (cb.Airborne || cb.OnSide))return false;
            var a=ar?VehicleMass.Coach:ca.RoadMass;
            var b=br?VehicleMass.Coach:cb.RoadMass;
            var existing=br?Rv.Drive.RoadVelocity:cb.RoadVelocity;
            Vector3 n=Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
            var va=Vector3.ProjectOnPlane(incoming,Vector3.up);
            var vb=Vector3.ProjectOnPlane(existing,Vector3.up);
            float closing=-Vector3.Dot(va-vb,n);
            if(closing<=.8f)return false;
            // Impulse effective mass includes the lever arm: offset contacts
            // turn the body rather than giving two vehicles identical damage motion.
            var ac=mover.position+(ar?mover.forward*1.1295f:Vector3.zero);
            var bc=target.position+(br?target.forward*1.1295f:Vector3.zero);
            float armA=Vector3.Cross(point-ac,n).y,armB=Vector3.Cross(point-bc,n).y;
            float j=VehicleMass.ContactImpulse(a,b,armA,armB,closing);
            var afterA=va+n*(j/a.Kg);var afterB=vb-n*(j/b.Kg);
            if(ar && cb!=null && closing>2.4f)
                cb.ReceiveVehicleContact(point,-n,vb-va,closing);
            if(ar)Rv.Drive.Slide.Start(afterA,j*armA/a.YawMoment,target);
            else ca.Slide.Start(afterA,j*armA/a.YawMoment,target);
            if(br)Rv.Drive.Slide.Start(afterB,-j*armB/b.YawMoment,mover);
            else {cb.StopAfterVehicleContact();cb.Slide.Start(afterB,-j*armB/b.YawMoment,mover);}
            return true;
        }
    }
}
