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
        SkinnedMeshRenderer eyes;
        int blink, left, right;
        float elapsed, nextBlink, nextLook, gaze, target;
        readonly System.Random rhythm = new System.Random();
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
                int lid = skin.sharedMesh.GetBlendShapeIndex("JPBlink");
                if (lid >= 0)
                {
                    eyes = skin;
                    blink = lid;
                    left = skin.sharedMesh.GetBlendShapeIndex("JPLookLeft");
                    right = skin.sharedMesh.GetBlendShapeIndex("JPLookRight");
                }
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
            if (!eyes || left < 0 || right < 0)
            {
                Debug.LogError("Missing Jesse eye poses.", actor);
                eyes = null;
            }
        }

        internal void SwitchTo(bool jesse)
        {
            if (IsJesse == jesse || this.jesse == null) return;
            foreach (var surface in walter) surface.enabled = !jesse;
            foreach (var surface in this.jesse) surface.enabled = jesse;
            IsJesse = jesse;
            if (!jesse) return;
            elapsed = gaze = target = 0;
            nextBlink = Range(1.7f, 4.1f);
            nextLook = Range(.5f, 1.4f);
            PoseEyes(0, 0);
        }

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)rhythm.NextDouble());

        // The fixed corners of the eyelids keep the moving cornea under the lids.
        // The eye poses live on their own renderer and never touch the hand grip.
        internal bool PoseEyes(float closure, float direction)
        {
            if (!eyes || !IsJesse) return false;
            eyes.SetBlendShapeWeight(blink, 100 * Mathf.Clamp01(closure));
            eyes.SetBlendShapeWeight(left, 100 * Mathf.Clamp01(direction));
            eyes.SetBlendShapeWeight(right, 100 * Mathf.Clamp01(-direction));
            return true;
        }

        void LateUpdate()
        {
            if (!IsJesse || !eyes || Time.deltaTime <= 0 || Probe.CapturingHead) return;
            elapsed += Time.deltaTime;
            if (elapsed >= nextLook)
            {
                target = Mathf.Abs(target) > .3f ? Range(-.09f, .09f) : Range(-.65f, .65f);
                nextLook = elapsed + Range(.48f, 2.2f);
            }
            gaze = Mathf.MoveTowards(gaze, target, 8f * Time.deltaTime);

            // Faster downward stroke, brief lid contact, slower reopening.
            float t = elapsed - nextBlink;
            float amount = t < .085f ? Mathf.SmoothStep(0, 1, t / .085f)
                : Mathf.SmoothStep(1, 0, (t - .11f) / .145f);
            if (t >= .255f) nextBlink = elapsed + Range(2.4f, 6.2f);
            PoseEyes(amount, gaze);
        }
    }
}
