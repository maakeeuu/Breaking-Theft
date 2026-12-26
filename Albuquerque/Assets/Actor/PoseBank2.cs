using System;
using UnityEngine;
namespace ABQ {
    // Anatomical/capture coordinates, not arbitrary Unity humanoid bones. Offsets in metres, angles in degrees.
    internal enum StudyAction { Neutral,Relaxed,Alert,Slow,Walk,Brisk,Jog,Run,Sprint,Backward,StrafeL,StrafeR,DiagL,DiagR,StairUp,StairDown,StairQuickUp,StairQuickDown,PivotL90,PivotR90,PivotL180,PivotR180,WalkStartL,WalkStartR,RunStartL,RunStartR,SprintStartL,SprintStartR,WalkStopL,WalkStopR,RunStopL,RunStopR,SprintStopL,SprintStopR,StandJump,RunJump,LandSoft,LandHard,Vault,Mantle,Sit,Rise,Door,Phone,CarIn,CarOut,Recover }
    internal sealed class PoseBank2 {
        const int NC=14, NF=49, NA=47, scalarFrame=3*NC;
        static float[] tracks, tangent; static bool attempted;
        internal readonly Vector3[] Body=new Vector3[NC], Study=new Vector3[NC];
        readonly Vector3[] temp=new Vector3[NC], priorTarget=new Vector3[NC],residual=new Vector3[NC], kick=new Vector3[NC],velocity=new Vector3[NC],candidate=new Vector3[NC];
        internal float SamplePhase,BlendFraction,ResidualDegrees,ResidualSpeed,ShotWeight;
        float lastMotorPhase,shotEntry;
        // Settle times differ per segment. Do not retard the physics owner or the planted sole.
        static readonly float[] stiffness={22,22,20,19,23,27,17,15,14,17,15,14,28,28};
        internal bool Active{get;private set;}
        internal StudyAction Selected{get;private set;}
        internal int TransitionCount{get;private set;}
        int lastBase=-1;
        float blendAge=1,footBlendAge=1,lastDesired,lastSpeed,idleTime,shotTime=-1,shotLength=.4f,priorGroundSpeed;
        StudyAction shot; bool prevInAir, initialized,replacedShot;float idleClock=1.07f;
        internal static bool Load(){
            if(attempted)return tracks!=null; attempted=true;
            var a=Resources.Load<TextAsset>("VEXMotionPhaseII");
            if(!a){Debug.LogError("Phase II: evaluated motion bank missing.");return false;}
            byte[] b=a.bytes; int required=20+2*NA*NF*scalarFrame*4;
            if(b.Length!=required || BitConverter.ToInt32(b,0)!=0x32584556 || BitConverter.ToInt32(b,4)!=2 ||
                BitConverter.ToInt32(b,8)!=2 || BitConverter.ToInt32(b,12)!=NA || BitConverter.ToInt32(b,16)!=NF){
                Debug.LogError("Phase II: incompatible gait clip database.");return false;}
            tracks=new float[2*NA*NF*scalarFrame];Buffer.BlockCopy(b,20,tracks,0,b.Length-20);
            // Authored angles occupy a single verified small-angle chart. C1 monotone tangents preserve
            // extrema, with identical seam tangents for cyclic contact studies. No per-frame allocations.
            var stage3=Resources.Load<TextAsset>("VEXMotionPhaseIII");
            if(stage3==null){Debug.LogError("Phase III motion overlay missing.");tracks=null;return false;}
            byte[] changes=stage3.bytes;int span=NF*scalarFrame*4;
            if(changes.Length<12||BitConverter.ToInt32(changes,0)!=0x33445856||BitConverter.ToInt32(changes,4)!=1){tracks=null;return false;}
            int blocks=BitConverter.ToInt32(changes,8);if(blocks<1||blocks>2*NA||changes.Length!=12+blocks*(4+span)){tracks=null;return false;}
            for(int i=0,at=12;i<blocks;i++,at+=4+span){
                int id=BitConverter.ToInt32(changes,at);if(id<0||id>=2*NA){tracks=null;return false;}
                Buffer.BlockCopy(changes,at+4,tracks,id*span,span);
            }
            tangent=new float[tracks.Length];
            for(int action=0;action<2*NA;action++)
            for(int frame=0;frame<NF;frame++){
                bool cyclic=action%NA<18; int left=frame==0?(cyclic?NF-2:0):frame-1;
                int right=frame==NF-1?(cyclic?1:NF-1):frame+1;
                int at=(action*NF+frame)*scalarFrame, l=(action*NF+left)*scalarFrame,r=(action*NF+right)*scalarFrame;
                for(int q=0;q<scalarFrame;q++){
                    float incoming=tracks[at+q]-tracks[l+q], d=tracks[r+q]-tracks[at+q];
                    tangent[at+q]=incoming*d>0?2*incoming*d/(incoming+d):0;
                }
            }
            return true;
        }
        static void Sample(bool j,StudyAction a,float phase,Vector3[] into,float blend=1,int count=NC){
            float f=Mathf.Clamp01(phase)*(NF-1);int i=Mathf.Min((int)f,NF-2);float t=f-i;
            int k=(((j?NA:0)+(int)a)*NF+i)*scalarFrame;
            float t2=t*t, h=t2*(3-2*t), h0=t*(1-t)*(1-t), h1=t2*(t-1);
            for(int c=0;c<count;c++,k+=3){
                var val=new Vector3(Curve(k,h,h0,h1),Curve(k+1,h,h0,h1),Curve(k+2,h,h0,h1));
                into[c]=blend==1?val:Vector3.LerpUnclamped(into[c],val,blend);
            }
        }
        static float Curve(int k,float h,float a,float b){int n=k+scalarFrame;return tracks[k]+(tracks[n]-tracks[k])*h+tangent[k]*a+tangent[n]*b;}
        internal bool Action(bool j,StudyAction a,float t){if(!Load())return false;Sample(j,a,t,Study,1,12);return true;}
        internal void Reset(){Active=false;lastBase=-1;initialized=false;shotTime=-1;lastDesired=lastSpeed=priorGroundSpeed=0;prevInAir=replacedShot=false;blendAge=footBlendAge=1;shotEntry=0;Array.Clear(velocity,0,NC);Array.Clear(residual,0,NC);Array.Clear(kick,0,NC);}
        static float S(float a,float b,float x){float t=Mathf.InverseLerp(a,b,x);return t*t*(3-2*t);}
        void Start(StudyAction a,float len){
            // A new brake/start can interrupt an earlier, already loaded upper-body
            // preparation while the ground gait family remains unchanged. Its outgoing
            // weight and velocity still belong to the displayed pose.
            replacedShot|=shotTime>=0&&ShotWeight>.001f;
            shot=a;shotTime=0;shotLength=len;shotEntry=0;TransitionCount++;
        }
        void MatchedStart(bool j,StudyAction pair,float len,float cycle,bool stop){
            // Preserve the actual driver's lead outside double support. During double support compare
            // two mirrored action entries against pelvis/torso/arms and free-foot trajectory.
            float half=Mathf.Repeat(cycle,.5f);bool nearExchange=half<.082f;
            int preferred=cycle>=.5f?1:0; float best=float.MaxValue,entry=0;int selected=preferred;
            for(int foot=0;foot<2;foot++){
                if(foot!=preferred && !nearExchange)continue;
                for(int i=0;i<3;i++){float u=i*(stop?.050f:.025f);Sample(j,(StudyAction)((int)pair+foot),u,candidate);
                    float cost=foot==preferred?0:12;
                    cost+=(candidate[0]-Body[0]).sqrMagnitude*1600f;
                    cost+=(candidate[1]-Body[1]).sqrMagnitude*.38f+(candidate[3]-Body[3]).sqrMagnitude*.46f;
                    cost+=(candidate[6]-Body[6]).sqrMagnitude*.10f+(candidate[9]-Body[9]).sqrMagnitude*.10f;
                    for(int f=12;f<14;f++){float fore=candidate[f].x-Body[f].x;cost+=13f*fore*fore;}
                    if(cost<best){best=cost;entry=u;selected=foot;}
                }
            }
            Start((StudyAction)((int)pair+selected),len);shotEntry=entry;
        }
        void Composite(bool j,StudyAction lo,StudyAction hi,float cycle,float w,float u,float envelope,Vector3[] into){
            Sample(j,lo,cycle,into);if(w>.001f&&lo!=hi)Sample(j,hi,cycle,into,w);
            if(envelope>.001f)Sample(j,shot,u,into,envelope,12);
        }
        static float Envelope(float u,float entry){return .84f*S(entry,Mathf.Min(.49f,entry+.18f),u)*(1-S(.58f,1,u));}
        static int Family(StudyAction a){int k=(int)a;return k<3?0:k<=8?1:k>=14&&k<=17?(k%2==0?14:15):k+20;}
        static Vector3 Bound(Vector3 v,int c){
            if(c==0)return Vector3.ClampMagnitude(v,.62f);
            if(c>=12)return new Vector3(Mathf.Clamp(v.x,-5,5),Mathf.Clamp(v.y,-2,2),Mathf.Clamp(v.z,-180,180));
            return Vector3.ClampMagnitude(v,c>5?310f:195f);
        }
        internal bool Tick(bool j,float phase,float speed,float desired,GroundGait requested,Vector3 dir,float stair,float fast,float turn,float air,float land,float dt){
            if(!Load())return false;Active=true;replacedShot=false;dt=Mathf.Max(.00001f,dt);float cycle=Mathf.Repeat(phase,1);
            // Progress is tied to actual root distance outside this bank. Idle/one-shots have real independent clocks.
            bool airborne=air>=0;
            if(!airborne){if(speed>.2f)priorGroundSpeed=speed;}
            if(!airborne&&!prevInAir&&initialized){
                if(lastDesired<.11f && desired>.22f){
                    StudyAction a=requested==GroundGait.Sprint?StudyAction.SprintStartL:requested==GroundGait.Run||requested==GroundGait.Jog?StudyAction.RunStartL:StudyAction.WalkStartL;
                    MatchedStart(j,a,a==StudyAction.WalkStartL?.43f:.55f,cycle,false);}
                else if(lastDesired>.22f && desired<.11f && lastSpeed>.26f){
                    StudyAction a=lastSpeed>4.65f?StudyAction.SprintStopL:lastSpeed>2.65f?StudyAction.RunStopL:StudyAction.WalkStopL;
                    MatchedStart(j,a,a==StudyAction.WalkStopL?.38f:a==StudyAction.RunStopL?.54f:.66f,cycle,true);}
            }
            if(airborne&&!prevInAir){shotTime=-1;priorGroundSpeed=lastSpeed;}
            if(prevInAir&&!airborne)Start(priorGroundSpeed>2.8f||land>.68f?StudyAction.LandHard:StudyAction.LandSoft,land>.68f?.43f:.31f);
            prevInAir=airborne;lastDesired=desired;lastSpeed=speed;
            if(speed<.08f)idleTime+=dt;else idleTime=0;
            // Time the breath independently from the momentary weight-bearing attitude.
            float idleRate=(j?.117f:.093f)*(1+.12f*Mathf.Sin(idleTime*.31f+.7f));idleClock=Mathf.Repeat(idleClock+dt*idleRate,1);
            StudyAction lo,hi;float w=0;float st=Mathf.Abs(stair);
            if(airborne){lo=hi=priorGroundSpeed>1.65f?StudyAction.RunJump:StudyAction.StandJump;cycle=Mathf.Clamp01(air);}
            else if(st>.65f&&speed>.1f){
                lo=stair>0?StudyAction.StairUp:StudyAction.StairDown;hi=stair>0?StudyAction.StairQuickUp:StudyAction.StairQuickDown;w=fast;}
            else if(Mathf.Abs(turn)>.43f&&speed<.40f){
                bool right=turn>0,big=Mathf.Abs(turn)>.77f;
                lo=hi=big?(right?StudyAction.PivotR180:StudyAction.PivotL180):(right?StudyAction.PivotR90:StudyAction.PivotL90);
                cycle=.5f-.5f*Mathf.Cos(phase*6.2831853f);}
            else if(speed<.14f){
                float relax=S(1.7f,5.1f,idleTime);lo=StudyAction.Alert;hi=StudyAction.Relaxed;cycle=idleClock;w=.24f+.61f*relax;}
            else if(dir.z<-.6f){lo=hi=StudyAction.Backward;}
            else if(Mathf.Abs(dir.x)>.50f){
                lo=dir.x<0?StudyAction.DiagL:StudyAction.DiagR;hi=dir.x<0?StudyAction.StrafeL:StudyAction.StrafeR;w=S(.53f,.91f,Mathf.Abs(dir.x));}
            else if(speed<.92f){lo=StudyAction.Slow;hi=StudyAction.Slow;}
            else if(speed<1.46f){lo=StudyAction.Slow;hi=StudyAction.Walk;w=S(.92f,1.39f,speed);}
            else if(speed<2.10f){lo=StudyAction.Walk;hi=StudyAction.Brisk;w=S(1.46f,2.03f,speed);}
            else if(speed<3.12f){lo=StudyAction.Brisk;hi=StudyAction.Jog;w=S(2.10f,2.97f,speed);}
            else if(speed<4.65f){lo=StudyAction.Jog;hi=StudyAction.Run;w=S(3.12f,4.35f,speed);}
            else {lo=StudyAction.Run;hi=StudyAction.Sprint;w=S(4.65f,5.93f,speed);}
            Selected=w>.5f?hi:lo;
            float prevU=0,uNow=0,prevWeight=0;ShotWeight=0;
            if(shotTime>=0&&!airborne){
                prevU=Mathf.Lerp(shotEntry,1,Mathf.Clamp01(shotTime/shotLength));prevWeight=Envelope(prevU,shotEntry);
                shotTime+=dt;uNow=Mathf.Lerp(shotEntry,1,Mathf.Clamp01(shotTime/shotLength));ShotWeight=Envelope(uNow,shotEntry);
                if(uNow>=1)shotTime=-1;
            }
            Composite(j,lo,hi,cycle,w,uNow,ShotWeight,temp);
            int kind=Family(lo); bool familyHandoff=initialized&&lastBase!=kind;
            if(familyHandoff || initialized&&replacedShot){
                float phaseStep=Mathf.Repeat(phase-lastMotorPhase+.5f,1)-.5f;
                float past=(int)lo<3?Mathf.Repeat(cycle-idleRate*dt,1):airborne?Mathf.Clamp01(cycle-2f*dt):
                    (int)lo>=18?Mathf.Clamp01(cycle):Mathf.Repeat(cycle-phaseStep,1);
                Composite(j,lo,hi,past,w,prevU,prevWeight,priorTarget);
                // Only channels 0..11 are authored by one-shots. Their replacement
                // is not a request to restart the foot-trajectory inertializer.
                int count=familyHandoff?NC:12;
                for(int c=0;c<count;c++){
                    residual[c]=Body[c]-priorTarget[c];
                    kick[c]=Bound(velocity[c]-(temp[c]-priorTarget[c])/dt,c);
                }
                blendAge=0;if(familyHandoff)footBlendAge=0;TransitionCount++;
            }
            blendAge+=dt;footBlendAge+=dt;ResidualDegrees=0;ResidualSpeed=0;
            // Critically damp the difference to the new trajectory, preserving the outgoing velocity
            // at the splice. Per-segment settling. The grounded IK still owns actual support positions.
            for(int c=0;c<NC;c++){
                Vector3 x=Vector3.zero;
                float channelAge=c<12?blendAge:footBlendAge;
                if(channelAge<.52f){float k=stiffness[c],decay=Mathf.Exp(-k*channelAge);
                    Vector3 b=kick[c]+k*residual[c];x=(residual[c]+b*channelAge)*decay;
                    float endFade=1-S(.36f,.52f,channelAge);x*=endFade;
                    if(c>0&&c<12){ResidualDegrees=Mathf.Max(ResidualDegrees,x.magnitude);
                        ResidualSpeed=Mathf.Max(ResidualSpeed,((kick[c]-k*b*channelAge)*decay*endFade).magnitude);}
                }
                Vector3 v=temp[c]+x;
                if(initialized)velocity[c]=Bound((v-Body[c])/dt,c);
                Body[c]=v;
            }
            SamplePhase=cycle;BlendFraction=w;lastBase=kind;lastMotorPhase=phase;initialized=true;return true;
        }
    }
}
