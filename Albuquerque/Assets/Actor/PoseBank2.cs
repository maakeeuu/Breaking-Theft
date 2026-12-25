using System;
using UnityEngine;
namespace ABQ {
    // Anatomical/capture coordinates, not arbitrary Unity humanoid bones. Offsets in metres, angles in degrees.
    internal enum StudyAction { Neutral,Relaxed,Alert,Slow,Walk,Brisk,Jog,Run,Sprint,Backward,StrafeL,StrafeR,DiagL,DiagR,StairUp,StairDown,StairQuickUp,StairQuickDown,PivotL90,PivotR90,PivotL180,PivotR180,WalkStartL,WalkStartR,RunStartL,RunStartR,SprintStartL,SprintStartR,WalkStopL,WalkStopR,RunStopL,RunStopR,SprintStopL,SprintStopR,StandJump,RunJump,LandSoft,LandHard,Vault,Mantle,Sit,Rise,Door,Phone,CarIn,CarOut,Recover }
    internal sealed class PoseBank2 {
        const int NC=14, NF=49, NA=47, scalarFrame=3*NC;
        static float[] tracks; static bool attempted;
        internal readonly Vector3[] Body=new Vector3[NC], Study=new Vector3[NC];
        readonly Vector3[] temp=new Vector3[NC],residual=new Vector3[NC];
        internal bool Active{get;private set;}
        internal StudyAction Selected{get;private set;}
        internal int TransitionCount{get;private set;}
        int lastBase=-1;
        float age,blendAge=1,lastDesired,lastSpeed,idleTime,shotTime=-1,shotLength=.4f,priorGroundSpeed;
        StudyAction shot; bool prevInAir, initialized;Vector3 priorDirection=Vector3.forward;float idleClock=1.07f;
        internal static bool Load(){
            if(attempted)return tracks!=null; attempted=true;
            var a=Resources.Load<TextAsset>("VEXMotionPhaseII");
            if(!a){Debug.LogError("Phase II: evaluated motion bank missing.");return false;}
            byte[] b=a.bytes; int required=20+2*NA*NF*scalarFrame*4;
            if(b.Length!=required || BitConverter.ToInt32(b,0)!=0x32584556 || BitConverter.ToInt32(b,4)!=2 ||
                BitConverter.ToInt32(b,8)!=2 || BitConverter.ToInt32(b,12)!=NA || BitConverter.ToInt32(b,16)!=NF){
                Debug.LogError("Phase II: incompatible gait clip database.");return false;}
            tracks=new float[2*NA*NF*scalarFrame];Buffer.BlockCopy(b,20,tracks,0,b.Length-20);return true;
        }
        static void Sample(bool j,StudyAction a,float phase,Vector3[] into,float blend=1,int count=NC){
            float f=Mathf.Clamp01(phase)*(NF-1);int i=Mathf.Min((int)f,NF-2);float t=f-i;
            int k=(((j?NA:0)+(int)a)*NF+i)*scalarFrame;
            for(int c=0;c<count;c++,k+=3){
                int b=k+scalarFrame;
                var val=new Vector3(Mathf.LerpUnclamped(tracks[k],tracks[b],t),Mathf.LerpUnclamped(tracks[k+1],tracks[b+1],t),Mathf.LerpUnclamped(tracks[k+2],tracks[b+2],t));
                into[c]=blend==1?val:Vector3.LerpUnclamped(into[c],val,blend);
            }
        }
        internal bool Action(bool j,StudyAction a,float t){if(!Load())return false;Sample(j,a,t,Study,1,12);return true;}
        internal void Reset(){Active=false;lastBase=-1;initialized=false;shotTime=-1;lastDesired=lastSpeed=priorGroundSpeed=0;prevInAir=false;blendAge=1;}
        static float S(float a,float b,float x){float t=Mathf.InverseLerp(a,b,x);return t*t*(3-2*t);}
        void Start(StudyAction a,float len){shot=a;shotTime=0;shotLength=len;TransitionCount++;}
        internal bool Tick(bool j,float phase,float speed,float desired,GroundGait requested,Vector3 dir,float stair,float fast,float turn,float air,float land,float dt){
            if(!Load())return false;Active=true;age+=dt;bool rightLead=phase>.5f;float cycle=Mathf.Repeat(phase,1);
            // Progress is tied to actual root distance outside this bank. Idle/one-shots have real independent clocks.
            bool airborne=air>=0;
            if(!airborne){if(speed>.2f)priorGroundSpeed=speed;}
            if(!airborne&&!prevInAir&&initialized){
                if(lastDesired<.11f && desired>.22f){
                    StudyAction a=requested==GroundGait.Sprint?StudyAction.SprintStartL:requested==GroundGait.Run||requested==GroundGait.Jog?StudyAction.RunStartL:StudyAction.WalkStartL;
                    Start((StudyAction)((int)a+(rightLead?1:0)),a==StudyAction.WalkStartL?.45f:.59f);}
                else if(lastDesired>.22f && desired<.11f && lastSpeed>.26f){
                    StudyAction a=lastSpeed>4.65f?StudyAction.SprintStopL:lastSpeed>2.65f?StudyAction.RunStopL:StudyAction.WalkStopL;
                    Start((StudyAction)((int)a+(rightLead?1:0)),a==StudyAction.WalkStopL?.36f:a==StudyAction.RunStopL?.52f:.64f);}
            }
            if(airborne&&!prevInAir){shotTime=-1;priorGroundSpeed=lastSpeed;}
            if(prevInAir&&!airborne)Start(priorGroundSpeed>2.8f||land>.68f?StudyAction.LandHard:StudyAction.LandSoft,land>.68f?.43f:.31f);
            prevInAir=airborne;lastDesired=desired;lastSpeed=speed;
            if(speed<.08f)idleTime+=dt;else idleTime=0;
            idleClock=Mathf.Repeat(idleClock+dt*(j?.117f:.093f),1);
            StudyAction lo,hi;float w=0;float st=Mathf.Abs(stair);
            if(airborne){lo=hi=priorGroundSpeed>1.65f?StudyAction.RunJump:StudyAction.StandJump;cycle=Mathf.Clamp01(air);}
            else if(st>.65f&&speed>.1f){
                lo=stair>0?StudyAction.StairUp:StudyAction.StairDown;hi=stair>0?StudyAction.StairQuickUp:StudyAction.StairQuickDown;w=fast;}
            else if(Mathf.Abs(turn)>.43f&&speed<.40f){
                bool right=turn>0,big=Mathf.Abs(turn)>.77f;
                lo=hi=big?(right?StudyAction.PivotR180:StudyAction.PivotL180):(right?StudyAction.PivotR90:StudyAction.PivotL90);
                cycle=.5f-.5f*Mathf.Cos(phase*6.2831853f);}
            else if(speed<.14f){
                lo=StudyAction.Neutral;hi=idleTime>3f?StudyAction.Relaxed:StudyAction.Alert;cycle=idleClock;w=idleTime>3f?.85f:.38f;}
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
            // Keep the near-identical speed-blend boundary continuous. For large changes retain displayed pose
            // as an exponentially vanishing offset, not a phase lag on every new sample.
            Sample(j,lo,cycle,temp);if(w>.001f&&lo!=hi)Sample(j,hi,cycle,temp,w);
            if(shotTime>=0&&!airborne){
                shotTime+=dt;float u=Mathf.Clamp01(shotTime/shotLength);
                float e=S(0,.15f,u)*(1-S(.67f,1,u));if(e>.001f)Sample(j,shot,u,temp,e*.88f,12);
                if(u>=1)shotTime=-1;}
            int kind=(int)lo;
            if(initialized&&lastBase!=kind){for(int c=0;c<NC;c++)residual[c]=Body[c]-temp[c];blendAge=0;}
            float fade=Mathf.Exp(-blendAge*25f)*(1-S(.12f,.25f,blendAge));blendAge+=dt;
            for(int c=0;c<NC;c++)Body[c]=temp[c]+residual[c]*fade;
            lastBase=kind;initialized=true;priorDirection=dir;return true;
        }
    }
}
