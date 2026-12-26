using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // Same push-to-pass and automatic damped return as the residence doors,
    // called by Passage before the live walking capsule moves. Tailored to
    // authored, inward-opening doors; never affects house or vehicle doors.
    public sealed class SaulOfficeDoor : MonoBehaviour
    {
        static readonly List<SaulOfficeDoor> active = new();
        [SerializeField] string doorId;
        [SerializeField] Vector3 alongClosed;
        [SerializeField] float width, thickness, openAngle;
        Quaternion closed;
        float rate, hold, idleRadiusSquared;
        public string DoorId => doorId;
        public float Angle { get; private set; }
        public float OpenAngle => openAngle;
        public float Width => width;
        public Vector3 ClosedCenter => transform.parent.TransformPoint(transform.localPosition + closed * alongClosed * (width*.5f));

        // Called only during prefab bake; all dimensions are real metres.
        public void Configure(string id, Vector3 along, float leafWidth, float leafThickness, float swing)
        {
            doorId=id; alongClosed=along.normalized; width=leafWidth; thickness=leafThickness; openAngle=swing;
        }
        void Awake()
        {
            closed=transform.localRotation;
            // All authored hinge parents are fixed. Bound the existing local
            // four-metre test in world space even for a scaled parent.
            var scale=transform.parent.lossyScale;
            idleRadiusSquared=16.01f*Mathf.Max(scale.x*scale.x,Mathf.Max(scale.y*scale.y,scale.z*scale.z));
        }
        void OnEnable(){if(!active.Contains(this))active.Add(this);}
        void OnDisable(){active.Remove(this);}

        internal static bool TickAll(Vector3 p,Vector3 velocity,float radius,float dt)
        {
            bool moved=false;
            foreach(var door in active)if(door)moved|=door.Tick(p,velocity,radius,dt);
            return moved;
        }
        internal static bool Owns(Collider c)
        {
            if(!c) return false;
            foreach(var door in active)if(door && c.transform.IsChildOf(door.transform))return true;
            return false;
        }
        // A moving leaf's contact point, not the closed doorway in world space.
        // Model origins for landmarks are at hinge-foot height on every floor.
        internal static void FindLatch(Passage.PalmIntent intent)
        {
            foreach(var leaf in active)
            {
                if(!leaf || Mathf.Abs(leaf.Angle)>74 || (leaf.transform.position-intent.Feet).sqrMagnitude>5.3f)continue;
                var along=leaf.alongClosed;
                bool gate=leaf.doorId!=null && leaf.doorId.Contains("GATE");
                float inset=gate?.060f:.155f; // latch keeper or centre of 10cm lever
                intent.Offer(leaf.transform,along,leaf.width-inset,1.02f,
                    leaf.thickness*.5f+.026f,Mathf.Abs(leaf.Angle));
            }
        }

        float DistanceToPanel(Vector3 p,float angle)
        {
            Vector3 axis=Quaternion.AngleAxis(angle,Vector3.up)*alongClosed;
            float t=Mathf.Clamp(Vector3.Dot(p,axis),0,width);
            return (p-axis*t).magnitude;
        }
        // Open when a walking capsule will enter the closed panel's plane.
        // On the pull side the lead is longer so panel reaches the stop before
        // the avatar reaches its inward sweep. Walking parallel never triggers.
        bool Tick(Vector3 world,Vector3 travel,float radius,float dt)
        {
            Vector3 delta=world-transform.position;
            if(Angle==0 && hold==0 && delta.sqrMagnitude>idleRadiusSquared)return false;
            Vector3 p=Quaternion.Inverse(closed)*transform.parent.InverseTransformVector(delta);
            Vector3 v=Quaternion.Inverse(closed)*transform.parent.InverseTransformVector(travel);
            if(Mathf.Abs(p.y)>1.3f || p.sqrMagnitude>16f)
            {
                if(Angle==0 && hold==0)return false;
                hold=0;
            }
            else
            {
                p.y=v.y=0;
                var normal=Vector3.Cross(Vector3.up,alongClosed);
                float lane=Vector3.Dot(p,alongClosed), distance=Vector3.Dot(p,normal);
                float toward=-Mathf.Sign(distance)*Vector3.Dot(v,normal);
                bool inLane=lane>radius*.38f && lane<width+radius*.42f;
                bool pullSide=Mathf.Sign(distance)==Mathf.Sign(Vector3.Dot(Quaternion.AngleAxis(openAngle,Vector3.up)*alongClosed,normal));
                float lead=radius+thickness+(pullSide?Mathf.Max(width+.14f,toward*.42f):Mathf.Clamp(toward*.23f,.08f,.50f));
                bool approach=inLane && toward>.035f && Mathf.Abs(distance)<=lead;
                bool nearSweep=p.magnitude<width+radius+.23f;
                bool occupyingDoor=lane>-.15f && lane<width+.36f && Mathf.Abs(distance)<.62f;
                // Keep open while the capsule occupies the swing area, or
                // crosses the doorway; closing cannot trap a stationary player.
                if(approach || Mathf.Abs(Angle)>4 && (nearSweep || occupyingDoor))hold=.40f;
                else hold=Mathf.Max(0,hold-dt);
            }
            float target=hold>0?openAngle:0;
            float next=Mathf.SmoothDamp(Angle,target,ref rate,target==0?.28f:.19f,Mathf.Infinity,dt);
            if(Mathf.Abs(target-next)<.10f){next=target;rate=0;}
            // Protect a player standing near a moving leaf. Do not reverse
            // abruptly; the capsule still collides with real frame/glass.
            if(target==0 && Mathf.Abs(p.y)<1.3f)
            {
                p.y=0;
                float guard=radius+thickness;
                if(DistanceToPanel(p,next)<guard && DistanceToPanel(p,next)<DistanceToPanel(p,Angle))
                { hold=.40f; rate=0; return false; }
            }
            if(next==Angle)return false;
            Angle=next;
            transform.localRotation=closed*Quaternion.AngleAxis(next,Vector3.up);
            return true;
        }
    }
}
