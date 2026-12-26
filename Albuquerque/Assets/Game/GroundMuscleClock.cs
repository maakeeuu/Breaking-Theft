using System;
using UnityEngine;
namespace ABQ
{
    // One fixed-step owner only while a pedestrian ragdoll is active.
    [AddComponentMenu("")]
    internal sealed class GroundMuscleClock:MonoBehaviour
    {
        internal DriverFall Fall;
        static GroundMuscleClock owner;
        const float Fine=.005f;
        float old,leased;double start,wall,intermediate,settledSince;int fineTicks,transitionTicks;
        bool owns=>ReferenceEquals(owner,this);
        internal void TryEnter(){
            if(owner || Fall==null || !Fall.MayRefineImpact || Mathf.Abs(Time.timeScale-1f)>.0001f)return;
            float baseStep=Time.fixedDeltaTime;
            // Do not appropriate a custom clock, crash slow-motion, or a finer simulation.
            if(Mathf.Abs(baseStep-.020f)>.0001f)return;
            float down=-Fall.LastLaunch.y;
            if(down<6f || !float.IsFinite(Fall.LaunchGroundClearance) ||
                BodyImpactMath.TimeToSupport(Mathf.Max(0,Fall.LaunchGroundClearance),down,-Physics.gravity.y)>.18f)return;
            old=baseStep;start=Time.fixedTimeAsDouble;wall=Time.realtimeSinceStartupAsDouble;intermediate=settledSince=-1;
            owner=this;leased=Fine;Time.fixedDeltaTime=leased;
            if(Probe.Active)Debug.Log(FormattableString.Invariant($"PHASEIII_PHYSICAL_TIMESTEP enter baseline={old:F6} leased={leased:F6} vertical={-down:F3} clearance={Fall.LaunchGroundClearance:F4}"));
        }
        internal void Release(string reason){
            if(!owns)return;
            // Preserve a new owner's deliberately changed interval. Release is idempotent.
            bool unchanged=Mathf.Abs(Time.fixedDeltaTime-leased)<.000001f;
            if(unchanged)Time.fixedDeltaTime=old;
            owner=null;
            if(Probe.Active)Debug.Log(FormattableString.Invariant($"PHASEIII_PHYSICAL_TIMESTEP exit reason={reason} restored={unchanged} interval={Time.fixedDeltaTime:F6} fixed_s={Time.fixedTimeAsDouble-start:F4} wall_s={Time.realtimeSinceStartupAsDouble-wall:F4} fineTicks={fineTicks} transitionTicks={transitionTicks} firstLoaded_s={(Fall!=null?Fall.FirstGroundAge:-1):F4}"));
        }
        void CheckOwner(){
            if(!owns)return;
            if(Mathf.Abs(Time.fixedDeltaTime-leased)>.000001f){Release("new-owner");return;}
            if(Fall==null || !Fall.MayRefineImpact || Mathf.Abs(Time.timeScale-1f)>.0001f){Release("inactive");return;}
            if(Time.realtimeSinceStartupAsDouble-wall>2.6){Release("wall-cap");}
        }
        void Update(){if(owns)CheckOwner();} // still runs when scaled FixedUpdate is paused
        void FixedUpdate(){
            try{
                if(owns){CheckOwner();if(owns){
                    double elapsed=Time.fixedTimeAsDouble-start;
                    bool quiet=Fall.ImpactLoadSettled;
                    if(!quiet)settledSince=-1;else if(settledSince<0)settledSince=elapsed;
                    if(intermediate>=0){
                        transitionTicks++;
                        if(elapsed>=1.23)Release("sim-cap");
                        else if(elapsed-intermediate>=.10 && quiet && elapsed-settledSince>=.075)Release("supported");
                    }else{
                        fineTicks++;
                        // A foot strike can slow the COM while the unsupported trunk is still
                        // pivoting onto the arms/head. Wait for actual central/hand support
                        // AND settled relative leg/body angular speeds, not vertical speed alone.
                        if((quiet && elapsed-settledSince>=.075) || elapsed>=1.10){
                            settledSince=quiet?elapsed:-1;intermediate=elapsed;leased=old*.5f;Time.fixedDeltaTime=leased;
                        }
                    }
                }}
                if(Fall==null)return;
                Fall.DriveGroundMuscles();Fall.FootFrameAudit?.Lab.AfterCommands();
            }catch{Release("exception");throw;}
        }
        void OnDisable()=>Release("disabled");
        void OnDestroy()=>Release("destroyed");
        void OnApplicationQuit()=>Release("quit");
    }
}
