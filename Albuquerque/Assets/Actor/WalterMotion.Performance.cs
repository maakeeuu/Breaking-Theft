// Authored procedural acting samples. The motor owns pose order; no Update/LateUpdate or root writes.
using UnityEngine;
namespace ABQ
{
    public sealed partial class WalterMotion
    {
        internal struct ActingPose
        {
            internal float Breath, Settle, SpinePitch, ChestPitch, ChestRoll, HeadPitch, HeadYaw;
            internal float Listener, LeftArm, RightArm, Fatigue, EyeDirection, LidClosure;
        }

        // Two independent streams: switching character must not transfer breath debt or behavior clock.
        sealed class ActingClock
        {
            internal uint seed;
            internal float lung, fatigue, lookDue, headDelay, target, eye, headYaw;
            internal float blinkDue, blinkTime=-1f, postureDue, rest, restTarget;
            internal float accentTime=-1f, accentDue, attention, cloth, clothVelocity;
            internal bool gathered;
            internal ActingClock(uint seed, float look, float blink, float shift)
            { this.seed=seed;lookDue=look;blinkDue=blink;postureDue=shift;accentDue=5f;lung=.38f; }
            internal float Between(float a,float b)
            {
                seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
                return a+(b-a)*((seed>>8)*(1f/16777216f));
            }
        }
        readonly ActingClock walterClock=new ActingClock(0x71d53u,2.1f,3.8f,5.6f);
        readonly ActingClock jesseClock=new ActingClock(0x231d7u,1.15f,2.4f,3.2f);
        Walk performanceWalk;
        bool performanceBound;
        internal ActingPose LastActing { get; private set; }

        static float Follow(float a,float b,float frequency,float dt) =>
            Mathf.Lerp(a,b,1f-Mathf.Exp(-frequency*dt));
        static float Beat(float t,float attack,float hold,float release)
        {
            if(t<0f || t>=attack+hold+release)return 0;
            return t<attack ? Mathf.SmoothStep(0f,1f,t/attack) :
                Mathf.SmoothStep(1f,0f,(t-attack-hold)/release);
        }
        ActingPose SamplePerformance(float dt,float speed,float injury,float angular)
        {
            if(!performanceBound){performanceWalk=GetComponent<Walk>();performanceBound=true;}
            bool jesse=cast && cast.IsJesse;
            var clock=jesse?jesseClock:walterClock;
            var phone=performanceWalk && performanceWalk.menu ? performanceWalk.menu.Phone?.Comms : null;
            bool talking=phone!=null && phone.State==Mobile.Line.Talking;
            float phoneWeight=Mathf.Clamp01(PhonePose);
            float fast=Mathf.InverseLerp(2.15f,5.1f,speed);
            float burden=Mathf.Clamp01(Mathf.Max(fast,Mathf.Max(.63f*injury,.75f*Stroke*Swim)));
            clock.fatigue=Follow(clock.fatigue,burden,burden>clock.fatigue?.17f:.064f,dt);
            float hz=Mathf.Lerp(jesse?.253f:.213f,jesse?.535f:.57f,clock.fatigue);
            clock.lung=Mathf.Repeat(clock.lung+hz*dt,1f);
            // Short inhalation, longer tapering exhale, not two halves of a mechanical sine.
            float lung=clock.lung<.38f ? Mathf.SmoothStep(0,1,clock.lung/.38f) :
                Mathf.SmoothStep(1,0,(clock.lung-.38f)/.62f);
            float breath=(2f*lung-1f)*(1f+clock.fatigue*.95f+.22f*injury);
            float alert=Mathf.Clamp01(Mathf.Abs(angular)*.7f+injury*.58f+phoneWeight*.86f+AimWeight);
            clock.attention=Follow(clock.attention,alert,5.2f,dt);
            bool taskLock=Air>=0f || Climb>=0f || Swim>.03f || holdWheel>.01f ||
                HandlingKeys || (Revolver && Revolver.gameObject.activeSelf);
            float idle=(1f-Mathf.InverseLerp(.08f,.97f,speed))*(1f-Mathf.Clamp01(Crouch+Sneak+Mathf.Abs(Bump)+Land));
            if(taskLock)idle=0f;
            clock.postureDue-=dt;
            if(clock.postureDue<=0)
            {
                clock.postureDue=jesse?clock.Between(2.8f,6.6f):clock.Between(5.2f,10f);
                clock.restTarget=clock.restTarget>.03f?clock.Between(-.95f,-.2f):clock.Between(.2f,.95f);
            }
            clock.rest=Follow(clock.rest,clock.restTarget,jesse?1.05f:.70f,dt);
            clock.lookDue-=dt;
            if(clock.lookDue<=0)
            {
                clock.target=Mathf.Abs(clock.target)>.4f?clock.Between(-.18f,.18f):clock.Between(-.88f,.88f);
                clock.lookDue=jesse?clock.Between(1.1f,3.2f):clock.Between(2.3f,5.5f);
                clock.headDelay=clock.Between(.105f,.205f);
            }
            float wanted=Mathf.Lerp(clock.target*(taskLock?.16f:1f)+angular*.3f,jesse?-.28f:-.17f,phoneWeight);
            // Use an actual world-space focus when hands reach into the scene. The clock
            // still leads the head; an object behind the shoulder must not twist the neck.
            float reaching=KeyReach>0?KeyReach:Reach;
            if(reaching>.025f){
                Vector3 point=transform.InverseTransformPoint(KeyReach>0?KeyTarget:ReachTarget);
                if(point.z>-.03f && point.sqrMagnitude<7f){
                    float bearing=Mathf.Atan2(point.x,Mathf.Max(.12f,point.z))*Mathf.Rad2Deg;
                    wanted=Mathf.Lerp(wanted,Mathf.Clamp(bearing/22f,-.92f,.92f),Mathf.Clamp01(reaching));
                }
            }
            wanted=Mathf.Clamp(wanted,-.95f,.95f);
            clock.eye=Mathf.MoveTowards(clock.eye,wanted,dt*(jesse?8.8f:7.8f));
            if(clock.headDelay>0f)clock.headDelay-=dt;
            else clock.headYaw=Follow(clock.headYaw,wanted*(jesse?10.5f:7.4f),jesse?3.5f:2.6f,dt);
            clock.blinkDue-=dt;
            if(clock.blinkTime<0 && clock.blinkDue<=0)
            {
                clock.blinkTime=0;
                clock.blinkDue=(jesse?clock.Between(2.7f,6.1f):clock.Between(3.2f,6.7f))*(1f+.24f*clock.attention);
            }
            float closure=0;
            if(clock.blinkTime>=0){
                closure=Beat(clock.blinkTime,.077f,.033f,.135f);
                clock.blinkTime+=dt;if(clock.blinkTime>.245f)clock.blinkTime=-1;
            }
            // One restrained left-hand indication when a real call connects; later accents are spaced,
            // not repeated on every line. No fabricated phonemes for this text-only phone channel.
            if(talking && !clock.gathered) {clock.accentTime=0;clock.accentDue=clock.Between(5.5f,9f);}
            clock.gathered=talking;
            if(talking && (clock.accentDue-=dt)<=0){clock.accentTime=0;clock.accentDue=clock.Between(6.6f,11.8f);}
            float accent=talking?Beat(clock.accentTime,.34f,.16f,.67f):0f;
            if(clock.accentTime>=0f){clock.accentTime+=dt;if(clock.accentTime>1.17f)clock.accentTime=-1f;}
            float own=idle*(1f-phoneWeight);
            // A spring with exact critically damped integration (cap-based update does not overshoot at 10 fps).
            float drive=jesse?Mathf.Clamp(angular*.48f+Mathf.Sin(phase*Tau)*walk*.22f,-1,1):0;
            float omega=9f;float y=clock.cloth-drive;float k=clock.clothVelocity+omega*y;
            float e=Mathf.Exp(-omega*dt);clock.cloth=drive+(y+k*dt)*e;clock.clothVelocity=(clock.clothVelocity-omega*k*dt)*e;
            if(cast && !Probe.CapturingHead){
                // The legacy Jesse channel is actor-left positive; the motor bearing is right positive.
                cast.PoseEyes(closure,-clock.eye);
                cast.PoseFace(Mathf.Clamp01((jesse?.14f:.08f)+clock.attention*.57f+Mathf.Abs(clock.eye)*.15f),
                    lung*(.30f+.55f*clock.fatigue));
                cast.PoseAccent(clock.attention*(jesse?.29f:.49f),accent*(jesse?.76f:.54f));
                cast.PoseSecondary(jesse?clock.cloth:0f);
            }
            return LastActing=new ActingPose{
                Breath=breath,Settle=clock.rest*own, SpinePitch=(jesse?2.35f:.38f)*own,
                ChestPitch=(jesse?3.1f:-1.6f)*own+breath*clock.fatigue*.42f,
                ChestRoll=(jesse?-2.45f:1.05f)*own+clock.rest*own*(jesse?1.35f:.6f),
                HeadPitch=(jesse?2.4f:-1.1f)*own+accent*(jesse?2.5f:1.1f)*idle,
                HeadYaw=clock.headYaw*(1f-phoneWeight)*(taskLock?0f:1f)*Mathf.Lerp(.38f,1f,idle),
                Listener=accent*idle, LeftArm=own*(jesse?.38f:.18f), RightArm=own*(jesse?.20f:.08f),
                Fatigue=clock.fatigue,EyeDirection=clock.eye,LidClosure=closure
            };
        }
        void ApplyPerformanceArms(ActingPose p)
        {
            if(first.Side<0f || !RightHandBusy)first.ActingArm(p,cast && cast.IsJesse);
            if(second.Side<0f || !RightHandBusy)second.ActingArm(p,cast && cast.IsJesse);
        }
        sealed partial class Limb
        {
            internal void ActingArm(ActingPose p,bool jesse)
            {
                bool left=Side<0;
                float listener=left?p.Listener:0f;
                float weight=(left?p.LeftArm:p.RightArm)+listener*.71f;
                if(weight<.001f)return;
                // Keep upper arm next to the rib cage; flex forearm and supinate the hand on the accent.
                Vector3 upperGoal=new Vector3(Side*(jesse?.083f:.062f),-.251f,.069f+.14f*listener);
                Vector3 lowerGoal=new Vector3(-Side*(jesse?.054f:.071f),-.225f+.27f*listener,.108f+.139f*listener);
                arm.Mix(Quaternion.FromToRotation(bicep,upperGoal),weight);
                elbow.Mix(Quaternion.FromToRotation(forearm,lowerGoal),weight);
                hand.Mix(Quaternion.FromToRotation(forearm,lowerGoal)*Quaternion.Euler(-2,Side*7f,Side*18f*listener),weight*.72f);
            }
        }
    }
}
