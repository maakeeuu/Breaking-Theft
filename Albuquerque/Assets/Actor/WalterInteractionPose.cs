using UnityEngine;

namespace ABQ
{
    // Contact correction after the character's authored study. Both actors share
    // named anatomical anchors; CharacterController remains the sole root owner.
    public sealed partial class WalterMotion
    {
        internal Vector2 DriverLoad;
        internal float CallToEar, HandsetTap;
        internal float HandleEffort;
        internal Vector3 HandleVelocity;
        internal bool SlidingPalm;
        internal float LastHandleError { get; private set; }
        // QA can compare a moving solid against the actual solved wrist/palm;
        // requested weight is separate from the distance to the physical support.
        internal float TraversalPalmLoad { get; private set; }
        internal float TraversalPalmError { get; private set; }
        internal float TraversalSecondPalmLoad { get; private set; }
        internal float TraversalSecondPalmError { get; private set; }

        sealed partial class Limb
        {
            internal void GripContact(Vector3 point,float weight)
            {
                Vector3 toward=(point-arm.Position).normalized;
                ReachPalm(point,toward,weight);
            }
            internal float ContactError(Vector3 point)
                => Vector3.Distance(hand.Position+(point-arm.Position).normalized*.078f,point);
            internal void DeviceContact(WalterMotion actor,Vector3 centre,Quaternion orientation,float acquire)
            {
                var joint=centre+orientation*Wrist;
                // Solve a single downward/outward elbow branch throughout
                // reading, the call arc and putting the device away. No
                // accumulation/multiplication of unwrap turns in an elbow.
                Solve(arm,elbow,bicep,forearm,armLength,forearmLength,joint,PhoneContactMath.Pole(Side),acquire);
                hand.Mix(orientation*Grip,acquire);
                var actual=hand.Delta*Quaternion.Inverse(Grip);
                actor.Handset.SetLocalPositionAndRotation(hand.Position-actual*Wrist,actual);
            }
            internal void CallArc(WalterMotion actor,Vector3 earCentre,Quaternion earAngle,float amount,float tap,float acquire)
            {
                var screenAngle=actor.Handset.localRotation*Quaternion.Euler(-2.6f*tap,0,0);
                var screen=actor.Handset.localPosition+screenAngle*Wrist-Vector3.up*(tap*.002f);
                var ear=earCentre+earAngle*Wrist;
                // Descending from the ear while closing the phone must
                // preserve the shoulder-to-hand span. Rotating a linear
                // phone-centre path used to bend through the shoulder.
                var wrist=PhoneContactMath.Wrist(arm.Position,screen,ear,amount,Side,armLength,forearmLength);
                var orientation=Quaternion.Slerp(screenAngle,earAngle,amount);
                DeviceContact(actor,wrist-orientation*Wrist,orientation,acquire);
            }
            internal Vector3 ShoulderPosition=>arm.Position;
            // The old 'palm' was a point extrapolated 78mm along a downwards
            // forearm, so fingers literally pointed through the obstacle. Native
            // volar pads are surveyed from the palm skin polygons, per character.
            Vector3 PalmCentre(bool jesse)=>jesse?new Vector3(-Side*.0161f,-.0463f,.0090f):
                Side>0?new Vector3(-.0292f,-.0453f,.0135f):new Vector3(.0290f,-.0459f,.0126f);
            Quaternion PalmOrientation(Vector3 forward,bool jesse)
            {
                var normal=jesse?new Vector3(-Side*.9942f,-.0729f,-.0790f):Side>0?
                    new Vector3(-.9964f,.0843f,.0059f):new Vector3(.9978f,.0434f,-.0504f);
                var longitudinal=Vector3.ProjectOnPlane(new Vector3(Side*.002f,-.084f,.012f),normal).normalized;
                var fingers=Vector3.ProjectOnPlane(forward+Vector3.right*(Side*.14f),Vector3.up).normalized;
                return Quaternion.LookRotation(fingers,Vector3.down)*Quaternion.Inverse(Quaternion.LookRotation(longitudinal,normal));
            }
            internal Vector3 SupportWrist(Vector3 target,Vector3 forward,bool jesse)
                =>target+Vector3.up*.0025f-PalmOrientation(forward,jesse)*PalmCentre(jesse);
            internal bool CanReachTraversalEnvelope(Vector3 target,Vector3 hipsBind,bool mantle,bool jesse)
            {
                // Conservative envelope of the folded native torso + original arm.
                // A fixed anchor outside this range cannot be rescued by pose IK.
                var wrist=SupportWrist(target,Vector3.forward,jesse);
                // Best available fold at the lower end of the safe torso range,
                // not its upright starting pose. This is a conservative rejection
                // envelope; runtime projection still has to meet the actual palm.
                var torso=new Vector3(0,target.y+.12f,.165f);
                var shoulder=torso+Quaternion.Euler(mantle?56:62,0,0)*(arm.Rest-hipsBind);
                return Vector3.Distance(wrist,shoulder)<armLength+forearmLength+.58f;
            }
            internal Vector3 SupportShift(Vector3 local,Vector3 forward,bool jesse)
            {
                var d=SupportWrist(local,forward,jesse)-arm.Position;
                float reach=armLength+forearmLength-.027f;
                return d.normalized*Mathf.Max(0,d.magnitude-reach);
            }
            internal float PalmDown(Vector3 local,Vector3 forward,float load,bool jesse,WalterMotion actor,Vector3 lip,Vector3 worldForward,float depth,bool mantle)
            {
                var rotation=PalmOrientation(forward,jesse);
                var centre=PalmCentre(jesse);
                var wrist=SupportWrist(local,forward,jesse);
                // The weight acquired by the palm is not a partial target after
                // contact; the elbow carries it with the original bone lengths.
                float follow=SmoothBand(0,.82f,load);
                float orientation=follow;
                var pole=new Vector3(Side*.78f,.02f,-1f);
                // On acquiring/releasing a support the palm travels ABOVE the
                // closed solid, not through its face as joint rotations blend.
                // This does not move the real contact or alter fully-loaded IK.
                var moving=Vector3.Lerp(hand.Position,wrist,follow);
                var w=actor.transform.TransformPoint(moving);
                float along=Vector3.Dot(w-lip,worldForward);
                float margin=Mathf.Min(.115f,Mathf.Max(0,along+.115f));
                if(!mantle)margin=Mathf.Min(margin,Mathf.Max(0,depth+.115f-along));
                float avoid=SmoothBand(0,.10f,margin)*(1-SmoothBand(.92f,1,follow));
                float rise=Mathf.Max(0,wrist.y+.095f*(1-follow)-moving.y)*avoid;
                if(rise>.001f && follow<.999f){
                    moving.y+=rise;Solve(arm,elbow,bicep,forearm,armLength,forearmLength,moving,pole,1);
                    orientation=Mathf.Max(follow,.87f*avoid);
                }else Solve(arm,elbow,bicep,forearm,armLength,forearmLength,wrist,pole,follow);
                hand.Mix(rotation,orientation);
                return Vector3.Distance(hand.Offset(centre),local);
            }
            internal void CounterVaultArm(float lift,float settle)
            {
                arm.Mix(Quaternion.Euler(-24f-26*settle,Side*7,Side*(32f+13f*lift)),lift);
                elbow.Mix(Quaternion.Euler(-48f-22*settle,Side*11,Side*29f),lift);
                hand.Mix(Quaternion.Euler(-22f,Side*12f,Side*25f),lift);
            }
            // Signed clearance of a limb's conservative swept radius from the
            // surveyed top/near-face corner. Below the top is permissible only
            // in front of the solid (or beyond the far edge of a narrow vault).
            static float ObstaclePenalty(Vector3 local,float radius,Vector3 lip,Vector3 forward,float depth,bool mantle)
            {
                // All trial limbs share the already converted actor-space lip.
                // Keep the search pure vector math, not thousands of Transform
                // calls or additional Physics raycasts during a context action.
                float along=Vector3.Dot(local-lip,forward),height=local.y-lip.y;
                float horizontal=along<0?-along:!mantle&&along>depth?along-depth:0;
                if(horizontal>radius)return 0;
                float clear=horizontal<=0?height:height<=0?horizontal:Mathf.Sqrt(horizontal*horizontal+height*height);
                return Mathf.Max(0,radius-clear);
            }
            float LegPenalty(Vector3 hip,Vector3 knee,Vector3 ankle,Vector3 lip,Vector3 forward,float depth,bool mantle)
            {
                float cost=0;
                for(int i=0;i<=8;i++){
                    float t=i/8f;
                    cost=Mathf.Max(cost,ObstaclePenalty(Vector3.Lerp(hip,knee,t),Mathf.Lerp(.125f,.104f,t),lip,forward,depth,mantle));
                    cost=Mathf.Max(cost,ObstaclePenalty(Vector3.Lerp(knee,ankle,t),Mathf.Lerp(.104f,.072f,t),lip,forward,depth,mantle));
                }
                return cost;
            }
            Vector3 TraversePole(WalterMotion actor,Vector3 target,Vector3 preferred,Vector3 lip,Vector3 forward,float depth,bool mantle,out float penetration)
            {
                var hip=thigh.Position;var v=target-hip;var axis=v.normalized;
                lip=actor.transform.InverseTransformPoint(lip);forward=actor.transform.InverseTransformDirection(forward);
                penetration=0;
                if(v.sqrMagnitude<.000001f)return preferred;
                float length=Mathf.Clamp(v.magnitude,Mathf.Abs(upperLength-lowerLength)+.001f,upperLength+lowerLength-.001f);
                float along=(upperLength*upperLength-lowerLength*lowerLength+length*length)/(2*length);
                float radius=Mathf.Sqrt(Mathf.Max(0,upperLength*upperLength-along*along));
                var normal=Vector3.ProjectOnPlane(preferred,axis).normalized;
                var baseKnee=hip+axis*along+normal*radius;
                float basePenalty=LegPenalty(hip,baseKnee,hip+axis*length,lip,forward,depth,mantle);
                penetration=basePenalty;
                if(basePenalty<.003f)return preferred;
                // The analytic knee may otherwise choose the *lower* branch as
                // endpoints cross a mantle lip. Search the forward/up/lateral
                // part of its true two-link circle instead of clipping the knee.
                // Legs keep their original length and always bend anteriorly.
                var raised=Vector3.ProjectOnPlane(new Vector3(Side*.34f,1f,.33f),axis).normalized;
                if(raised.sqrMagnitude<.1f)return preferred;
                var best=normal;float score=basePenalty;
                for(int i=1;i<=8;i++){
                    var pole=Vector3.Slerp(normal,raised,i/8f).normalized;
                    if(Vector3.Dot(pole,Vector3.forward)<-.24f)continue;
                    var knee=hip+axis*along+pole*radius;
                    float gap=LegPenalty(hip,knee,hip+axis*length,lip,forward,depth,mantle);
                    float cost=gap+.006f*i/8f;
                    if(cost<score){score=cost;best=pole;penetration=gap;}
                }
                return best;
            }
            Vector3 traversalCorrection;
            float previousTraversalP=1;
            void ClearTraversalLeg(WalterMotion actor,float p,ref Vector3 target,ref Vector3 pole,Vector3 preferred,Vector3 lip,Vector3 forward,float depth,bool mantle)
            {
                if(p<previousTraversalP)traversalCorrection=Vector3.zero;
                previousTraversalP=p;
                var original=target;
                pole=TraversePole(actor,target,preferred,lip,forward,depth,mantle,out float gap);
                if(p>.89f){traversalCorrection=Vector3.zero;return;}
                // Release a prior tuck progressively once it is no longer needed.
                var eased=Vector3.MoveTowards(traversalCorrection,Vector3.zero,Mathf.Max(.006f,Time.deltaTime*1.9f));
                float priorGap=gap;var priorPole=pole;
                if(eased.sqrMagnitude>.000001f)priorPole=TraversePole(actor,original+eased,preferred,lip,forward,depth,mantle,out priorGap);
                float bestScore=gap;var selected=Vector3.zero;
                if(priorGap<=gap+.003f && eased.sqrMagnitude>.000001f){selected=eased;pole=priorPole;bestScore=priorGap;}
                if(Mathf.Min(gap,priorGap)>.009f && p>.045f && p<.86f){
                    // A fixed ankle can make every legal knee branch intersect.
                    // During the airborne arc only, search small physically
                    // achievable tucks of that same shoe; do not lengthen limbs.
                    var horizontal=actor.transform.InverseTransformDirection(forward);
                    for(int i=0;i<=4;i++)for(int j=-2;j<=2;j++){
                        if(i==0 && j==0)continue;
                        var c=Vector3.up*(i*.045f)+horizontal*(j*.041f);
                        var q=TraversePole(actor,original+c,preferred,lip,forward,depth,mantle,out float d);
                        float score=d+.075f*c.magnitude+.015f*(c-traversalCorrection).magnitude;
                        if(score<bestScore){bestScore=score;selected=c;pole=q;}
                    }
                }
                traversalCorrection=selected;target=original+selected;
            }
            internal void TraverseShoe(WalterMotion actor,float p,Vector3 start,Vector3 finish,
                Vector3 lip,Vector3 horizontal,float depth,bool mantle,bool leading,bool window)
            {
                Vector3 right=Vector3.Cross(Vector3.up,horizontal);
                float carry=SmoothBand(leading?(mantle?.13f:.18f):.34f,leading?(mantle?.65f:.73f):.89f,p);
                float tucked=SmoothBand(leading?.05f:.17f,leading?.34f:.43f,p)*
                    (1-SmoothBand(leading?.65f:.70f,leading?.87f:.96f,p));
                float bounce=tucked*(1-SmoothBand(.4f,.78f,p));
                float spread=window?.022f:mantle?.045f:.15f;
                Vector3 point=Vector3.Lerp(start,finish,carry)+right*(Side*.106f+
                    (mantle || window?Side:1f)*spread*tucked)+horizontal*((leading?.075f:-.060f)*tucked);
                float along=Vector3.Dot(point-lip,horizontal);
                // Raise the actual shoe *before* its toe reaches the near nose;
                // keep its heel above the far edge. The powered capsule path is
                // only the collision envelope, not the two ankle trajectories.
                float above=SmoothBand(-.38f,-.21f,along)*(mantle?1:
                    (1-SmoothBand(depth+.105f,depth+.30f,along)));
                float plane=Mathf.Lerp(start.y,finish.y,carry);
                float obstacle=Mathf.Max(plane,lip.y+.023f);
                point.y=Mathf.Lerp(plane,obstacle,above)+.101f+
                    tucked*(mantle?.135f:.134f)+(leading?.056f:.025f)*bounce;
                var target=actor.transform.InverseTransformPoint(point);
                var preferred=new Vector3(window?Side*.16f:mantle?Side*.24f:.61f+Side*.19f,.10f,1);
                var pole=preferred;
                ClearTraversalLeg(actor,p,ref target,ref pole,preferred,lip,horizontal,depth,mantle);
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,target,pole,1);
                foot.Rotate(Quaternion.Euler(-14*tucked,Side*6*tucked,Side*4*tucked));
            }
        }

        Vector3 DoorLoadOffset()
        {
            if(Reach<=.001f || Mathf.Abs(ReachSide)<.01f)return Vector3.zero;
            var target=transform.InverseTransformPoint(ReachTarget);
            var limb=first.Side*ReachSide>0?first:second;
            var reach=target-limb.ShoulderPosition;
            var horizontal=new Vector3(reach.x,0,reach.z);
            // Real near-side moving handle. Bring weight over the nearer sole
            // instead of stretching the humerus toward a distant target.
            var travel=transform.InverseTransformDirection(HandleVelocity);
            float push=Mathf.Clamp(Vector3.Dot(horizontal.normalized,travel),-1f,1f);
            float lever=Mathf.Clamp01(HandleEffort);
            // Effort is a dimension-based relative animation cue, not a claim
            // that these legacy kinematic doors have measured mass in kilograms.
            supportPitch+=Reach*(2.2f+3.1f*lever+1.6f*push);
            supportRoll-=Reach*ReachSide*(1.15f+1.85f*lever);
            return Vector3.ClampMagnitude(horizontal,.44f)*((.088f+.066f*lever)*Reach)
                +Vector3.ClampMagnitude(new Vector3(travel.x,0,travel.z),1)*(.012f*Reach)
                -Vector3.up*(Mathf.Clamp01(-reach.y)*.035f*Reach);
        }

        internal void ApplyCarHandle(Vector3 point,float side,float weight)
        {
            if(first==null || second==null)return;
            Limb limb=side*first.Side>0?first:second;
            Vector3 local=transform.InverseTransformPoint(point);
            limb.GripContact(local,weight);
            if(cast)cast.SetAnatomyGrip(limb.Side<0,AnatomyGrip.Door,weight);
            LastHandleError=limb.ContactError(local);
        }

        // Applied after the torso is seated, before wheel/pedal IK are solved.
        void ApplyDriverInertia(float seat)
        {
            float t=Ease((seat-.78f)/.22f);
            if(cast && t>0){
                cast.SetAnatomyGrip(true,AnatomyGrip.Wheel,t);
                if(PhonePose<.2f)cast.SetAnatomyGrip(false,AnatomyGrip.Wheel,t);
            }
            if(t<=0 || DriverLoad.sqrMagnitude<.00005f)return;
            float sag=DriverLoad.y,side=DriverLoad.x;
            chest.Mix(Quaternion.Euler(4-3.1f*sag,0,-3.6f*side),t*.85f);
            neck.Mix(Quaternion.Euler(11-2.0f*sag,0,-1.7f*side),t*.52f);
        }

        void FinishInteractionPose(bool seated)
        {
            if(!seated && VendingWeight>.001f){ApplyVendingPose();return;}
            if(!seated && cast && Reach>.001f)cast.SetAnatomyGrip(ReachSide<0,SlidingPalm?AnatomyGrip.Support:AnatomyGrip.Door,Reach);
            // The visual device becomes hidden near the pocket; the elbow
            // still completes its actual return to the ordinary FK arm.
            if(first==null || second==null || !Handset || PhonePose<=.001f)return;
            if(cast)cast.SetAnatomyGrip(false,AnatomyGrip.Phone,Ease(PhonePose));
            float ear=Ease(CallToEar)*Ease((PhonePose-.15f)/.20f);
            float tap=HandsetTap*(1-ear)*Ease((PhonePose-.35f)/.55f);
            float acquire=SmoothBand(.09f,.64f,PhonePose);
            Limb hand=first.Side>0?first:second;
            // Keep the receiver toward the ear and glass away from the cheek.
            // Both current models are rigid slab phones; neither has a flip hinge.
            // Tilt the mouthpiece ahead of the chin in its screen plane.
            // Keep the receiver's centre and screen normal at the ear; the
            // wrist then stays on the anatomically reachable front branch.
            Quaternion toward=Quaternion.Euler(4f,88f,-48f);
            neck.Mix(Quaternion.Euler(seated?9f:1f,5f,4f),ear*.64f);
            head.Mix(Quaternion.Euler(seated?1f:-1f,7f,6f),ear*.85f);
            // Use the rotated anatomical head frame. A handset pinned to an
            // unrotated actor-space ear would slide against the cheek as
            // the neck listens or the seated torso reacts to the vehicle.
            Vector3 earCentre=head.Offset(new Vector3(.105f,-.005f,.016f));
            hand.CallArc(this,earCentre,toward,ear,tap,acquire);
        }

        static float SmoothBand(float a,float b,float x)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,x));
        internal bool CanTraverseSupport(Vector3 rootPoint,Vector3 forward,Vector3 palm,Vector3 secondPalm,bool mantle,bool dual)
        {
            if(first==null || second==null || hips==null)return false;
            var inv=Quaternion.Inverse(Quaternion.LookRotation(forward,Vector3.up));
            bool jesse=cast && cast.IsJesse;
            var left=first.Side<0?first:second;var right=first.Side>0?first:second;
            return left.CanReachTraversalEnvelope(inv*(palm-rootPoint),hips.Rest,mantle,jesse) &&
                (!dual || right.CanReachTraversalEnvelope(inv*(secondPalm-rootPoint),hips.Rest,mantle,jesse));
        }
        internal void VaultPose(float p,Vector3 palm,Vector3 otherPalm,bool doubleSupport,Vector3 start,
            Vector3 finish,Vector3 lip,Vector3 forward,float obstacleDepth,bool mantle,float dt,bool window=false)
        {
            Drive(0,dt);
            if(first==null || second==null)return;
            var near=first.Side<0?first:second;var free=first.Side>0?first:second;
            float gather=SmoothBand(0,.17f,p)*(1-SmoothBand(.69f,.95f,p));
            float hand=SmoothBand(.07f,.22f,p)*(1-SmoothBand(mantle?.65f:.52f,mantle?.84f:.75f,p));
            bool brace=window || (mantle && doubleSupport);
            float rightContact=window?SmoothBand(.11f,.27f,p)*(1-SmoothBand(.46f,.65f,p)):
                brace?SmoothBand(.16f,.32f,p)*(1-SmoothBand(.57f,.78f,p)):0;
            float support=Mathf.Max(hand*.92f,SmoothBand(.09f,.27f,p)*(1-SmoothBand(mantle?.61f:.52f,mantle?.83f:.74f,p)));
            float absorb=SmoothBand(.69f,.87f,p)*(1-SmoothBand(.87f,1,p));
            var target=transform.InverseTransformPoint(palm);
            float effort=Mathf.Clamp01((palm.y-start.y-.28f)/.72f);
            var torso=hips.Rest;
            torso.z+=.105f*gather+(window?-.08f:.06f)*support;
            torso.x+=window?-.028f*support:mantle?-.018f*support:-.061f*support;
            torso.y-=.088f*gather+.085f*absorb;
            // Palm supports part of the actual body mass near the crest. In the
            // old path the rooted standing hips rose *above* the palm by >1m.
            float supported=Mathf.Clamp(target.y+(window?.29f:mantle?.40f:.34f),.19f,hips.Rest.y-.04f);
            torso.y=Mathf.Lerp(torso.y,supported,support);
            hips.Position=torso;
            float low=mantle?43:49, twist=mantle?7:22, bank=mantle?4:20;
            hips.Rotate(Quaternion.Euler(12*gather+12*support+14*absorb,-twist*support*.72f,-bank*support*.62f));
            spine.Rotate(Quaternion.Euler(20*gather+low*support*.56f+17*absorb,-twist*support*.8f,-bank*support*.80f));
            chest.Rotate(Quaternion.Euler(18*gather+low*support*.80f+21*absorb,-twist*support,-bank*support));
            neck.Rotate(Quaternion.Euler(12*gather+17*support,-twist*support*.35f,-bank*support*.5f));
            head.Rotate(Quaternion.Euler(5*gather+8*support,-twist*support*.18f,-bank*support*.26f));
            ApplyActionStudy(mantle?StudyAction.Mantle:StudyAction.Vault,p,.48f*gather);
            if(window)
            {
                // Lead with the head under the transom. Delay unfolding until the
                // rear knee clears the sill, even after the leading hand lets go.
                float tuck=SmoothBand(.015f,.19f,p)*(1-SmoothBand(.57f,.81f,p));
                hips.Mix(Quaternion.Euler(54,-10,-6),tuck);
                spine.Mix(Quaternion.Euler(74,-14,-9),tuck);
                chest.Mix(Quaternion.Euler(78,-12,-11),tuck);
                neck.Mix(Quaternion.Euler(58,-5,-5),tuck);
                head.Mix(Quaternion.Euler(32,-2,-3),tuck);
            }
            // Bring the shoulder girdle to the edge instead of stretching an
            // arm. The second hand is only used if a real coplanar surface exists.
            bool jesse=cast && cast.IsJesse;
            var fwd=transform.InverseTransformDirection(forward);
            var farTarget=transform.InverseTransformPoint(otherPalm);
            var initial=hips.Position;
            // Project the whole shoulder/torso chain into the actual intersecting
            // reach volumes, before either arm solves. A fixed per-frame 15cm
            // nudge left the C01 hands 17-34cm away from the real support.
            // Asymmetric one-palm vault and two-palm mantle share these physical
            // spherical constraints, not a fictional arm scale or target clamp.
            float blend=SmoothBand(.04f,.82f,hand),farBlend=SmoothBand(.04f,.82f,rightContact);
            for(int i=0;i<7;i++){
                var shift=near.SupportShift(target,fwd,jesse)*blend;
                if(farBlend>.001f)shift+=free.SupportShift(farTarget,fwd,jesse)*farBlend;
                if(blend+farBlend>1)shift/=blend+farBlend;
                if(shift.sqrMagnitude<.00000005f)break;
                var displaced=initial+Vector3.ClampMagnitude(hips.Position+shift-initial,.49f);
                // Keep the pelvis above the obstacle's real top during actual
                // transfer; the spine reaches instead of burying the pelvis.
                float over=Vector3.Dot(transform.TransformPoint(displaced)-lip,forward);
                float clear=mantle?Mathf.Lerp(.12f,.25f,SmoothBand(-.17f,.11f,over)):
                    Mathf.Lerp(.12f,.21f,SmoothBand(-.17f,.06f,over)*(1-SmoothBand(obstacleDepth-.04f,obstacleDepth+.16f,over)));
                displaced.y=Mathf.Max(displaced.y,target.y+clear*Mathf.Max(blend,farBlend));
                hips.Position=displaced;
            }
            TraversalPalmLoad=hand;TraversalPalmError=near.PalmDown(target,fwd,hand,jesse,this,lip,forward,obstacleDepth,mantle);
            TraversalSecondPalmLoad=TraversalSecondPalmError=0;
            free.CounterVaultArm(gather,1-effort);
            if(brace){
                TraversalSecondPalmLoad=rightContact;
                TraversalSecondPalmError=free.PalmDown(farTarget,fwd,rightContact,jesse,this,lip,forward,obstacleDepth,mantle);
                if(cast)cast.SetAnatomyGrip(false,AnatomyGrip.Support,rightContact);
            }
            if(cast)cast.SetAnatomyGrip(true,AnatomyGrip.Support,hand);
            near.TraverseShoe(this,p,start,finish,lip,forward,obstacleDepth,mantle,false,window);
            free.TraverseShoe(this,p,start,finish,lip,forward,obstacleDepth,mantle,true,window);
        }
    }
}
