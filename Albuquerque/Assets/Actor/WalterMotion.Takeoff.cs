using UnityEngine;

namespace ABQ {
    public sealed partial class WalterMotion {
        // This cache is separate from FootSupport. At a real takeoff the
        // terrain adapter MUST forget its mounts immediately; the visual
        // body does not thereby forget the last rendered anatomical pose.
        struct LaunchLegPose {
            internal Quaternion Upper,Lower,Shoe;
            internal static LaunchLegPose Offset(LaunchLegPose prior,LaunchLegPose current,Quaternion rebase)
                =>new LaunchLegPose {
                    Upper=rebase*prior.Upper*Quaternion.Inverse(current.Upper),
                    Lower=rebase*prior.Lower*Quaternion.Inverse(current.Lower),
                    Shoe=rebase*prior.Shoe*Quaternion.Inverse(current.Shoe)
                };
        }
        sealed partial class Limb {
            internal LaunchLegPose LaunchPose=>new LaunchLegPose {Upper=thigh.Delta,Lower=shin.Delta,Shoe=foot.Delta};
            internal void CarryLaunch(LaunchLegPose offset,float weight){
                // Only free flight FK has this local residual. It neither
                // requests an IK world target nor overrides an actual plant.
                thigh.Rotate(Quaternion.Slerp(Quaternion.identity,offset.Upper,weight)*thigh.Delta);
                shin.Rotate(Quaternion.Slerp(Quaternion.identity,offset.Lower,weight)*shin.Delta);
                foot.Rotate(Quaternion.Slerp(Quaternion.identity,offset.Shoe,weight)*foot.Delta);
            }
        }
        int lastLaunchGround=-3,takeoffFrame=-3,takeoffEvaluated=-3;
        bool groundLaunchJesse;
        Quaternion groundOrientation,groundHipsRotation,takeoffHipsRotation;
        Vector3 groundLaunchPosition,groundHips,takeoffHips;
        LaunchLegPose groundFirst,groundSecond,takeoffFirst,takeoffSecond;
        float takeoffAge;

        void CompleteBallisticLaunch(float dt){
            int frame=Time.frameCount;
            if(!samplingGround || Climb>=0 || Swim>.001f || dt<=0){
                lastLaunchGround=takeoffFrame=-3;return;
            }
            if(Air<0){
                takeoffFrame=-3;
                if(FootSupport.Active){
                    lastLaunchGround=frame;
                    groundLaunchJesse=cast && cast.IsJesse;
                    groundLaunchPosition=transform.position;
                    groundOrientation=poseRotation;
                    groundHips=hips.Position;groundHipsRotation=hips.Delta;
                    groundFirst=first.LaunchPose;groundSecond=second.LaunchPose;
                }else lastLaunchGround=-3;
                return;
            }
            if(takeoffFrame<0 && lastLaunchGround==frame-1 &&
               groundLaunchJesse==(cast && cast.IsJesse) &&
               (transform.position-groundLaunchPosition).sqrMagnitude<.55f*.55f){
                // Rebase the previous anatomical pose into the current
                // controller orientation but not its world translation.
                // The ballistic capsule is already moving upward; never
                // keep a foot anchored below it or modify its velocity.
                var rebase=Quaternion.Inverse(poseRotation)*groundOrientation;
                takeoffHips=rebase*groundHips-hips.Position;
                takeoffHipsRotation=rebase*groundHipsRotation*Quaternion.Inverse(hips.Delta);
                takeoffFirst=LaunchLegPose.Offset(groundFirst,first.LaunchPose,rebase);
                takeoffSecond=LaunchLegPose.Offset(groundSecond,second.LaunchPose,rebase);
                takeoffAge=0;takeoffFrame=takeoffEvaluated=frame;
                lastLaunchGround=-3;
            }else if(takeoffFrame>=0 && takeoffEvaluated!=frame){
                takeoffAge+=dt;takeoffEvaluated=frame;
            }
            if(takeoffFrame<0)return;
            float w=GaitContactMath.TakeoffCarry(takeoffAge);
            if(w<=.0001f)return;
            hips.Position+=takeoffHips*w;
            hips.Rotate(Quaternion.Slerp(Quaternion.identity,takeoffHipsRotation,w)*hips.Delta);
            first.CarryLaunch(takeoffFirst,w);second.CarryLaunch(takeoffSecond,w);
        }
    }
}
