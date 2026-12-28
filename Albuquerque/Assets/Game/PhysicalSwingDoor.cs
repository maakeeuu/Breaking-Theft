using UnityEngine;

namespace ABQ
{
    // CharacterController is kinematic: its actual swept approach supplies the
    // input to a one-axis inertial hinge, while every existing leaf collider
    // remains solid and follows the exact same transform as the visible leaf.
    internal sealed class PhysicalSwingDoor
    {
        readonly Transform leaf;
        readonly BoxCollider preciseSlab;
        readonly Quaternion closed;
        readonly Vector3 along;
        readonly float width,halfThickness,negativeLimit,positiveLimit;
        readonly Vector3 up=Vector3.up;
        readonly Collider[] obstacles=new Collider[32];
        readonly DoorSwingMath motion=new();
        readonly float height,midY;
        internal float Angle=>motion.Angle;
        internal float Speed=>motion.Speed;
        internal Transform Leaf=>leaf;

        internal PhysicalSwingDoor(Transform leaf,Vector3 along,float width,float halfThickness,
            float negativeLimit,float positiveLimit,BoxCollider preciseSlab=null)
        {
            this.preciseSlab=preciseSlab;
            this.leaf=leaf;closed=leaf.localRotation;this.along=along.normalized;
            this.width=width;this.halfThickness=Mathf.Clamp(halfThickness,.012f,.16f);
            this.negativeLimit=negativeLimit;this.positiveLimit=positiveLimit;
            // Keep the obstacle sweep off the floor/lintel but span the main leaf.
            float lo=float.PositiveInfinity,hi=float.NegativeInfinity;
            foreach(var c in leaf.GetComponentsInChildren<Collider>(true))
            {
                if(c.gameObject.layer!=0 || c.isTrigger || !c.enabled)continue;
                lo=Mathf.Min(lo,c.bounds.min.y-leaf.position.y);
                hi=Mathf.Max(hi,c.bounds.max.y-leaf.position.y);
            }
            if(float.IsInfinity(lo) || hi-lo<.25f){lo=.05f;hi=2.0f;}
            midY=(lo+hi)*.5f;height=Mathf.Max(.08f,(hi-lo)*.5f-.16f);
        }

        Quaternion ClosedWorld=>leaf.parent?leaf.parent.rotation*closed:closed;
        Vector3 Axis(float angle)=>Quaternion.AngleAxis(angle,up)*along;
        float Distance(Vector3 p,float angle)
        {
            Vector3 axis=Axis(angle);
            if(preciseSlab)p-=Quaternion.AngleAxis(angle,up)*Vector3.right*preciseSlab.center.x;
            return (p-axis*Mathf.Clamp(Vector3.Dot(p,axis),preciseSlab?preciseSlab.center.z-preciseSlab.size.z*.5f:0,width)).magnitude;
        }
        // Opening is a continuous impulse along the actual moving surface.
        // Neither the closed-plane nor a proximity trigger can prescribe an open pose.
        bool Contact(Vector3 p,Vector3 v,float radius,float dt,out float rate,out float strength)
        {
            rate=strength=0;
            Vector3 axis=Axis(Angle),normal=Vector3.Cross(up,axis);
            if(preciseSlab)p-=Quaternion.AngleAxis(Angle,up)*Vector3.right*preciseSlab.center.x;
            float lane=Vector3.Dot(p,axis),futureLane=Vector3.Dot(p+v*dt,axis);
            if(Mathf.Max(lane,futureLane)<radius*.18f || Mathf.Min(lane,futureLane)>width+radius*.42f)return false;
            float distance=Vector3.Dot(p,normal),normalSpeed=Vector3.Dot(v,normal);
            float side=Mathf.Abs(distance)>.0001f?Mathf.Sign(distance):-Mathf.Sign(normalSpeed);
            float toward=-side*normalSpeed;
            if(toward<.035f)return false;
            float reach=radius+halfThickness+.035f+Mathf.Min(.075f,toward*.035f);
            if(Mathf.Abs(distance)-toward*dt>reach)return false;
            float lever=Mathf.Clamp(lane,.22f,width);
            float weight=Mathf.Lerp(.54f,1f,Mathf.Clamp01(lever/width));
            // A small compression term represents the capsule pressing on the panel,
            // not a teleport or a fixed target angle. Torque depends on contact arm.
            float compression=Mathf.Max(0,radius+halfThickness-Mathf.Abs(distance));
            rate=-side*Mathf.Min(275,(toward+compression*7f)*Mathf.Rad2Deg/lever*weight*1.12f);
            strength=Mathf.Clamp01(toward/3f)*weight;
            return true;
        }

        bool Obstacle(float angle,Transform player,Quaternion rotation)
        {
            Vector3 axis=rotation*Axis(angle);
            var orientation=Quaternion.LookRotation(axis,Vector3.up);
            // Trim only the hinge and end jamb tolerances; the actual solid leaf
            // and its query colliders have not been disabled or changed.
            float inset=Mathf.Min(.15f,width*.20f),tip=.065f;
            float half=(width-inset-tip)*.5f;
            if(half<.04f)return false;
            Vector3 center=leaf.position+axis*(inset+half)+Vector3.up*midY;
            Vector3 extents=new(halfThickness*.83f,height,half);
            if(preciseSlab){
                // School art has its physical panel offset from the authored hinge pin.
                // Sweep the actual slab, including its offset, clear only the edge seals.
                orientation=rotation*Quaternion.AngleAxis(angle,up);
                center=leaf.position+orientation*preciseSlab.center;
                extents=preciseSlab.size*.5f-new Vector3(.003f,.035f,.022f);
            }
            int n=Physics.OverlapBoxNonAlloc(center,extents,
                obstacles,orientation,1,QueryTriggerInteraction.Ignore);
            if(n>=obstacles.Length)return true;
            for(int i=0;i<n;i++)
            {
                Collider c=obstacles[i];
                if(!c || c.transform.IsChildOf(leaf) || player && c.transform.IsChildOf(player))continue;
                return true;
            }
            return false;
        }
        bool PlayerBlocked(Vector3 p,Vector3 next,float from,float to,float radius)
        {
            float guard=radius+halfThickness+.023f;
            float a=Distance(p,from),b=Distance(p,to);
            float c=Distance(next,from),d=Distance(next,to);
            return b<guard && b<a-.0015f || d<guard && d<c-.0015f;
        }
        internal bool Tick(Transform player,Vector3 travel,float radius,float dt)
        {
            if(!leaf || dt<=0)return false;
            // Settled distant leaves need no quaternion transforms or sweep work.
            Vector3 delta=player.position-leaf.position;
            float reach=width+radius+2f;
            if(motion.Settled && delta.sqrMagnitude>reach*reach+.001f)return false;
            Quaternion world=ClosedWorld;
            Vector3 p=Quaternion.Inverse(world)*delta;
            Vector3 v=Quaternion.Inverse(world)*travel;
            bool nearby=Mathf.Abs(p.y)<1.35f && p.sqrMagnitude<(width+radius+2f)*(width+radius+2f);
            if(!nearby && motion.Settled)return false;
            p.y=v.y=0;
            float drive=0,effort=0;
            if(nearby)Contact(p,v,radius,dt,out drive,out effort);
            float before=Angle;
            motion.Step(drive,effort,dt,negativeLimit,positiveLimit);
            float candidate=Angle;
            if(candidate==before)return false;
            Vector3 next=p+v*dt;
            // Sweep the angular interval in small increments; never move through
            // an occupied capsule or stationary furniture just because dt was large.
            int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(candidate-before)/3.5f));
            float safe=before;
            for(int i=1;i<=steps;i++)
            {
                float at=Mathf.Lerp(before,candidate,(float)i/steps);
                bool pinching=nearby && PlayerBlocked(p,next,safe,at,radius);
                // Allow the authored closed seat to finish the last few degrees;
                // trim the jamb instead of disabling collision to pass.
                bool staticBlocked=Mathf.Abs(at)>3.5f && Obstacle(at,player,world);
                if(pinching || staticBlocked){motion.BlockAt(safe);break;}
                safe=at;
            }
            if(safe==before)return false;
            leaf.localRotation=closed*Quaternion.AngleAxis(safe,up);
            return true;
        }
    }
}


