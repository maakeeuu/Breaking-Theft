using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // One controller, one live rig. Character changes only swap the visible skins.
    [DisallowMultipleComponent]
    internal sealed class Cast : MonoBehaviour
    {
        Renderer[] walter, jesse;
        internal bool IsJesse { get; private set; }

        void Awake()
        {
            // PauseMenu has already spawned the handset under the player. Keep it
            // outside either renderer set so the phone controls its own visibility.
            var original = transform.Find("Walter");
            var prefab = Resources.Load<GameObject>("NM/Jesse");
            if (!original || !prefab)
            {
                Debug.LogError("Cast requires the Walter child and Resources/NM/Jesse prefab.", this);
                return;
            }

            walter = original.GetComponentsInChildren<Renderer>(true);
            var joints = new Dictionary<string, Transform>(StringComparer.Ordinal);
            foreach (var bone in original.GetComponentsInChildren<Transform>(true))
                if (bone.name.StartsWith("WW_", StringComparison.Ordinal))
                    joints.Add(bone.name, bone);

            var actor = Instantiate(prefab, transform, false);
            actor.name = "Jesse";
            var surfaces = actor.GetComponentsInChildren<Renderer>(true);
            foreach (var surface in surfaces) surface.enabled = false;

            // Both FBX files use the same rest transforms. Retain the second
            // mesh's bind poses and bone order, replacing only the references.
            foreach (var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bones = skin.bones;
                for (int i = 0; i < bones.Length; ++i)
                {
                    if (!bones[i] || !joints.TryGetValue(bones[i].name, out var bone))
                    {
                        Debug.LogError($"Unmatched Jesse bone {i} on {skin.name}.", skin);
                        actor.transform.SetParent(null);
                        Destroy(actor);
                        return;
                    }
                    bones[i] = bone;
                }
                skin.bones = bones;
                skin.rootBone = skin.rootBone && joints.TryGetValue(skin.rootBone.name, out var root)
                    ? root : joints["WW_Hips"];
                skin.updateWhenOffscreen = true;
            }

            // WalterMotion also scans inactive children. The spare bind hierarchy
            // must never mask a live joint during its first Drive call.
            foreach (var node in actor.GetComponentsInChildren<Transform>(true))
            {
                node.gameObject.layer = original.gameObject.layer;
                if (node.name.StartsWith("WW_", StringComparison.Ordinal))
                    node.name = "Bind_" + node.name;
            }
            jesse = surfaces;
        }

        internal void SwitchTo(bool jesse)
        {
            if (IsJesse == jesse || this.jesse == null) return;
            foreach (var surface in walter) surface.enabled = !jesse;
            foreach (var surface in this.jesse) surface.enabled = jesse;
            IsJesse = jesse;
        }
    }
}
