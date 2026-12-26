using System;
using UnityEngine;
using UnityEngine.Rendering;
using Random=System.Random;
namespace ABQ.Wildlife
{
    internal sealed class BirdActor
    {
        internal enum Mode { Rest, Step, Preen, Launch, Cruise, Glide, Approach }
        readonly BirdManager manager;
        internal readonly BirdSpeciesProfile profile;
        internal readonly GameObject root;
        readonly Transform rig, body, neck, head, bill, tail;
        readonly Transform[] shoulder=new Transform[2], elbow=new Transform[2], wrist=new Transform[2], thigh=new Transform[2], ankle=new Transform[2];
        readonly AudioSource voice,wing;
        readonly AudioLowPassFilter voiceFilter,wingFilter;
        readonly SkinnedMeshRenderer[] skins;
        readonly Random rng;
        readonly float scale, cadence;
        readonly Quaternion[] restRot=new Quaternion[2];
        internal bool Crow {get;}
        internal Mode State {get;private set;}
        internal int Perch=-1, Destination=-1;
        internal bool Active=>root.activeSelf; internal int PlayingSources=>(voice.isPlaying?1:0)+(wing.isPlaying?1:0);
        internal Vector3 Position=>root.transform.position;
        internal int Landings, Launches, WingEvents, Calls, Avoided;
        Vector3 a,b,c,d, restOrigin, lastPos;
        float age, stateTime, duration, flightClock, nextFlap, callAt, nextIdle, nextOcclusion, poseAt, fold=1, bank, walkPhase, headYaw, flightAttempt;
        int previousCall=-1,previousFlap=-1;
        bool glide;
        internal BirdActor(BirdManager manager,BirdSpeciesProfile profile,bool crow,int seed,Transform parent)
        {
            this.manager=manager;this.profile=profile;Crow=crow;rng=new Random(seed);
            scale=Range(profile.sizeMin,profile.sizeMax);cadence=Range(.91f,1.09f);
            root=UnityEngine.Object.Instantiate(profile.model,parent);root.name=profile.speciesName+" pooled bird";root.transform.localScale=Vector3.one*scale;
            var t=root.GetComponentsInChildren<Transform>(true);
            Transform Find(string n)=>Array.Find(t,x=>x.name==n);
            rig=Find("Rig");body=Find("Body");neck=Find("Neck");head=Find("Head");bill=Find("Bill");tail=Find("Tail");
            for(int i=0;i<2;i++){string s=i==0?"L":"R";shoulder[i]=Find(s+"Shoulder");elbow[i]=Find(s+"Elbow");wrist[i]=Find(s+"Wrist");thigh[i]=Find(s+"Thigh");ankle[i]=Find(s+"Ankle");restRot[i]=shoulder[i].localRotation;}
            skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var tint=new MaterialPropertyBlock();tint.SetColor("_BaseColor",Color.white*Range(.89f,1.08f));
            foreach(var skin in skins)skin.SetPropertyBlock(tint);
            voice=Source("Call",38,out voiceFilter);wing=Source("Wing foley",15,out wingFilter);
            root.SetActive(false);
        }
        AudioSource Source(string name,float max,out AudioLowPassFilter filter)
        {
            var obj=new GameObject(name);obj.transform.SetParent(root.transform,false);obj.transform.localPosition=Vector3.up*.15f;
            var s=obj.AddComponent<AudioSource>();s.spatialBlend=1;s.minDistance=1.4f;s.maxDistance=max;s.rolloffMode=AudioRolloffMode.Linear;
            s.dopplerLevel=.12f;s.spread=12;s.priority=180;s.playOnAwake=false;s.loop=false;
            filter=obj.AddComponent<AudioLowPassFilter>();filter.cutoffFrequency=22000;return s;
        }
        float Range(float lo,float hi)=>lo+(hi-lo)*(float)rng.NextDouble();
        internal void Spawn(int perch,Vector3 position,Quaternion rotation)
        {
            Perch=perch;Destination=-1;State=Mode.Rest;root.transform.SetPositionAndRotation(position,rotation);
            restOrigin=position;fold=1;age=stateTime=flightClock=0;nextIdle=Range(2,7);callAt=Range(2,14);flightAttempt=0;nextOcclusion=0;headYaw=0;root.SetActive(true);
            Pose(0,0,1,0,0,0);lastPos=position;
        }
        internal void Hide(){voice.Stop();wing.Stop();root.SetActive(false);Perch=Destination=-1;}
        internal bool Flying=>State>=Mode.Launch;
        internal bool LaunchTo(int dest,Vector3 destination)
        {
            if(Flying || !Plan(Position,destination,root.transform.forward))return false;
            manager.Release(Perch,this);Perch=-1;Destination=dest;State=Mode.Launch;stateTime=0;age=0;nextFlap=.24f;flightClock=0;Launches++;glide=rng.NextDouble()<profile.glideChance;
            return true;
        }
        bool Plan(Vector3 start,Vector3 end,Vector3 forward)
        {
            Vector3 delta=end-start, flat=Vector3.ProjectOnPlane(delta,Vector3.up);
            if(flat.magnitude<5)return false;
            Vector3 dir=flat.normalized;
            float length=flat.magnitude;
            // A shallow, continuous arc. More than one height/approach is tried before reserving a destination.
            for(int trial=0;trial<4;trial++)
            {
                float raise=2.3f+trial*1.65f+Mathf.Min(4,length*.055f);
                Vector3 bb=start+dir*Mathf.Clamp(length*.23f,2,12)+Vector3.up*raise;
                Vector3 cc=end-dir*Mathf.Clamp(length*.23f,2,12)+Vector3.up*(raise*.83f);
                if(!manager.ClearPath(start,bb,cc,end,profile.wingspan*.37f))continue; a=start;b=bb;c=cc;d=end;
                duration=Mathf.Max(1.7f,length/profile.cruiseSpeed+1.45f);flightClock=0;return true;
            }
            return false;
        }
        internal void Tick(float dt,float distance,bool threat)
        {
            age+=dt;stateTime+=dt;
            if(!Flying)
            {
                if(age>=flightAttempt && (threat || age>32 && stateTime>4)){flightAttempt=age+1.3f;manager.RequestFlight(this);}
                if(!Flying)
                {
                    if(State==Mode.Rest && stateTime>=nextIdle)
                    {
                        State=manager.Narrow(Perch)||rng.NextDouble()<.55?Mode.Preen:Mode.Step;stateTime=0;nextIdle=Range(.8f,1.7f);
                    }
                    if((State==Mode.Preen || State==Mode.Step) && stateTime>nextIdle)
                    {State=Mode.Rest;stateTime=0;nextIdle=Range(3,10);}
                    if(State==Mode.Step)
                    {
                        // Surface-bound alternating toe placement; never leave the authored perch.
                        float s=Mathf.Sin(stateTime*3.1f);Vector3 offset=root.transform.forward*.045f*s;
                        root.transform.position=restOrigin+offset;walkPhase=stateTime*17f;
                    }
                    else {root.transform.position=Vector3.MoveTowards(Position,restOrigin,dt*.12f);walkPhase=0;}
                    if(age>=callAt){callAt=age+Range(10,26);Play(profile.calls,voice,profile.callVolume,ref previousCall,distance,36,true);}
                    UpdatePose(dt,distance,1,0,0);Occlusion(dt,distance);return;
                }
            }
            float prior=flightClock;flightClock=Mathf.Min(duration,flightClock+dt);
            float progress=flightClock/duration;
            // Endpoint deceleration, acceleration off the perch, constant-speed central travel.
            float u=EaseTravel(progress);
            Vector3 pos=Bezier(a,b,c,d,u);
            Vector3 tangent=BezierTangent(a,b,c,d,u).normalized;
            if(manager.Blocked(Position,pos,profile.wingspan*.37f,false))
            {
                if(manager.Reroute(this,tangent)){Avoided++;return;}
                // Keep moving along a clear upward/forward path instead of crossing geometry.
                Vector3 evade=Position+(tangent+Vector3.up*1.2f).normalized*profile.cruiseSpeed*dt;
                if(!manager.Blocked(Position,evade,profile.wingspan*.37f,false)){root.transform.position=evade;Avoided++;flightClock=prior;}
                else flightClock=prior;
                return;
            }
            root.transform.position=pos;
            var oldForward=root.transform.forward;var target=Quaternion.LookRotation(Vector3.ProjectOnPlane(tangent,Vector3.up).normalized,Vector3.up);
            root.transform.rotation=Quaternion.RotateTowards(root.transform.rotation,target,dt*190);
            float turn=Vector3.SignedAngle(oldForward,root.transform.forward,Vector3.up)/Mathf.Max(dt,.001f);
            bank=Mathf.Lerp(bank,Mathf.Clamp(-turn*.23f,-32,32)*(1-Mathf.InverseLerp(.80f,1,progress)),1-Mathf.Exp(-dt*5));
            State=progress<.18f?Mode.Launch:progress>.78f?Mode.Approach:glide&&progress>.43f&&progress<.66f?Mode.Glide:Mode.Cruise;
            float hz=profile.flapHz*cadence*(State==Mode.Launch?1.32f:State==Mode.Approach?.87f:1f);
            float prev=nextFlap;nextFlap+=State==Mode.Glide?0:dt*hz;
            if(State!=Mode.Glide && Mathf.Floor(nextFlap+.65f)>Mathf.Floor(prev+.65f))
            {
                var clip=State==Mode.Launch?profile.launchFlaps:State==Mode.Approach?profile.landingFlaps:profile.flightFlaps;
                Play(clip,wing,profile.flapVolume*(State==Mode.Launch?1.35f:1),ref previousFlap,distance,18,false);
            }
            float f=State==Mode.Glide?0:Mathf.Sin(nextFlap*2*Mathf.PI);
            float folded=progress<.10f?1-Mathf.SmoothStep(0,1,progress/.10f):progress>.9f?Mathf.SmoothStep(0,1,(progress-.9f)/.10f):0;
            float pitch=Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(tangent.y,-1,1))*Mathf.Rad2Deg,-32,30);
            UpdatePose(dt,distance,folded,f,pitch);Occlusion(dt,distance);
            if(progress>=1)
            {
                Perch=Destination;Destination=-1;Landings++;State=Mode.Rest;age=stateTime=0;flightAttempt=0;nextIdle=Range(2,8);callAt=Range(3,14);restOrigin=d;
                root.transform.position=d;fold=1;bank=0;Pose(0,0,1,0,0,0);
            }
            lastPos=Position;
        }
        internal bool ReplaceDestination(int dest,Vector3 point)
        {
            if(!Plan(Position,point,root.transform.forward))return false;
            manager.Release(Destination,this);Destination=dest;State=Mode.Cruise;return true;
        }
        internal static float EaseTravel(float x)=>x*x*(3-2*x);
        internal static Vector3 Bezier(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t)
        {float s=1-t;return s*s*s*a+3*s*s*t*b+3*s*t*t*c+t*t*t*d;}
        internal static Vector3 BezierTangent(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t)
        {float s=1-t;return 3*s*s*(b-a)+6*s*t*(c-b)+3*t*t*(d-c);}
        void Play(AudioClip[] clips,AudioSource source,float gain,ref int previous,float distance,float limit,bool call)
        {
            if(clips==null || clips.Length==0 || distance>limit || !manager.AudioAllowed(this))return;
            int idx=rng.Next(clips.Length);if(idx==previous && clips.Length>1)idx=(idx+1)%clips.Length;
            previous=idx;source.pitch=Range(.94f,1.06f);source.volume=Mathf.Clamp01(gain*Range(.82f,1.12f));source.PlayOneShot(clips[idx]);
            if(call)Calls++;else WingEvents++;
        }
        void Occlusion(float dt,float distance)
        {
            nextOcclusion-=dt;if(nextOcclusion>0||distance>38)return;nextOcclusion=.24f;
            bool blocked=Physics.Linecast(Position+Vector3.up*.15f,manager.Listener,1,QueryTriggerInteraction.Ignore);
            voiceFilter.cutoffFrequency=blocked?1900:22000;wingFilter.cutoffFrequency=blocked?2400:22000;
        }
        void UpdatePose(float dt,float distance,float goalFold,float flap,float pitch)
        {
            fold=Mathf.MoveTowards(fold,goalFold,dt*5.5f);poseAt-=dt;
            if(poseAt>0)return;poseAt=distance>45?.066f:distance>24?.033f:0;
            float preen=State==Mode.Preen?Mathf.Sin(Mathf.Clamp01(stateTime/nextIdle)*Mathf.PI):0;
            float yaw=Flying?0:Mathf.Sin(age*1.43f+scale*12)*18+Mathf.Sin(age*.6f)*12;
            headYaw=Mathf.Lerp(headYaw,yaw,1-Mathf.Exp(-Mathf.Max(dt,.016f)*6));
            Pose(headYaw,preen,fold,flap,pitch,walkPhase);
            foreach(var skin in skins)skin.shadowCastingMode=distance<30?ShadowCastingMode.On:ShadowCastingMode.Off;
        }
        void Pose(float yaw,float preen,float folded,float flap,float pitch,float walk)
        {
            bool flight=folded<.95f;
            foreach(var skin in skins)if(skin.sharedMesh.blendShapeCount>0)skin.SetBlendShapeWeight(0,folded*100);
            rig.localRotation=Quaternion.Euler(pitch,0,bank*(1-folded));
            body.localRotation=Quaternion.Euler(flight?0:Mathf.Sin(age*2)*1.3f,0,0);
            neck.localRotation=Quaternion.Euler(preen*42+(flight?-pitch*.6f:Mathf.Sin(walk)*3),yaw*.35f,preen*18);
            head.localRotation=Quaternion.Euler(preen*36,yaw*.65f+preen*65,0);
            bill.localRotation=Quaternion.Euler(voice.isPlaying?Mathf.Abs(Mathf.Sin(age*20))*7:0,0,0);
            tail.localRotation=Quaternion.Euler(Mathf.Lerp(-6,8,folded)+flap*5,0,bank*.25f);
            for(int i=0;i<2;i++)
            {
                float s=i==0?-1:1;
                shoulder[i].localRotation=Quaternion.Euler(0,s*folded*65,s*Mathf.Lerp(flap*55, -9,folded));
                elbow[i].localRotation=Quaternion.Euler(0,-s*folded*145,s*(1-folded)*(flap<0?flap*18:flap*9));
                wrist[i].localRotation=Quaternion.Euler(0,s*folded*150,s*(1-folded)*flap*19);
                float stride=Mathf.Sin(walk+(i==0?0:Mathf.PI))*24;
                thigh[i].localRotation=Quaternion.Euler(Mathf.Lerp(-54,stride,folded),0,0);
                ankle[i].localRotation=Quaternion.Euler(Mathf.Lerp(78,-stride*.75f,folded),0,0);
            }
        }
    }
}



