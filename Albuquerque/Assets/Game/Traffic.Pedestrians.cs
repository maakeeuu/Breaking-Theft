using UnityEngine;

namespace ABQ
{
    internal sealed partial class Traffic
    {
        // Test the footprint at curb height. The body overhang matters when
        // a stopped pick-up projects over the pavement behind a driveway.
        static bool Within(Vector3 p,Vector3 centre,Vector3 forward,float half,float width,float margin)
        {
            var d=p-centre;
            if(Mathf.Abs(d.y)>2.35f || d.sqrMagnitude>64)return false;
            return Mathf.Abs(Vector3.Dot(d,forward))<half+margin &&
                Mathf.Abs(Vector3.Dot(d,Vector3.Cross(Vector3.up,forward)))<width+margin;
        }
        internal bool HasVehicle(Vector3 p,float margin)
        {
            foreach(var o in obstacles)
                if(o.valid && o.length>.5f && Within(p,o.at,o.dir,o.length,o.width,margin))return true;
            foreach(var a in actors)
                if(a.Live && Within(p,a.Position,a.Root.forward,a.Half,a.Width,margin))return true;
            return false;
        }

        // Closest approach in the frame of the person walking to the far curb.
        // Do not wait for an entire street to be empty.
        internal bool CanEnter(Vector3 from,Vector3 to,float speed)
        {
            Vector3 delta=to-from;delta.y=0;
            float seconds=Mathf.Min(7,delta.magnitude/speed+.35f);
            Vector3 pace=delta.normalized*speed;
            bool Meets(Vector3 at,Vector3 velocity,float radius)
            {
                var rel=at-from;rel.y=0;
                if(rel.sqrMagnitude>14400)return false;
                var closing=velocity-pace;closing.y=0;
                float t=Mathf.Clamp(-Vector3.Dot(rel,closing)/Mathf.Max(.001f,closing.sqrMagnitude),0,seconds);
                return (rel+closing*t).sqrMagnitude<radius*radius;
            }
            foreach(var a in actors)
                if(a.Live && Meets(a.Position,a.Motion,a.Half+1.23f))return false;
            foreach(var o in obstacles)
                if(o.valid && o.length>.5f && Meets(o.at,o.speed,o.length+1.38f))return false;
            return true;
        }

        internal bool Incoming(Vector3 p,out Vector3 from,out Vector3 side)
        {
            float best=1.28f;
            Vector3 source=Vector3.zero,away=Vector3.zero;
            void Check(Vector3 centre,Vector3 speed,Vector3 forward,float half,float width)
            {
                float v2=speed.sqrMagnitude;
                if(v2<4.8f)return;
                var d=p-centre;
                if(Mathf.Abs(d.y)>2.5f)return;
                float t=Vector3.Dot(d,speed)/v2;
                if(t<0 || t-half/Mathf.Sqrt(v2)>best)return;
                var diff=d-speed*t;
                if(diff.sqrMagnitude>(width+.84f)*(width+.84f))return;
                var right=Vector3.Cross(Vector3.up,forward);
                best=Mathf.Max(0,t-half/Mathf.Sqrt(v2));
                source=centre;away=right*Mathf.Sign(Vector3.Dot(right,d));
            }
            foreach(var o in obstacles)
                if(o.valid && o.length>.5f)Check(o.at,o.speed,o.dir,o.length,o.width);
            foreach(var a in actors)
                if(a.Live)Check(a.Position,a.Motion,a.Root.forward,a.Half,a.Width);
            from=source;side=away;
            return best<1.28f;
        }
    }
}
