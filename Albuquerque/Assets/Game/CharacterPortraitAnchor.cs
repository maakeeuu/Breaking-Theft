using UnityEngine;
namespace ABQ
{
    // Framing only, attached solely by the opt-in character performance capture.
    [DefaultExecutionOrder(32000)]
    internal sealed class CharacterPortraitAnchor:MonoBehaviour
    {
        internal Transform actor;internal Camera cam;internal float height=1.665f;internal bool wide;
        void LateUpdate()
        {
            if(!actor||!cam)return;
            var eye=actor.TransformPoint(new Vector3(0,wide?1.38f:height,.047f));
            var front=actor.rotation*Quaternion.Euler(-2,wide?19:3,0)*Vector3.forward;
            cam.fieldOfView=wide?38:29;
            transform.SetPositionAndRotation(eye+front*(wide?1.65f:.65f),Quaternion.LookRotation(-front,Vector3.up));
        }
    }
}
