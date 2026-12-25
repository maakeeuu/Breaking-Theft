using UnityEngine;
namespace ABQ {
    // Walk.LateUpdate can still move a ragdoll/display pose or seated driver
    // after ordinary locomotion. Derive visual-only bones from that final pose.
    [DefaultExecutionOrder(9000),DisallowMultipleComponent]
    internal sealed class AnatomyLatePose : MonoBehaviour {
        internal Cast actor;
        void LateUpdate(){if(actor)actor.CompleteAnatomicalPose();}
    }
}