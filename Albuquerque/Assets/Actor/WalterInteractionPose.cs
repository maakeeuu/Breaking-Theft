using UnityEngine;

namespace ABQ
{
    // Procedural contact layer for the WW skeleton; both playable skins share
    // this bind frame. No external clips. CharacterController remains sole root owner.
    public sealed partial class WalterMotion
    {
        internal Vector2 DriverLoad;
        internal float CallToEar, HandsetTap;
        internal float LastHandleError { get; private set; }

        sealed partial class Limb
        {
            internal void GripContact(Vector3 point,float weight)
            {
                Vector3 toward=(point-arm.Position).normalized;
                ReachPalm(point,toward,weight);
            }
            internal float ContactError(Vector3 point)
                => Vector3.Distance(hand.Position+(point-arm.Position).normalized*.078f,point);
            internal void DeviceContact(WalterMotion actor,Vector3 centre,Quaternion orientation)
            {
                var joint=centre+orientation*Wrist;
                Solve(arm,elbow,bicep,forearm,armLength,forearmLength,joint,
                    new Vector3(Side*.57f,-.79f,-.43f),1);
                hand.Rotate(orientation*Grip);
                actor.Handset.SetLocalPositionAndRotation(hand.Position-orientation*Wrist,orientation);
            }
            internal void OverRail(float tuck,float ahead)
            {
                Vector3 target=foot.Rest+new Vector3(Side*.029f*tuck,.24f*tuck,(Side>0?.16f:-.09f)*ahead);
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,target,
                    new Vector3(Side*.2f,.12f,1),tuck);
                foot.Mix(Quaternion.Euler(-14*tuck,0,Side*3*tuck),tuck);
            }
        }

        internal void ApplyCarHandle(Vector3 point,float side,float weight)
        {
            if(first==null || second==null)return;
            Limb limb=side*first.Side>0?first:second;
            Vector3 local=transform.InverseTransformPoint(point);
            limb.GripContact(local,weight);
            LastHandleError=limb.ContactError(local);
        }

        // Applied after the torso is seated, before wheel/pedal IK are solved.
        void ApplyDriverInertia(float seat)
        {
            float t=Ease((seat-.78f)/.22f);
            if(t<=0 || DriverLoad.sqrMagnitude<.00005f)return;
            float sag=DriverLoad.y,side=DriverLoad.x;
            chest.Mix(Quaternion.Euler(4-3.1f*sag,0,-3.6f*side),t*.85f);
            neck.Mix(Quaternion.Euler(11-2.0f*sag,0,-1.7f*side),t*.52f);
        }

        void FinishInteractionPose(bool seated)
        {
            if(first==null || second==null || !Handset || !Handset.gameObject.activeSelf || PhonePose<=.2f)return;
            float ear=Ease(CallToEar)*Ease((PhonePose-.24f)/.62f);
            float tap=HandsetTap*(1-ear)*Ease((PhonePose-.35f)/.55f);
            if(ear+tap<=.0001f)return;
            Limb hand=first.Side>0?first:second;
            var old=Handset.localRotation;
            // Keep the receiver toward the ear and glass away from the cheek.
            // Both current models are rigid slab phones; neither has a flip hinge.
            Quaternion toward=Quaternion.Euler(-6f,88f,-9f);
            Quaternion angle=Quaternion.Slerp(old*Quaternion.Euler(-2.6f*tap,0,0),toward,ear);
            neck.Mix(Quaternion.Euler(seated?9f:1f,5f,4f),ear*.64f);
            head.Mix(Quaternion.Euler(seated?1f:-1f,7f,6f),ear*.85f);
            Vector3 earCentre=head.Position+new Vector3(.105f,-.005f,.016f);
            var centre=Vector3.Lerp(Handset.localPosition+Vector3.down*(tap*.002f),earCentre,ear);
            // Small outside arc, not a straight line through the face or wheel.
            centre+=Vector3.right*(.05f*Mathf.Sin(ear*Mathf.PI));
            hand.DeviceContact(this,centre,angle);
        }

        internal void VaultPose(float progress,Vector3 palm,Vector3 right,float dt)
        {
            Drive(0,dt);
            if(first==null || second==null)return;
            float plant=Ease(progress/.23f)*(1-Ease((progress-.45f)/.24f));
            float tuck=Mathf.Sin(progress*Mathf.PI);
            spine.Mix(Quaternion.Euler(20,0,-4),tuck);
            chest.Mix(Quaternion.Euler(24,0,-6),tuck);
            var leading=first.Side<0?first:second;
            leading.GripContact(transform.InverseTransformPoint(palm),plant);
            first.OverRail(tuck,plant);
            second.OverRail(tuck,plant);
        }
    }
}
