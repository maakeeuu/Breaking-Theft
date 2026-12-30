using UnityEngine;
namespace ABQ
{
    // Baked from the real top cushion and the authored facing marker. No polling.
    [DisallowMultipleComponent] public sealed class PollosSeat : MonoBehaviour
    {
        [SerializeField] Vector3 localCushion, localFacing;
        [SerializeField] float depth;
        public float Depth=>depth;
        public Vector3 Cushion=>transform.TransformPoint(localCushion);
        public Vector3 Direction=>Vector3.ProjectOnPlane(transform.TransformDirection(localFacing),Vector3.up).normalized;
        public void Configure(Vector3 centre,Vector3 forward,float seatDepth)
        {
            localCushion=transform.InverseTransformPoint(centre);
            localFacing=transform.InverseTransformDirection(forward.normalized);
            depth=seatDepth;
        }
    }
}