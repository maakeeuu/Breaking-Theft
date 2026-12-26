using System;
using UnityEngine;

namespace ABQ
{
    // Baked from the actual imported shoe meshes in Unity's active bind frame.
    [Serializable]
    public struct NpcFootContact
    {
        public float sole, front, back;
        public bool Valid => sole>.025f && sole<.20f && front>.035f && front<.38f && back<-.015f && back>-.20f;
    }

    /// <summary>Immutable authoring data for a standalone NPC preview rig.</summary>
    [DisallowMultipleComponent]
    public sealed class NpcRigDefinition : MonoBehaviour
    {
        public float height=1.75f;
        public NpcFootContact left, right;
        public Texture2D portrait;
        public bool Valid=>height>1.45f && height<2.10f && left.Valid && right.Valid;
        public static bool BlinkShape(string name)=>!string.IsNullOrEmpty(name) &&
            (name.EndsWith("NPC_Blink",StringComparison.OrdinalIgnoreCase) ||
             name.EndsWith("Blink_L",StringComparison.OrdinalIgnoreCase) ||
             name.EndsWith("Blink_R",StringComparison.OrdinalIgnoreCase));
    }
}
