using UnityEngine;

namespace ABQ
{
    // Dedicated drink grip uses the same measured two-bone lengths and
    // character-specific palm pad as the existing interaction solver.
    public sealed partial class WalterMotion
    {
        Transform vendingProp;
        Vector3 vendingCentre;
        Quaternion vendingRotation=Quaternion.identity;
        float vendingDrink;
        bool vendingFollow,vendingPaper;
        internal float VendingWeight {get;private set;}
        internal float VendingPalmError {get;private set;}
        internal float VendingLipError {get;private set;}
        internal void SetVendingPose(Transform prop,Vector3 centre,Quaternion orientation,float weight,bool follow,bool paper,float sip)
        {
            vendingProp=prop;vendingCentre=centre;vendingRotation=orientation;VendingWeight=weight;
            vendingFollow=follow;vendingPaper=paper;vendingDrink=sip;
        }
        internal void ClearVendingPose()
        {
            VendingWeight=vendingDrink=VendingPalmError=VendingLipError=0;
            vendingProp=null;vendingFollow=vendingPaper=false;
        }
        sealed partial class Limb
        {
            internal Vector3 VendingGrip(Vector3 centre,Quaternion orientation,float weight,bool paper,bool jesse,out float error)
            {
                var restNormal=jesse?new Vector3(-Side*.9942f,-.0729f,-.0790f):new Vector3(-.9964f,.0843f,.0059f);
                var restFinger=Vector3.ProjectOnPlane(new Vector3(.002f,-.084f,.012f),restNormal).normalized;
                // Palm approaches the right side of the cylindrical container;
                // fingers curve toward its front. Upright can stays vertical
                // until the drinking arc intentionally tilts it.
                var normal=orientation*Vector3.left;
                var fingers=orientation*Vector3.forward;
                var rotation=Quaternion.LookRotation(fingers,normal)*
                             Quaternion.Inverse(Quaternion.LookRotation(restFinger,restNormal));
                var radial=orientation*Vector3.right*(paper?.020f:.0325f);
                var palm=centre+radial;
                var pad=PalmCentre(jesse);
                var wrist=palm-rotation*pad;
                Solve(arm,elbow,bicep,forearm,armLength,forearmLength,wrist,
                    new Vector3(.72f,-.42f,-.80f),weight);
                hand.Mix(rotation,weight);
                var actual=hand.Offset(pad);
                error=Vector3.Distance(actual,palm);
                return actual-radial;
            }
        }
        void ApplyVendingPose()
        {
            if(first==null||second==null||VendingWeight<=0)return;
            var arm=first.Side>0?first:second;
            bool jesse=cast&&cast.IsJesse;
            var goal=vendingCentre;var rotation=vendingRotation;
            Vector3 lip=default;
            if(vendingDrink>.001f)
            {
                neck.Mix(Quaternion.Euler(-5f,0,0),vendingDrink*.52f);
                head.Mix(Quaternion.Euler(-9f,0,0),vendingDrink*.62f);
                lip=head.Offset(new Vector3(.015f,-.066f,.108f));
                // Top of the real can meets the mouth, not its centre.
                var drinkCentre=lip-rotation*Vector3.up*.061f;
                goal=Vector3.Lerp(goal,drinkCentre,vendingDrink);
            }
            var actual=arm.VendingGrip(goal,rotation,VendingWeight,vendingPaper,jesse,out float error);
            VendingPalmError=error;
            if(cast)cast.SetAnatomyGrip(false,vendingPaper?AnatomyGrip.Phone:AnatomyGrip.Door,VendingWeight);
            if(vendingFollow&&vendingProp)
            {
                vendingProp.SetPositionAndRotation(transform.TransformPoint(actual),transform.rotation*rotation);
                VendingLipError=vendingDrink>.95f?Vector3.Distance(actual+rotation*Vector3.up*.061f,lip):0;
            }
        }
    }
}