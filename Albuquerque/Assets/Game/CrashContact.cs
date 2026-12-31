using UnityEngine;

namespace ABQ
{
    // One sweep produces one shared relative speed. Each vehicle receives it
    // in its own frame, but only the mover emits sound and loose paint.
    internal interface ICrashBody
    {
        float Mass {get;}
        Vector3 VelocityAt(Vector3 point);
        ref ContactHistory Contacts {get;}
        void Strike(in CrashContact hit);
    }

    // Each car can be touching both other chassis and a wall at once. A
    // continuing contact must not silence an impact on another panel or car.
    internal struct ContactHistory
    {
        struct Touch
        {
            internal ICrashBody other;
            internal Vector3 point,normal;
            internal double until;
            internal bool Continues(ICrashBody body,Vector3 p,Vector3 n,double now) =>
                until>now && ReferenceEquals(body,other) && Vector3.Dot(normal,n)>.78f &&
                (point-p).sqrMagnitude<1.44f;
        }

        Touch first,second,wall;
        internal bool Repeats(ICrashBody body,Vector3 point,Vector3 normal,double now) =>
            body==null ? wall.Continues(null,point,normal,now) :
            first.Continues(body,point,normal,now) || second.Continues(body,point,normal,now);

        internal void Remember(ICrashBody body,Vector3 point,Vector3 normal,double now)
        {
            var touch=new Touch{other=body,point=point,normal=normal,until=now+.42};
            if(body==null){wall=touch;return;}
            if(!ReferenceEquals(body,first.other))second=first;
            first=touch;
        }
    }

    internal readonly struct CrashContact
    {
        internal readonly Vector3 Point,Inward,Relative;
        internal readonly float Closing,Scrape,Dose;
        internal readonly bool Primary,Pair;
        internal bool Rub=>Closing<2.1f && Dose<2.1f;
        internal bool Visible=>Closing>=-.05f && (!Rub || Scrape>1.5f);
        internal float Strength=>Rub?Mathf.Lerp(.14f,.8f,Mathf.InverseLerp(4,24,Scrape)):
            Mathf.InverseLerp(1.8f,14,Dose);

        internal CrashContact(Vector3 point,Vector3 inward,Vector3 relative,float kg,float otherKg=0,bool primary=true)
        {
            Point=point;Inward=inward;Relative=relative;
            Primary=primary;Pair=otherKg>0;
            Closing=-Vector3.Dot(relative,inward);
            Scrape=Vector3.ProjectOnPlane(relative,inward).magnitude;
            Dose=CrashProfile.Dose(Closing,kg,otherKg);
        }

        internal static Vector3 Sweep(ICrashBody mover,ICrashBody target,Vector3 from,Quaternion rotation,
            Vector3 to,Quaternion next,Vector3 point,Vector3 normal,float h,double now=-1)
        {
            // A world boundary has no normal. A climbed kerb and a normal tyre
            // landing must never generate body damage.
            if(normal.sqrMagnitude<.25f || Mathf.Abs(normal.y)>.68f || h<=0)return Vector3.zero;
            normal.Normalize();
            // The blocked trial pose was never shown. Map the contact back to
            // the paint at the accepted pose, including the rotation of a corner.
            var back=rotation*Quaternion.Inverse(next);
            var prior=from+back*(point-to);
            var relative=(point-prior)/h;
            if(target!=null)relative-=target.VelocityAt(point);
            var hit=new CrashContact(prior,back*normal,back*relative,mover.Mass,target?.Mass??0);
            if(hit.Visible && !hit.Rub)
            {
                if(now<0)now=Time.timeAsDouble;
                if(mover.Contacts.Repeats(target,point,normal,now) ||
                    target!=null && target.Contacts.Repeats(mover,point,-normal,now))return Vector3.zero;
                mover.Contacts.Remember(target,point,normal,now);
                if(target!=null)target.Contacts.Remember(mover,point,-normal,now);
            }
            if(hit.Visible)mover.Strike(hit);
            if(target!=null)
            {
                var opposite=new CrashContact(point,-normal,-relative,target.Mass,mover.Mass,false);
                if(opposite.Visible)target.Strike(opposite);
            }
            return hit.Closing>2.4f?relative:Vector3.zero;
        }
    }

    internal struct ScrapeTrail
    {
        float nextFx,nextStamp;
        Vector3 last;
        internal bool Accept(Vector3 local,float now,out bool stamp)
        {
            stamp=false;
            if(now<nextFx)return false;
            nextFx=now+.10f;
            // Keep the spark stream alive without cutting a fresh set of
            // scratches on every substep at the exact same spot.
            if(now>=nextStamp && (nextStamp==0 || (last-local).sqrMagnitude>.034f || now>nextStamp+1))
            {
                last=local;nextStamp=now+.18f;stamp=true;
            }
            return true;
        }
    }

    public sealed partial class Walk
    {
        internal ICrashBody CrashTarget(Transform target,out Car other)
        {
            other=null;
            if(!target)return null;
            if(Rv!=null && Rv.Root==target)return Rv.Drive;
            if(Vehicles!=null)foreach(var car in Vehicles)if(car.Root==target)return other=car;
            if(target.TryGetComponent<TrafficContact>(out var road))return road.Car;
            return null;
        }
    }
}

