using UnityEngine;
namespace ABQ {
    // Walk.LateUpdate can still move a ragdoll/display pose or seated driver
    // after ordinary locomotion. Derive visual-only bones from that final pose.
    [DefaultExecutionOrder(9000),DisallowMultipleComponent]
    internal sealed class AnatomyLatePose : MonoBehaviour {
        internal Cast actor;
        AnimationDebugOverlay overlay;
        static readonly bool Requested=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqAnatomyEvidence")>=0
            || System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqAnatomyDiagnostics")>=0;
        int findOverlay;
        void LateUpdate(){
            if(!actor)return;
            using var anatomyPass=AnimationLabCost.Open(5);
            actor.CompleteAnatomicalPose(); // includes the cheap safety guard even with diagnostics closed
            if(!overlay && Time.frameCount>=findOverlay){overlay=GetComponent<AnimationDebugOverlay>();findOverlay=Time.frameCount+40;}
            if(Requested || (overlay&&overlay.Visible))actor.Anatomy?.ValidateFinal(Time.deltaTime);
        }
        void OnApplicationQuit(){if(actor)actor.Anatomy?.Validation.Flush();}
    }
}