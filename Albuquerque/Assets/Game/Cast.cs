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
        readonly List<(SkinnedMeshRenderer skin, int focus, int breath)> face = new(2);
        readonly ActingShapes walterActing = new ActingShapes(), jesseActing = new ActingShapes();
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
            walterActing.Bind(original);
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
                int focus = skin.sharedMesh.GetBlendShapeIndex("JPFocus");
                int breath = skin.sharedMesh.GetBlendShapeIndex("JPBreath");
                if (focus >= 0 && breath >= 0) face.Add((skin, focus, breath));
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
            jesseActing.Bind(actor.transform);
            jesse = surfaces;
            if (face.Count != 2) Debug.LogError("Missing Jesse skin or facial hair poses.", actor);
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
            PoseEyes(0,0);
            PoseFace(0,0);
            PoseAccent(0,0);
            PoseSecondary(0);
        }

        // Import-time native sculpted shapes. Facial-hair strands share the expression
        // displacement of the surface underneath; no per-frame mesh copy or mesh readback.
        sealed class ActingShapes
        {
            readonly List<(SkinnedMeshRenderer skin, int index, int id)> shape = new();
            static readonly string[] Names={"ActClose","ActLeft","ActRight","ActFocus","ActBreath",
                "ActPress","ActAsk","ActCordL","ActCordR"};
            internal void Bind(Transform rig)
            {
                foreach(var s in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if(!s.sharedMesh)continue;
                    for(int i=0;i<Names.Length;i++){
                        int k=s.sharedMesh.GetBlendShapeIndex(Names[i]);
                        if(k>=0)shape.Add((s,k,i));
                    }
                }
            }
            internal bool Eyes => shape.Exists(s=>s.id==0);
            internal void Pair(int id1,float v1,int id2,float v2,int id3=-1,float v3=0)
            {
                for(int i=0;i<shape.Count;i++)
                {
                    var s=shape[i];
                    float w=s.id==id1?v1:s.id==id2?v2:s.id==id3?v3:-1;
                    if(w<0f)continue;
                    float value=100f*Mathf.Clamp01(w);
                    if(Mathf.Abs(s.skin.GetBlendShapeWeight(s.index)-value)>.035f)
                        s.skin.SetBlendShapeWeight(s.index,value);
                }
            }
        }
        internal void PoseAccent(float press,float ask)
        {
            (IsJesse?jesseActing:walterActing).Pair(5,press,6,ask);
        }
        internal void PoseSecondary(float bias)
        {
            if(IsJesse)jesseActing.Pair(7,Mathf.Max(0,-bias),8,Mathf.Max(0,bias));
        }
        // The fixed corners of the eyelids keep the moving cornea under the lids.
        // The eye poses live on their own renderer and never touch the hand grip.
        internal bool PoseEyes(float closure, float direction)
        {
            if (!IsJesse)
            {
                float e=direction*(1f-Mathf.SmoothStep(0f,1f,closure));
                walterActing.Pair(0,closure,1,Mathf.Max(0,-e),2,Mathf.Max(0,e));
                return walterActing.Eyes;
            }
            if (!eyes) return false;
            eyes.SetBlendShapeWeight(blink, 100 * Mathf.Clamp01(closure));
            eyes.SetBlendShapeWeight(left, 100 * Mathf.Clamp01(direction));
            eyes.SetBlendShapeWeight(right, 100 * Mathf.Clamp01(-direction));
            return true;
        }

        // Apply the same two weights on the skin and on the independent hairs.
        internal void PoseFace(float focus, float breath)
        {
            if (!IsJesse) { walterActing.Pair(3,focus,4,breath);return; }
            float browWeight = 100 * Mathf.Clamp01(focus);
            float breathWeight = 100 * Mathf.Clamp01(breath);
            foreach (var layer in face)
            {
                layer.skin.SetBlendShapeWeight(layer.focus, browWeight);
                layer.skin.SetBlendShapeWeight(layer.breath, breathWeight);
            }
        }

    }
}
