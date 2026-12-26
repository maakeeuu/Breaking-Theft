using UnityEngine;

namespace ABQ
{
    // One-shot query on a jump edge; while active the ordinary motor yields.
    // Positions are always advanced via the real CharacterController, never warped.
    public sealed partial class Walk
    {
        internal bool WorldTraversalActive {get; private set;}
        internal bool TraversalMantle {get; private set;}
        float traverseClock,traverseDuration,crest,approachRoom,measuredDepth;
        Vector3 launchFeet,landingFeet,palmRest,farPalmRest,obstacleLipRest,travelDirection;
        bool twoHandSurface;
        Collider handSupport;
        internal float TraversalProgress => WorldTraversalActive?Mathf.Clamp01(traverseClock/traverseDuration):0;

        static float TRamp(float a,float b,float t)
            =>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
        Vector3 TraversePath(float t)
        {
            // Clear the near face vertically first; do not ease a diagonal
            // through a solid slab. Land only after the far face clears the hips.
            float travel=TRamp(.24f,.78f,t);
            var towardsLip=travelDirection*approachRoom;
            Vector3 p=launchFeet+towardsLip*TRamp(0,.22f,t)+(landingFeet-launchFeet-towardsLip)*travel;
            float lift=TRamp(.03f,.32f,t);
            p.y=Mathf.Lerp(Mathf.Lerp(launchFeet.y,crest,lift),landingFeet.y,TRamp(.69f,.99f,t));
            return p;
        }

        bool ClearTraverseSegment(Vector3 a,Vector3 b)
        {
            float skin=Mathf.Clamp(body.skinWidth,.014f,.07f);
            float r=Mathf.Max(.08f,body.radius-skin*.5f);
            var delta=b-a;
            if(delta.sqrMagnitude<.000001f)return true;
            Vector3 low=a+Vector3.up*(body.radius+skin+.018f);
            Vector3 high=a+Vector3.up*(body.height-body.radius+skin);
            return !Physics.CapsuleCast(low,high,r,delta.normalized,delta.magnitude,World,
                QueryTriggerInteraction.Ignore);
        }
        static bool SurfaceAt(Vector3 rayOrigin,float depth,out RaycastHit hit)
            =>Physics.Raycast(rayOrigin,Vector3.down,out hit,depth,1,QueryTriggerInteraction.Ignore)
              && !hit.rigidbody && hit.normal.y>=.78f && !SaulOfficeDoor.Owns(hit.collider);
        static bool SameHeight(Vector3 sample,float height,out RaycastHit hit)
            =>SurfaceAt(sample,.32f,out hit) && Mathf.Abs(hit.point.y-height)<.09f;

        // Phase III prioritizes locomotion: keep the complete implementation dormant.
        internal static bool ParkourEnabled=>false;
        internal bool TryBeginWorldTraversal(Vector3 desired,float dt)
        {
            if(!ParkourEnabled)return false;
            if(WorldTraversalActive || Jumping || Pool.Wet || Pool.OnBoard || access.Moving || access.Below
                || !body.enabled || !body.isGrounded || dt<=0 || menu.HandsBusy || menu.Phone.Visible
                || Weapon.Aiming || Weapon.Reloading || Weapon.Drawn || Keys.InHand || Cash.InHand
                || Keys.Busy || Cash.Busy || desired.sqrMagnitude<.3f || Health.Dead)return false;
            Vector3 feet=transform.position,fwd=Vector3.ProjectOnPlane(desired,Vector3.up).normalized;
            if(Vector3.Dot(fwd,transform.forward)<.72f)return false;
            float radius=body.radius;
            if(!Physics.Raycast(feet+Vector3.up*.29f,fwd,out var face,radius+.56f,1,QueryTriggerInteraction.Ignore)
                || face.rigidbody || Vector3.Dot(face.normal,-fwd)<.70f || SaulOfficeDoor.Owns(face.collider))return false;
            // Do not grab the side of another player, the Mesa, a moving gate,
            // or an unseen grip through a wall. Real upper surface required.
            Vector3 lip=face.point+fwd*.052f;lip.y=feet.y+1.31f;
            if(!SurfaceAt(lip,1.30f,out var top) || top.collider!=face.collider ||
                top.collider.GetComponentInParent<JesseGarageDoor>())return false;
            float h=top.point.y-feet.y;
            if(h<Mathf.Max(.26f,groundStep+.018f) || h>1.08f)return false;
            Vector3 right=Vector3.Cross(Vector3.up,fwd);
            var sideProbe=top.point+Vector3.up*.18f-right*.145f;
            if(!SameHeight(sideProbe,top.point.y,out var palm)||palm.collider!=top.collider)return false;
            float lipToEnd=0;
            for(int i=1;i<=9;i++)
            {
                if(!SameHeight(top.point+fwd*(i*.10f)+Vector3.up*.18f,top.point.y,out _))break;
                lipToEnd=i*.10f;
            }
            bool mantle=lipToEnd>=2*radius+.15f;
            // A narrow rail has to be crossed, a broad surface is mounted.
            Vector3 target=top.point+fwd*(mantle?radius+.095f:lipToEnd+radius+.215f);
            target.y=top.point.y+.17f;
            if(!SurfaceAt(target,h+.78f,out var floor) || floor.point.y<feet.y-.42f ||
                mantle && Mathf.Abs(floor.point.y-top.point.y)>.07f ||
                !mantle && floor.point.y>top.point.y-.12f)return false;
            target.y=floor.point.y+.01f;
            // Both the leading and trailing foot need a real landing support.
            foreach(float sign in landingSigns)
            {
                Vector3 test=target+right*(radius*.60f*sign)+Vector3.up*.17f;
                if(!SameHeight(test,floor.point.y,out _))return false;
            }
            var bottom=target+Vector3.up*(radius+.055f);
            var headroom=target+Vector3.up*(body.height-radius+.045f);
            if(Physics.CheckCapsule(bottom,headroom,Mathf.Max(.08f,radius-.023f),World,QueryTriggerInteraction.Ignore))
                return false;
            launchFeet=feet;landingFeet=target;crest=top.point.y+.12f;
            // Refine the actual far face for the skeletal clearance solver. The
            // original 10cm feeler still classifies/moves the motor, but could
            // underestimate narrow solid thickness by nearly a full feeler.
            float depthLo=lipToEnd,depthHi=lipToEnd+.10f;
            for(int i=0;i<6;i++){
                float d=(depthLo+depthHi)*.5f;
                if(SameHeight(top.point+fwd*d+Vector3.up*.18f,top.point.y,out var edge) && edge.collider==top.collider)depthLo=d;
                else depthHi=d;
            }
            travelDirection=fwd;measuredDepth=depthLo+.052f;
            approachRoom=Mathf.Clamp(Vector3.Dot(top.point-feet,fwd)-radius-.15f,0,.24f);
            twoHandSurface=false;
            var faceTop=new Vector3(face.point.x,top.point.y,face.point.z);
            obstacleLipRest=top.collider.transform.InverseTransformPoint(faceTop);
            if(mantle)
            {
                // The broad real surface can accept shoulder-width palms farther
                // in than its front nosing; this clears the advancing knee lane
                // and avoids hands reaching backwards below the top at transfer.
                // Both hand anchors are chosen once, and both must be actual hits
                // on the SAME obstacle. No target sleight-of-hand mid-mantle.
                var deep=top.point+fwd*Mathf.Min(.155f,lipToEnd*.25f)+Vector3.up*.18f;
                if(SameHeight(deep-right*.225f,top.point.y,out var nearDeep) && nearDeep.collider==top.collider &&
                    SameHeight(deep+right*.225f,top.point.y,out var farDeep) && farDeep.collider==top.collider)
                {palm=nearDeep;twoHandSurface=true;farPalmRest=top.collider.transform.InverseTransformPoint(farDeep.point);}
                else if(SameHeight(top.point+Vector3.up*.18f+right*.16f,top.point.y,out var far) && far.collider==top.collider)
                {twoHandSurface=true;farPalmRest=top.collider.transform.InverseTransformPoint(far.point);}
            }
            // Check the surveyed handholds against the original rig's folded
            // support envelope along the high-load arc, before committing to a
            // context action. Impossible hands are an ordinary jump, not a
            // fictitious contact later in the animation.
            var farPoint=twoHandSurface?top.collider.transform.TransformPoint(farPalmRest):palm.point;
            foreach(float loadPhase in reachPhases)
            {
                if(!mantle && loadPhase>.56f)continue;
                if(!motion.CanTraverseSupport(TraversePath(loadPhase),fwd,palm.point,farPoint,mantle,twoHandSurface && loadPhase>=.32f))return false;
            }
            Vector3 previous=feet;
            for(int i=1;i<=15;i++)
            {
                Vector3 next=TraversePath(i/15f);
                if(!ClearTraverseSegment(previous,next))return false;
                previous=next;
            }
            TraversalMantle=mantle;
            handSupport=top.collider;
            palmRest=handSupport.transform.InverseTransformPoint(palm.point);
            traverseDuration=(mantle?.89f:.73f)+h*.17f;traverseClock=0;
            WorldTraversalActive=true;menu.HandsBusy=true;velocity=Vector3.zero;vertical=0;
            motion.ResetFootContacts();
            return AdvanceWorldTraversal(dt);
        }

        static readonly float[] landingSigns={-1f,1f};
        static readonly float[] reachPhases={.25f,.40f,.54f,.65f};
        internal bool AdvanceWorldTraversal(float dt)
        {
            if(WorldSeatActive)return AdvanceSeat(dt);
            if(!WorldTraversalActive)return false;
            if(dt<=0)return true;
            if(!handSupport || !body.enabled || Health.Dead || Fall.Active){CancelWorldTraversal();return false;}
            // Incremental live sweeps handle objects entering the previously
            // clear route. The motor resumes falling from the LAST valid point.
            int steps=Mathf.Clamp(Mathf.CeilToInt(dt/.02f),1,6);
            for(int i=0;i<steps;i++)
            {
                traverseClock=Mathf.Min(traverseDuration,traverseClock+dt/steps);
                Vector3 goal=TraversePath(TraversalProgress);
                if(!ClearTraverseSegment(transform.position,goal))
                {CancelWorldTraversal();return true;}
                body.Move(goal-transform.position);
                if((transform.position-goal).sqrMagnitude>.085f*.085f)
                {CancelWorldTraversal();return true;}
            }
            transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(travelDirection),dt*210f);
            motion.VaultPose(TraversalProgress,handSupport.transform.TransformPoint(palmRest),
                handSupport.transform.TransformPoint(farPalmRest),twoHandSurface,launchFeet,landingFeet,
                handSupport.transform.TransformPoint(obstacleLipRest),travelDirection,measuredDepth,TraversalMantle,dt);
            if(traverseClock>=traverseDuration)
            {
                // Animation->motor handoff: supported landing at real feet.
                body.Move(Vector3.down*.025f);
                motion.Land=TraversalMantle?.14f:.29f;
                sound.Land(motion.Land);
                CancelWorldTraversal();
            }
            return true;
        }

        internal void CancelWorldTraversal()
        {
            if(WorldSeatActive)FinishSeat();
            if(!WorldTraversalActive)return;
            WorldTraversalActive=false;handSupport=null;traverseClock=0;
            menu.HandsBusy=false;vertical=-1.5f;velocity=Vector3.zero;
            motion.ResetFootContacts();
        }
    }
}
