using UnityEngine;

namespace ABQ
{
    // The door panels are solid. Update their colliders before the walking capsule
    // advances, so the character and the camera see the same opening.
    internal sealed class Passage
    {
        readonly Transform player, slider;
        readonly Hinge front, garage, utility;
        readonly WalterMotion motion;
        readonly Vector3 shut;
        readonly Collider[] contacts=new Collider[8];
        readonly float radius;

        const float Travel=1.59f;
        float progress, holdSlide, slideTime, handOffset, handSign, approach;
        float bumpRate,reachRate;
        Vector3 heldLocal;
        Transform previousLeaf;
        Vector3 previousHandle;
        readonly PalmIntent latch=new();
        // One reusable request per actor. Pick a reachable moving handle in the
        // travel corridor; a far handle is not an invitation to grow an arm.
        internal sealed class PalmIntent
        {
            internal Vector3 Feet;
            Vector3 right,forward,travel;
            bool busy;
            float best;
            internal Vector3 Contact;
            internal float Side,Weight,Effort;
            internal Transform Leaf;
            internal void Begin(Transform who,Vector3 velocity,bool rightBusy)
            {
                Feet=who.position;right=who.right;forward=who.forward;travel=velocity;
                best=float.PositiveInfinity;Weight=0;busy=rightBusy;
            }
            internal void Offer(Transform leaf,Vector3 along,float latchAt,float high,float depth,float angle)
            {
                Vector3 n=leaf.TransformDirection(Vector3.Cross(Vector3.up,along).normalized);
                Vector3 centre=leaf.TransformPoint(along*latchAt+Vector3.up*high);
                float face=Vector3.Dot(Feet-centre,n)>=0?1:-1;
                Vector3 surface=centre+n*(face*depth);
                Vector3 from=surface-(Feet+Vector3.up*high);
                if(travel.sqrMagnitude<.008f || Vector3.Dot(from,forward)<-.14f ||
                    Vector3.Dot(from,travel.normalized)<-.05f || Mathf.Abs(from.y)>.25f)return;
                float side=busy?-1:Vector3.Dot(from,right)>=0?1:-1;
                Vector3 shoulder=Feet+Vector3.up*1.40f+right*(.178f*side);
                float distance=(surface-shoulder).magnitude;
                if(distance>=.88f || distance>=best)return;
                best=distance;Contact=surface;Side=side;Leaf=leaf;
                float relativeInertia=Mathf.Pow(Mathf.Max(.20f,latchAt+.12f),2)*
                    Mathf.Max(.014f,(depth-.025f)*2);
                Effort=Mathf.InverseLerp(.014f,.068f,relativeInertia);
                Weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.88f,.58f,distance))*
                    (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(51,74,angle)));
            }
        }
        bool PullContact(Vector3 velocity)
        {
            latch.Begin(player,velocity,motion.RightHandBusy);
            front.FindLatch(latch);garage.FindLatch(latch);utility.FindLatch(latch);
            SaulOfficeDoor.FindLatch(latch);
            return latch.Weight>.001f;
        }

        void HandleLoad(Transform leaf,Vector3 handle,float effort,bool palm,float dt)
        {
            Vector3 moving=leaf && previousLeaf==leaf && dt>.00001f ?
                Vector3.ClampMagnitude((handle-previousHandle)/dt,3.8f):Vector3.zero;
            motion.HandleVelocity=Vector3.Lerp(motion.HandleVelocity,moving,1-Mathf.Exp(-dt*13));
            motion.HandleEffort=Mathf.MoveTowards(motion.HandleEffort,effort,dt*7f);
            motion.SlidingPalm=palm;previousLeaf=leaf;previousHandle=handle;
        }

        void EaseReach(float goal,float dt)
        {
            // Finite acquisition/release; do not jump to a new opposite
            // wrist while the old hand still bears against a moving leaf.
            motion.Reach=Mathf.SmoothDamp(motion.Reach,goal,ref reachRate,
                goal>motion.Reach?.054f:.084f,14f,dt);
            if(goal<.0001f && motion.Reach<.001f){motion.Reach=0;reachRate=0;}
        }
        void ReleaseHandle(float dt)
        {
            EaseReach(0,dt);
            if(previousLeaf && motion.Reach>.001f){
                var actual=previousLeaf.TransformPoint(heldLocal);
                motion.ReachTarget=actual;
                HandleLoad(previousLeaf,actual,motion.HandleEffort,motion.SlidingPalm,dt);
            }else HandleLoad(null,Vector3.zero,0,false,dt);
        }
        internal float FrontAngle => front.Angle;
        internal float GarageAngle => garage.Angle;
        internal float UtilityAngle => utility.Angle;
        internal float Slide { get; private set; }
        internal Vector3 Deflection { get; private set; }

        internal Passage(Transform player,WalterMotion motion)
        {
            this.player=player;
            this.motion=motion;
            radius=player.GetComponent<CharacterController>().radius;
            front=new Hinge("Front hinge");
            garage=new Hinge("Garage hinge",clearHall:true);
            utility=new Hinge("Utility hinge");
            slider=GameObject.Find("Patio slider").transform;
            shut=slider.position;
        }

        internal void ResetActorContact()
        {
            Deflection=Vector3.zero;
            bumpRate=0;
            motion.Bump=motion.Reach=0;
        }

        internal void Tick(Vector3 desiredVelocity,float dt)
        {
            desiredVelocity.y=0;
            var p=player.position;
            bool moved=front.Swing(p,desiredVelocity,radius,dt);
            moved|=garage.Swing(p,desiredVelocity,radius,dt);
            moved|=utility.Swing(p,desiredVelocity,radius,dt);
            moved|=SaulOfficeDoor.TickAll(p,desiredVelocity,radius,dt);
            moved|=SlidePanel(p,desiredVelocity,dt);
            if(moved)Physics.SyncTransforms();
            Shoulders(p,desiredVelocity,dt);
        }

        sealed class Hinge
        {
            readonly Transform leaf;
            readonly Quaternion closed, inverse;
            readonly float length, thickness;
            readonly bool clearHall;
            float swingRate, hold, pushSign;
            bool folded;
            public Transform Panel => leaf;
            public float Angle { get; private set; }

            public Hinge(string name,bool clearHall=false)
            {
                this.clearHall=clearHall;
                leaf=GameObject.Find(name).transform;
                closed=leaf.rotation;
                inverse=Quaternion.Inverse(closed);
                var box=leaf.GetComponent<BoxCollider>();
                length=box.size.z*.5f-box.center.z;
                thickness=box.size.x*.5f;
            }

            public void FindLatch(PalmIntent intent)
            {
                if(Mathf.Abs(Angle)<=74)
                    intent.Offer(leaf,Vector3.back,length-.12f,1.015f,thickness+.025f,Mathf.Abs(Angle));
            }
            // In the closed frame each leaf runs along -Z. Apply the impulse
            // away from the character only on swept contact with the panel.
            public bool Swing(Vector3 p,Vector3 travel,float radius,float dt)
            {
                Vector3 worldOffset=p-leaf.position;
                if(pushSign==0 && worldOffset.sqrMagnitude>4f)return false;
                Vector3 d=inverse*worldOffset;
                Vector3 velocity=inverse*travel;
                Vector3 next=d+velocity*dt;
                if(pushSign==0)
                {
                    if(p.y<-.15f || next.z>-.02f || next.z< -length ||
                       Mathf.Abs(velocity.x)<.035f || velocity.x*d.x>0 ||
                       Mathf.Abs(next.x)>radius+thickness+.015f)return false;
                    pushSign=-Mathf.Sign(velocity.x);
                    swingRate=pushSign*Mathf.Clamp(Mathf.Abs(velocity.x)*196,100,315);
                    hold=.38f;
                }

                // Keep the entire sweep clear during reversal and while the player
                // is standing on the hinge side. A damped return slows at the jamb.
                // Leaving the garage, a turn toward the hinge presses the
                // already open panel farther back against the hall wall.
                if(clearHall && Angle< -80 && d.x>.31f && d.x<length+.22f &&
                   next.z> -radius-.08f && velocity.z>.05f)folded=true;
                bool occupied=p.y>-.15f && Mathf.Abs(d.x)<1.50f &&
                    d.z> -length-.34f && d.z<(folded?length+.34f:.43f);
                if(occupied && hold>0)hold=.38f;
                else if(occupied)
                {
                    // A late return meets the moving panel itself. Merely walking
                    // back within the sweep radius must not reopen a closing door.
                    Vector3 local=Quaternion.Inverse(leaf.rotation)*(worldOffset+travel*dt);
                    if(local.z<0 && local.z> -length-.04f && Mathf.Abs(local.x)<radius+.105f)
                    {
                        if(Mathf.Abs(Angle)<9 && Mathf.Abs(velocity.x)>.05f)
                            pushSign=-Mathf.Sign(velocity.x);
                        hold=.38f;
                        swingRate=pushSign*155;
                    }
                }
                else hold=Mathf.Max(0,hold-dt);
                bool opening=hold>0;
                float target=opening?pushSign*(folded?155:91):0;
                float angle=Mathf.SmoothDamp(Angle,target,ref swingRate,
                    opening?.21f:.28f,Mathf.Infinity,dt);
                if(Mathf.Abs(target-angle)<.12f)
                {
                    angle=target;
                    swingRate=0;
                    if(!opening){pushSign=0;folded=false;}
                }
                if(angle==Angle)return false;
                Angle=angle;
                leaf.rotation=closed*Quaternion.Euler(0,angle,0);
                return true;
            }
        }

        bool SlidePanel(Vector3 p,Vector3 velocity,float dt)
        {
            float dz=shut.z-p.z;
            float distance=Mathf.Abs(dz);
            float side=Mathf.Sign(dz);
            float normalSpeed=velocity.z*side;
            float lane=p.x-shut.x;
            bool inPath=p.y>-.15f && Mathf.Abs(lane)<.78f;
            bool approaching=inPath && normalSpeed>.06f && distance<.88f;
            if(holdSlide<=0 && approaching)
            {
                // The handle is on the free edge. A crossing nearer the fixed
                // pane uses a palm against the glass instead of stretching an arm.
                approach=side;
                handSign=motion.RightHandBusy?-1:side;
                handOffset=Mathf.Min(.765f,lane+(handSign==side?.41f:.04f));
                // Give a wide push more lead time than a narrow one. Finish
                // the stroke on momentum after the hand leaves the panel.
                slideTime=Mathf.Clamp(.54f/normalSpeed,.34f,.64f);
                float fraction=Mathf.Clamp01((.81f-lane+radius+.04f)/Travel);
                float lead=radius+.082f+normalSpeed*slideTime*Mathf.Lerp(.27f,.89f,fraction);
                if(distance<=lead)holdSlide=.56f;
            }
            if(holdSlide>0)
            {
                if(distance<.96f && Mathf.Abs(lane)<1.11f)holdSlide=.56f;
                else holdSlide=Mathf.Max(0,holdSlide-dt);
            }
            float before=Slide;
            if(holdSlide>0)
            {
                float rate=1/slideTime;
                if(approaching)
                {
                    // A late acceleration near the fixed pane needs a faster
                    // push. Clear the capsule by the time it reaches the track.
                    float gap=Mathf.Max(.015f,distance-radius-.048f);
                    float needed=Mathf.Clamp01((.81f-lane+radius+.04f)/Travel);
                    float phase=.5f-Mathf.Sin(Mathf.Asin(1-2*needed)/3);
                    rate=Mathf.Max(rate,Mathf.Min(5,(phase-progress)*normalSpeed/gap));
                }
                progress=Mathf.MoveTowards(progress,1,dt*rate);
            }
            else progress=Mathf.MoveTowards(progress,0,dt/.91f);
            Slide=Travel*Mathf.SmoothStep(0,1,progress);
            if(Slide!=before)slider.position=shut-Vector3.right*Slide;

            bool reaching=approaching && side==approach && Slide<.66f;
            float weight=reaching?Mathf.SmoothStep(1,0,Mathf.InverseLerp(.30f,.66f,Slide)):0;
            if(!reaching && PullContact(velocity))
            {
                // Fade the old hand before transferring ownership to the opposite one.
                if(motion.Reach>.10f && (motion.ReachSide!=latch.Side || previousLeaf && previousLeaf!=latch.Leaf))
                {
                    ReleaseHandle(dt);
                    return Slide!=before;
                }
                HandleLoad(latch.Leaf,latch.Contact,latch.Effort,false,dt);
                motion.ReachTarget=latch.Contact;motion.ReachSide=latch.Side;
                heldLocal=latch.Leaf.InverseTransformPoint(latch.Contact);
                EaseReach(latch.Weight,dt);
                return Slide!=before;
            }
            if(reaching)
            {
                motion.ReachSide=handSign;
                motion.ReachTarget=slider.position+new Vector3(handOffset,
                    handOffset>.75f?1.15f:1.32f,-approach*(handOffset>.75f?.08f:.015f));
                heldLocal=slider.InverseTransformPoint(motion.ReachTarget);
                HandleLoad(slider,motion.ReachTarget,.52f,handOffset<=.75f,dt);EaseReach(weight,dt);
            }
            else ReleaseHandle(dt);
            return Slide!=before;
        }

        // A narrow body capsule alone slides straight along a jamb. Sample the
        // wider upper arms independently, including contact on the trailing edge.
        float Pressure(Vector3 point)
        {
            const float width=.143f;
            int count=Physics.OverlapSphereNonAlloc(point,width,contacts,1,QueryTriggerInteraction.Ignore);
            float nearest=width*width;
            for(int i=0;i<count;i++)
            {
                var c=contacts[i];
                var t=c.transform;
                if(t==slider || t==front.Panel || t==garage.Panel || t==utility.Panel || SaulOfficeDoor.Owns(c))continue;
                nearest=Mathf.Min(nearest,(point-c.ClosestPoint(point)).sqrMagnitude);
                if(nearest==0f)return 1f; // Already at maximum pressure; later contacts cannot reduce it.
            }
            return Mathf.Clamp01((width-Mathf.Sqrt(nearest))/.071f);
        }

        void Shoulders(Vector3 p,Vector3 velocity,float dt)
        {
            float impact=0;
            Vector3 right=player.right;
            if(velocity.sqrMagnitude>.0025f && p.y>-.15f)
            {
                var center=p+velocity*dt+Vector3.up*(1.37f-.16f*motion.Sneak);
                // Equal pressure at both shoulders means a frontal stop.
                impact=Pressure(center+right*.206f)-Pressure(center-right*.206f);
                impact*=Mathf.Clamp01(velocity.magnitude/1.05f);
            }
            Deflection=-right*(impact*.29f);
            motion.Bump=Mathf.SmoothDamp(motion.Bump,impact,ref bumpRate,
                Mathf.Abs(impact)>Mathf.Abs(motion.Bump)?.052f:.19f,Mathf.Infinity,dt);
        }
    }
}
