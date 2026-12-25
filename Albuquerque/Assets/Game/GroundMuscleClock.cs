using UnityEngine;
namespace ABQ
{
    // One fixed-step owner only while a pedestrian ragdoll is active.
    [AddComponentMenu("")]
    internal sealed class GroundMuscleClock:MonoBehaviour
    {
        internal DriverFall Fall;
        void FixedUpdate()=>Fall?.DriveGroundMuscles();
    }
}
