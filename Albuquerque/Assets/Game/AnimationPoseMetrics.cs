using UnityEngine;

namespace ABQ
{
    // Independent readback of the posed skeleton, not of commanded animation curves.
    // Opt-in debug/QA only; no allocations or world queries in Sample.
    internal sealed class AnimationPoseMetrics
    {
        internal struct Snapshot
        {
            internal bool Valid, DerivativesValid, RangeValid;
            internal float Speed, Acceleration, HipHeight, HipLateral, HipTravelY, HipTravelX;
            internal float KneeL, KneeR, AnkleL, AnkleR, PelvisYaw, ChestYaw, CounterYaw, TrunkPitch, TrunkRoll;
            internal float PelvisYawRate, ChestYawRate, HipSpeed, PoseAngularRate, SupportL, SupportR, SwingL, SwingR;
            internal Vector3 CentreOfMass, CentreVelocity, PredictedCentre;
            internal float Impulse, SupportMargin; internal int MeasuredSupports;
        }
        readonly Transform root, hips, thighL, thighR, kneeL, kneeR, footL, footR, shoulderL, shoulderR, chest, toeL, toeR;
        readonly WalterMotion motion;
        readonly Cast cast;
        Vector3 lastRoot,lastHip,lastVelocity;
        float lastPelvisYaw,lastChestYaw,lastKneeL,lastKneeR;
        float minY,maxY,minX,maxX,windowAge,leftAge,rightAge,leftSupport,rightSupport,leftSwing,rightSwing;
        bool seeded,leftLoaded,rightLoaded,lastJesse;
        Snapshot snapshot;
        internal Snapshot Value=>snapshot;
        internal AnimationPoseMetrics(Transform actor,WalterMotion m)
        {
            root=actor;motion=m;cast=actor.GetComponent<Cast>();
            var rig=actor.Find("Walter");
            if(!rig)return;
            foreach(var t in rig.GetComponentsInChildren<Transform>(true))
                switch(t.name)
                {
                    case "WW_Hips":hips=t;break;
                    case "WW_ThighL":thighL=t;break;
                    case "WW_ThighR":thighR=t;break;
                    case "WW_KneeL":kneeL=t;break;
                    case "WW_KneeR":kneeR=t;break;
                    case "WW_FootL":footL=t;break;
                    case "WW_FootR":footR=t;break;
                    case "WW_ArmL":shoulderL=t;break;
                    case "WW_ArmR":shoulderR=t;break;
                    case "WW_Chest":chest=t;break;
                    case "DEF_ToeL":toeL=t;break;
                    case "DEF_ToeR":toeR=t;break;
                }
        }
        internal void Reset(){seeded=false;snapshot=default;}
        // Knee flexion is measured from the two visible limb segment directions: 0 = straight.
        static float Knee(Transform thigh,Transform knee,Transform foot)
        {
            return 180f-Vector3.Angle(thigh.position-knee.position,foot.position-knee.position);
        }
        // Included angle between calf and foot longitudinal direction; 90 = neutral tangent.
        // Missing toe pivot yields NaN, not a fabricated zero-degree rotation.
        static float Ankle(Transform knee,Transform foot,Transform toe)
        {
            if(!toe)return float.NaN;
            Vector3 a=knee.position-foot.position,b=toe.position-foot.position;
            if(a.sqrMagnitude<1e-6f||b.sqrMagnitude<1e-6f)return float.NaN;
            return Vector3.Angle(a,b);
        }
        static float Yaw(Vector3 localLateral)
        {
            return localLateral.sqrMagnitude>1e-6f?Mathf.Atan2(-localLateral.z,localLateral.x)*Mathf.Rad2Deg:float.NaN;
        }
        static bool Loaded(FootContactReadout f)=>f.Supported&&(f.Locked||f.Phase==FootContactPhase.HeelStrike||f.Phase==FootContactPhase.ToeOff);
        static void Duty(bool loaded,float dt,ref bool previous,ref float age,ref float support,ref float swing)
        {
            if(loaded!=previous)
            {
                if(previous)support=age;else swing=age;age=0;previous=loaded;
            }
            age+=dt;
        }
        internal Snapshot Sample(BodyDynamics dynamics)
        {
            if(!root||!hips||!thighL||!thighR||!kneeL||!kneeR||!footL||!footR||!shoulderL||!shoulderR||!chest)return snapshot=default;
            float dt=Time.deltaTime;
            Vector3 p=root.position,h=root.InverseTransformPoint(hips.position),sp=root.InverseTransformDirection(chest.position-hips.position);
            float py=Yaw(root.InverseTransformDirection(thighR.position-thighL.position)),cy=Yaw(root.InverseTransformDirection(shoulderR.position-shoulderL.position));
            float kl=Knee(thighL,kneeL,footL),kr=Knee(thighR,kneeR,footR);
            bool jesse=cast&&cast.IsJesse, same=seeded&&lastJesse==jesse&&(p-lastRoot).sqrMagnitude<4f;
            var fs=motion.FootSupport;
            if(!same)
            {
                windowAge=0;minY=maxY=h.y;minX=maxX=h.x;
                leftAge=rightAge=leftSupport=rightSupport=leftSwing=rightSwing=0;
                leftLoaded=fs.Active&&Loaded(fs.Left);rightLoaded=fs.Active&&Loaded(fs.Right);
                lastVelocity=Vector3.zero;
            }
            var v=new Snapshot{Valid=true,HipHeight=h.y,HipLateral=h.x,KneeL=kl,KneeR=kr,AnkleL=Ankle(kneeL,footL,toeL),AnkleR=Ankle(kneeR,footR,toeR),
                PelvisYaw=py,ChestYaw=cy,CounterYaw=Mathf.DeltaAngle(py,cy),TrunkPitch=Mathf.Atan2(sp.z,sp.y)*Mathf.Rad2Deg,TrunkRoll=Mathf.Atan2(sp.x,sp.y)*Mathf.Rad2Deg,
                CentreOfMass=dynamics!=null?dynamics.Centre:hips.position,Impulse=dynamics!=null?dynamics.LastImpulse:float.NaN, CentreVelocity=dynamics!=null?dynamics.CentreVelocity:Vector3.zero, PredictedCentre=dynamics!=null?dynamics.PredictedCentre:hips.position, SupportMargin=dynamics!=null?dynamics.CentreSupportMargin:float.NaN, MeasuredSupports=dynamics!=null?dynamics.MeasuredSupports:0};
            if(same&&dt>0.0001f&&dt<=.2f)
            {
                Vector3 speed=(p-lastRoot)/dt;speed.y=0;
                v.DerivativesValid=true;v.Speed=speed.magnitude;v.Acceleration=(speed-lastVelocity).magnitude/dt;
                v.HipSpeed=(h-lastHip).magnitude/dt;v.PelvisYawRate=Mathf.DeltaAngle(lastPelvisYaw,py)/dt;
                v.ChestYawRate=Mathf.DeltaAngle(lastChestYaw,cy)/dt;
                v.PoseAngularRate=Mathf.Max(Mathf.Abs(kl-lastKneeL),Mathf.Abs(kr-lastKneeR))/dt;
                lastVelocity=speed;
                if(windowAge>=2f){windowAge=0;minY=maxY=h.y;minX=maxX=h.x;}
                windowAge+=dt;minY=Mathf.Min(minY,h.y);maxY=Mathf.Max(maxY,h.y);minX=Mathf.Min(minX,h.x);maxX=Mathf.Max(maxX,h.x);
                if(fs.Active)
                {
                    Duty(Loaded(fs.Left),dt,ref leftLoaded,ref leftAge,ref leftSupport,ref leftSwing);
                    Duty(Loaded(fs.Right),dt,ref rightLoaded,ref rightAge,ref rightSupport,ref rightSwing);
                }
                else{leftAge=rightAge=leftSupport=rightSupport=leftSwing=rightSwing=0;leftLoaded=rightLoaded=false;}
            }
            v.RangeValid=windowAge>=.5f;v.HipTravelY=maxY-minY;v.HipTravelX=maxX-minX;
            v.SupportL=leftSupport;v.SupportR=rightSupport;v.SwingL=leftSwing;v.SwingR=rightSwing;
            if(dt>.0001f||!same){lastRoot=p;lastHip=h;lastPelvisYaw=py;lastChestYaw=cy;lastKneeL=kl;lastKneeR=kr;lastJesse=jesse;seeded=true;}
            return snapshot=v;
        }
    }
}
