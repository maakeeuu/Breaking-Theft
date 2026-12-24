using UnityEngine;

namespace ABQ
{
    // Local up-and-over garage leaf. The two independent bays keep their real
    // authored panels/colliders; the rest of the city and vehicle code is not
    // involved. Open before Walk or Car.Advance attempts a crossing.
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    public sealed class JesseGarageDoor : MonoBehaviour
    {
        [SerializeField] string doorId;
        [SerializeField] float width,height,openAngle;
        Quaternion closed;
        float hold;
        Walk actor;
        public string DoorId => doorId;
        public float Width => width;
        public float Height => height;
        public float Fraction {get;private set;}
        public bool IsOpen => Fraction>=.999f;
        public Vector3 ClosedCenter => transform.parent.TransformPoint(transform.localPosition + closed*Vector3.down*(height*.5f));

        // Authored at the upper horizontal hinge; opening turns the lower
        // wooden panel inward beneath the garage roof, never through the street.
        public void Configure(string id,float leafWidth,float leafHeight,float inwardSwing)
        {
            doorId=id;width=leafWidth;height=leafHeight;openAngle=inwardSwing;
        }
        void Awake(){closed=transform.localRotation;}

        Vector3 At(Vector3 world)
            => Quaternion.Inverse(closed)*(transform.parent.InverseTransformPoint(world)-transform.localPosition);

        void Update()
        {
            if(!actor)actor=FindAnyObjectByType<Walk>();
            if(!actor || actor.menu.Paused || actor.menu.Choosing || Time.deltaTime<=0)return;
            var p=At(actor.transform.position);
            if(p.sqrMagnitude>2500f && actor.Car!=null)
            {
                // A just-ejected/unattended moving car can still be in the bay.
                // Keep using its actual pose rather than only the avatar.
                var farCar=At(actor.Car.Position);
                if(farCar.sqrMagnitude>2500f && Fraction==0 && hold==0)return;
            }
            else if(p.sqrMagnitude>2500f && Fraction==0 && hold==0)return;

            // Person approaches either face or stands under the panel sweep.
            bool person=p.y>-height-1.0f && p.y<.45f && Mathf.Abs(p.x)<width*.5f+.31f
                && p.z>-1.55f && p.z<height+.42f;
            bool approach=false,occupied=false;
            var car=actor.Car;
            if(car!=null)
            {
                var c=At(car.Position);
                if(c.y>-height-1.3f && c.y<.6f)
                {
                    // Local projection of the real Mesa's conservative hull:
                    // ensure its full length/width has left the inward sweep
                    // before initiating a close, even if it is parked or coasting.
                    Vector3 f=Quaternion.Inverse(closed)*transform.parent.InverseTransformDirection(
                        Quaternion.Euler(0,car.Heading,0)*Vector3.forward);
                    float spanX=Mathf.Abs(f.x)*2.45f+Mathf.Abs(f.z)*1.02f;
                    float spanZ=Mathf.Abs(f.z)*2.45f+Mathf.Abs(f.x)*1.02f;
                    occupied=Mathf.Abs(c.x)<width*.5f+spanX+.1f &&
                        c.z+spanZ>-.20f && c.z-spanZ<height+.15f;
                    float lead=Mathf.Clamp(5.5f+Mathf.Abs(car.Speed)*1.1f,5.5f,14f);
                    approach=(car.Occupied || Mathf.Abs(car.Speed)>.2f) &&
                        Mathf.Abs(c.x)<width*.5f+.12f && c.z>-lead-spanZ && c.z<lead;
                }
            }
            if(person || approach || occupied)hold=.70f;
            else hold=Mathf.Max(0,hold-Time.deltaTime);

            float target=hold>0?1:0;
            float next=Mathf.MoveTowards(Fraction,target,Time.deltaTime*(target>0?1.45f:.80f));
            if(next==Fraction)return;
            Fraction=next;
            float swing=Mathf.SmoothStep(0,openAngle,next);
            transform.localRotation=closed*Quaternion.AngleAxis(swing,Vector3.right);
            // The very same moving leaf is the render, walking/car collision
            // and shot proxy parent: update it before the avatar/car casts.
            Physics.SyncTransforms();
        }
    }
}
