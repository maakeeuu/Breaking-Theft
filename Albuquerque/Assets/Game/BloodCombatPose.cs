using UnityEngine;

namespace ABQ
{
    // Walk already owns the locomotion pass and AnatomyLatePose runs at 9000.
    // Resolve contact using this frame's final hand and weapon transforms.
    [DefaultExecutionOrder(40)]
    internal sealed class BloodCombatPose : MonoBehaviour
    {
        internal BloodCombat owner;
        void LateUpdate() => owner?.Pose();
    }
}
