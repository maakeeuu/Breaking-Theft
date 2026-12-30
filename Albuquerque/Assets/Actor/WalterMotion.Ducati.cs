using UnityEngine;

namespace ABQ
{
    public sealed partial class WalterMotion
    {
        // This is a separate sports-bike posture on the native common rig. The
        // imported vehicle owns its root, steering, seat and controls; no bone
        // length, skin, collider, vehicle dynamics or other character pose changes.
        readonly RaycastHit[] ducatiFootingHits=new RaycastHit[12];
        Ducati848Vehicle ducatiPoseBike;
        Transform ducatiPillion;
        int ducatiPoseFrame=-2;
        float ducatiFootingBlend=1f,ducatiTuck;
        struct DucatiSupport
        {
            internal bool Valid;
            internal Vector3 Point;
            internal Quaternion Shoe;
        }

        DucatiSupport DucatiGroundShoe(Ducati848Vehicle bike,int side)
        {
            var forward=bike.FlatForward;
            var right=Vector3.Cross(Vector3.up,forward);
            // A sportbike rider cannot reach flat-footed with an 830 mm saddle
            // and the surveyed 810 mm anatomical leg. One foot uses its
            // forefoot, close to the bike, while the other remains on its peg.
            var p=bike.SeatPoint+right*(side*.375f)+forward*.105f;
            p.y=bike.transform.position.y+.49f;
            int n=Physics.RaycastNonAlloc(p,Vector3.down,ducatiFootingHits,1.18f,
                (1<<0)|(1<<9),QueryTriggerInteraction.Ignore);
            float best=float.PositiveInfinity;RaycastHit hit=default;
            for(int i=0;i<n;i++)
            {
                var h=ducatiFootingHits[i];
                if(!h.collider||h.collider.transform.IsChildOf(bike.transform)||
                    h.collider.transform.IsChildOf(transform)||h.normal.y<.72f||h.distance>=best)continue;
                hit=h;best=h.distance;
            }
            if(!hit.collider)return default;
            var direction=Vector3.ProjectOnPlane(forward,hit.normal).normalized;
            var shoe=Quaternion.LookRotation(direction,hit.normal)*Quaternion.Euler(25f,side*4f,0f);
            return new DucatiSupport{Valid=true,Point=transform.InverseTransformPoint(hit.point+hit.normal*.0025f),
                Shoe=Quaternion.Inverse(transform.rotation)*shoe};
        }

        internal void LiftDucati(Ducati848Vehicle bike,float phase,int side,float dt)
        {
            float grip=SmoothBand(.09f,.30f,phase)*(1-SmoothBand(.78f,1,phase));
            Crouch=.93f*SmoothBand(.03f,.30f,phase)*(1-SmoothBand(.33f,.92f,phase));
            Drive(0,dt);
            if(hips==null || grip<=0)return;
            poseRotation=transform.rotation;
            float bend=grip*(14f+23f*Crouch);
            spine.Mix(Quaternion.Euler(bend*.72f,0,0),grip);
            chest.Mix(Quaternion.Euler(bend,0,0),grip);
            head.Mix(Quaternion.Euler(18f,0,0),grip);
            var gripL=bike.HandPoint(false);var gripR=bike.HandPoint(true);
            var hand=gripL.y>gripR.y?gripL:gripR;
            var seat=bike.SeatPoint-bike.transform.forward*.23f+bike.transform.up*.09f;
            first.LiftGrip(transform.InverseTransformPoint(first.Side*side>0?hand:seat),grip);
            second.LiftGrip(transform.InverseTransformPoint(second.Side*side>0?hand:seat),grip);
        }

        internal void DucatiRider(Ducati848Vehicle bike,float weight,int mountSide,Vector3 planted,float dt)
        {
            // At a crash retain the *last displayed riding pose*. The existing
            // ragdoll snapshots that geometry before the car/bike owner releases
            // it. Re-solving off a fallen chassis throws its joints underneath
            // the fairing or into the road at the instant of the impact.
            if(!bike||bike.Fallen){ducatiPoseFrame=-2;return;}
            weight=Mathf.Clamp01(weight);
            holdWheel=0;Drive(0,dt);
            if(hips==null||weight<.0001f)return;
            poseRotation=transform.rotation;
            bool jesse=cast&&cast.IsJesse;

            float speed=bike.PlanarSpeed;
            float posture=bike.Mounted?bike.RiderPitch:0;
            float back=Mathf.Max(0,-posture);
            float forward=Mathf.Max(0,posture);
            float wantTuck=bike.Mounted?Mathf.Lerp(.54f*SmoothBand(1.3f,20f,speed),1,forward)*(1-back):0f;
            // Do not raycast at speed. The support foot moves onto its peg
            // through a short raised transition, not an instant toggle.
            var support=weight<.995f||speed<1.85f||ducatiFootingBlend>.015f?
                DucatiGroundShoe(bike,mountSide):default;
            float wantGround=support.Valid?(bike.Mounted?1f-SmoothBand(.30f,1.55f,speed):1f):0f;
            bool consecutive=ducatiPoseBike==bike && ducatiPoseFrame==Time.frameCount-1;
            if(ducatiPoseBike!=bike||!ducatiPillion)ducatiPillion=bike.FindNode("PassengerSeat");
            ducatiPoseBike=bike;ducatiPoseFrame=Time.frameCount;
            if(!consecutive){ducatiFootingBlend=wantGround;ducatiTuck=wantTuck;}
            else
            {
                ducatiFootingBlend=Mathf.MoveTowards(ducatiFootingBlend,wantGround,Mathf.Min(.05f,dt)*4.7f);
                ducatiTuck=Mathf.MoveTowards(ducatiTuck,wantTuck,Mathf.Min(.05f,dt)*2.1f);
            }
            // Never fabricate a ground contact when there's no surface.
            float onGround=support.Valid?ducatiFootingBlend:0f;
            var leftStand=first.DucatiAnkle;
            var rightStand=second.DucatiAnkle;
            float seatBlend=SmoothBand(.04f,.985f,weight);
            float bodyBlend=SmoothBand(.04f,.97f,weight);
            float sitHeight=(jesse?.104f:.111f)-.032f*onGround;
            float seatFore=.038f+.020f*ducatiTuck-.018f*back;
            float corner=bike.InFlight?0:Mathf.Clamp(bike.Lean/34f,-1,1)*SmoothBand(3,10,speed);
            float seatSide=mountSide*.060f*onGround-.024f*corner;
            var seatWorld=bike.SeatPoint+bike.transform.up*sitHeight+
                bike.transform.forward*seatFore+bike.transform.right*seatSide;
            // A small rise during the sideways transfer lets the free knee and
            // ankle clear the higher pillion. The fully seated pelvis stays low.
            seatWorld+=bike.transform.up*(.060f*Mathf.Sin(Mathf.PI*weight));
            var seat=transform.InverseTransformPoint(seatWorld);
            hips.Position=Vector3.Lerp(hips.Position,seat,seatBlend);

            float hipPitch=Mathf.Lerp(18f,24f,ducatiTuck)-4f*back;
            float backPitch=Mathf.Lerp(jesse?47f:48f,jesse?55f:57f,ducatiTuck)-9f*back+6f*forward;
            float chestPitch=backPitch+1.5f;
            // Walter's surveyed lower throat is skinned entirely to WW_Neck
            // while his collar follows the chest. Native mesh occlusion study:
            // a 22-degree gap exposes ~900 previously hidden skin vertices; at
            // equal chest/neck deltas that extra patch vanishes. Keep the
            // existing absolute head pitch so visual gaze and shoulder/rider
            // reach are unchanged. This fitting applies only on the Ducati.
            float neckPitch=chestPitch-22f;
            float headPitch=chestPitch-44f+Mathf.Clamp(bike.transform.forward.y*34,-14,22)-7f*forward;
            float transferBend=mountSide*5f*Mathf.Sin(Mathf.PI*weight);
            float leanComp=corner*5f;
            hips.Mix(Quaternion.Euler(hipPitch,0,-transferBend*.55f),bodyBlend);
            spine.Mix(Quaternion.Euler(backPitch,0,-transferBend*.75f+leanComp*.35f),bodyBlend);
            var chestPose=Quaternion.Euler(chestPitch,bike.WheelSteer*.10f,-transferBend+leanComp*.65f);
            chest.Mix(chestPose,bodyBlend);
            neck.Mix(jesse?Quaternion.Euler(neckPitch,bike.WheelSteer*.17f,leanComp):chestPose,bodyBlend);
            head.Mix(Quaternion.Euler(headPitch,bike.WheelSteer*.30f,Mathf.Clamp(-bike.Lean*.26f,-10f,10f)),bodyBlend);

            var flat=bike.FlatForward;
            var sideVector=Vector3.Cross(Vector3.up,flat);
            var bikeRelative=Quaternion.Inverse(transform.rotation)*bike.transform.rotation;
            var gripForward=transform.InverseTransformDirection(bike.GripForward);
            var gripUp=transform.InverseTransformDirection(bike.transform.up);
            var passenger=ducatiPillion;
            var rear=passenger?passenger.position:bike.SeatPoint-bike.transform.forward*.385f+bike.transform.up*.186f;
            // World targets follow the exact imported tail anchor and its lean.
            // Midpoint is 170 mm above the higher pillion, behind the driver.
            var arcBase=rear+bike.transform.up*.170f+bike.transform.forward*.030f;
            var aboveNear=transform.InverseTransformPoint(arcBase+bike.transform.right*(mountSide*.325f));
            var aboveFar=transform.InverseTransformPoint(arcBase-bike.transform.right*(mountSide*.325f));
            // Safe landing is from the actual capsule footing in Walk, feet
            // arranged around that root rather than both leaving from one point.
            Vector3 Outside(float side)=>transform.InverseTransformPoint(planted+
                sideVector*(side*.138f)+Vector3.up*.0785f+flat*.012f);
            var outsideShoe=Quaternion.Inverse(transform.rotation)*Quaternion.LookRotation(flat,Vector3.up);
            float h1=first.DucatiHands(transform.InverseTransformPoint(bike.HandPoint(first.Side>0)),gripForward,gripUp,weight,mountSide,jesse);
            float h2=second.DucatiHands(transform.InverseTransformPoint(bike.HandPoint(second.Side>0)),gripForward,gripUp,weight,mountSide,jesse);
            float f1=first.DucatiFeet(transform.InverseTransformPoint(bike.FootPoint(first.Side>0)),bikeRelative,support,
                Outside(first.Side),outsideShoe,aboveNear,aboveFar,leftStand,weight,mountSide,onGround);
            float f2=second.DucatiFeet(transform.InverseTransformPoint(bike.FootPoint(second.Side>0)),bikeRelative,support,
                Outside(second.Side),outsideShoe,aboveNear,aboveFar,rightStand,weight,mountSide,onGround);
            bike.HandError=Mathf.Max(h1,h2);bike.FootError=Mathf.Max(f1,f2);
            if(cast){
                cast.SetAnatomyGrip(true,AnatomyGrip.Wheel,SmoothBand(.10f,mountSide<0?.55f:.72f,weight));
                cast.SetAnatomyGrip(false,AnatomyGrip.Wheel,SmoothBand(.10f,mountSide>0?.55f:.72f,weight));
            }
        }

        sealed partial class Limb
        {
            // Native outsole survey: 99.5 mm neutral heel, 82.4 mm
            // at the forward welt. The peg bears the ball, not the ankle
            // centre and not an arbitrary horizontal ankle offset.
            static readonly Vector3 DucatiBall=new(0,-.0917f,.108f);
            static readonly Vector3 DucatiToe=new(0,-.0824f,.199f);
            internal Vector3 DucatiAnkle=>foot.Position;

            internal void LiftGrip(Vector3 point,float weight)=>ReachPalm(point,point-arm.Position,weight);

            internal float DucatiHands(Vector3 handle,Vector3 forward,Vector3 up,float weight,int mountSide,bool jesse)
            {
                var angle=PalmOrientation(forward,jesse);
                Vector3 pad=PalmCentre(jesse),contact=handle+up*.018f;
                Vector3 wrist=contact-angle*pad;
                bool near=Side*mountSide>0;
                float w=near?SmoothBand(.10f,.49f,weight):SmoothBand(.22f,.70f,weight);
                // Bend elbows naturally down and back under the shoulders. The
                // flatter sportbike bars should not pose two fully straight arms.
                Solve(arm,elbow,bicep,forearm,armLength,forearmLength,wrist,
                    new Vector3(Side*.46f,-.79f,-.52f),w);
                hand.Mix(angle,w);
                return w>.99f?Vector3.Distance(hand.Offset(pad),contact):0;
            }

            internal float DucatiFeet(Vector3 peg,Quaternion bike, DucatiSupport support,Vector3 outside,
                Quaternion outsideShoe,Vector3 aboveNear,Vector3 aboveFar,Vector3 standing,
                float weight,int mountSide,float groundBlend)
            {
                bool near=Side*mountSide>0;
                var pegShoe=bike*Quaternion.Euler(10f,Side*7f,0f);
                var pegAnkle=peg-pegShoe*DucatiBall;
                var shoe=pegShoe;
                var target=pegAnkle;
                float supportLift=0;
                if(near&&support.Valid)
                {
                    var groundAnkle=support.Point-support.Shoe*DucatiToe;
                    target=Vector3.Lerp(pegAnkle,groundAnkle,groundBlend);
                    // The near foot clears the fairing before/after each traffic
                    // stop. A single physical support point never flickers.
                    supportLift=.083f*Mathf.Sin(Mathf.PI*groundBlend);
                    target+=Vector3.up*supportLift;
                    shoe=Quaternion.Slerp(pegShoe,support.Shoe,groundBlend);
                }
                if(weight<.999f)
                {
                    if(near)
                    {
                        float step=SmoothBand(.28f,.79f,weight);
                        target=Vector3.Lerp(outside,target,step)+Vector3.up*(.115f*Mathf.Sin(Mathf.PI*step));
                        shoe=Quaternion.Slerp(outsideShoe,shoe,step);
                    }
                    else
                    {
                        // Free leg first lifts beside the motorcycle, passes above
                        // the pillion, then settles onto its far footrest. Reverse
                        // this same collision-safe arc for an ordinary dismount.
                        float cross=SmoothBand(.10f,.86f,weight);
                        if(cross<.34f)
                        {
                            float t=SmoothBand(0,.34f,cross);
                            target=Vector3.Lerp(outside,aboveNear,t);
                            shoe=Quaternion.Slerp(outsideShoe,bike*Quaternion.Euler(18f,-mountSide*10f,0),t);
                        }
                        else if(cross<.67f)
                        {
                            float t=SmoothBand(.34f,.67f,cross);
                            target=Vector3.Lerp(aboveNear,aboveFar,t);
                            shoe=bike*Quaternion.Euler(18f,Mathf.Lerp(-mountSide*10f,Side*8f,t),0);
                        }
                        else
                        {
                            float t=SmoothBand(.67f,1,cross);
                            target=Vector3.Lerp(aboveFar,pegAnkle,t);
                            shoe=Quaternion.Slerp(bike*Quaternion.Euler(18f,Side*8f,0),pegShoe,t);
                        }
                    }
                }
                float acquire=SmoothBand(.015f,.22f,weight);
                // Keep the anatomical knee pointed forward and slightly away
                // from the tank; preserve exact limb lengths and native flexion.
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,Vector3.Lerp(standing,target,acquire),
                    new Vector3(Side*.72f,.06f,1f),1f);
                foot.Mix(shoe,acquire);
                if(weight<.995f)return 0;
                if(near&&support.Valid&&groundBlend>.999f)return Vector3.Distance(foot.Offset(DucatiToe),support.Point);
                if(!near||groundBlend<.001f)return Vector3.Distance(foot.Offset(DucatiBall),peg);
                // Mid-transition contact is intentionally airborne. Measure
                // solved ankle error instead of pretending it is on either prop.
                return Vector3.Distance(foot.Position,target);
            }
        }
    }
}
