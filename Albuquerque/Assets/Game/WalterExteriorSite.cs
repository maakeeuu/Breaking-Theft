using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    // Legacy batches share materials with neighboring lots. Only explicit whole-row
    // renderer/query names and bounds-verified old movement boxes are disabled here.
    // Mixed rows are filtered at the source archive, preserving all unrelated geometry.
    public sealed class WalterExteriorSite:MonoBehaviour
    {
        [Serializable] public sealed class LegacyBox {public string name;public Vector3 center,size;}
        [Serializable] public sealed class LegacyManifest
        {public int version;public string[] changedMeshRecords,disableRenderers;public LegacyBox[] disableColliders;}
        [SerializeField] LegacyManifest legacy;
        readonly List<Renderer> hidden=new();readonly List<Collider> disabled=new();
        public int ReplacedRenderers=>hidden.Count;public int ReplacedColliders=>disabled.Count;
        public void Configure(LegacyManifest manifest)=>legacy=manifest;
        void Awake()
        {
            if(legacy==null||legacy.version!=1){Debug.LogError("Walter exterior: invalid replacement manifest");return;}
            var renderers=FindObjectsByType<MeshRenderer>();var colliders=FindObjectsByType<Collider>();
            var oldRenderers=new List<Renderer>();var oldColliders=new List<Collider>();
            foreach(string name in legacy.disableRenderers??Array.Empty<string>())
            {
                if(string.IsNullOrEmpty(name)||!(name.StartsWith("Street__",StringComparison.Ordinal)||name.StartsWith("Backyard__",StringComparison.Ordinal)))
                {Debug.LogError("Walter exterior: refusing non-exterior renderer "+name);return;}
                var matches=renderers.Where(r=>r.name==name&&r.enabled&&!r.transform.IsChildOf(transform)).ToArray();
                var queries=colliders.Where(c=>c.name==name&&c.gameObject.layer==Revolver.TargetLayer&&c.enabled&&!c.transform.IsChildOf(transform)).ToArray();
                if(matches.Length!=1||queries.Length!=1){Debug.LogError($"Walter exterior: expected one renderer/query pair {name}, got {matches.Length}/{queries.Length}");return;}
                oldRenderers.Add(matches[0]);oldColliders.Add(queries[0]);
            }
            foreach(var box in legacy.disableColliders??Array.Empty<LegacyBox>())
            {
                if(box==null||!(box.name=="Overhead yard tree"||box.name=="Overhead front shrubs"||box.name=="Window shrubs"))
                {Debug.LogError("Walter exterior: refusing non-plot movement collider");return;}
                var matches=colliders.OfType<BoxCollider>().Where(c=>c.name==box.name&&c.enabled&&c.gameObject.layer==0&&
                    !c.transform.IsChildOf(transform)&&Vector3.Distance(c.bounds.center,box.center)<.015f&&Vector3.Distance(c.bounds.size,box.size)<.02f).ToArray();
                if(matches.Length!=1){Debug.LogError("Walter exterior: legacy box differs from surveyed bounds "+box.name+" "+box.center);return;}
                oldColliders.Add(matches[0]);
            }
            // Validate every exact match before changing anything. Never leave a partial replacement.
            if(oldRenderers.Distinct().Count()!=oldRenderers.Count||oldColliders.Distinct().Count()!=oldColliders.Count)
            {Debug.LogError("Walter exterior: duplicate replacement bindings");return;}
            foreach(var r in oldRenderers){r.enabled=false;hidden.Add(r);}
            foreach(var c in oldColliders){c.enabled=false;disabled.Add(c);}
            Physics.SyncTransforms();
            Debug.Log($"WALTER EXTERIOR applied: {hidden.Count} exact old renderers, {disabled.Count} exact query/movement colliders; other legacy geometry unchanged.");
        }
        void OnDestroy()
        {
            foreach(var r in hidden)if(r)r.enabled=true;
            foreach(var c in disabled)if(c)c.enabled=true;
        }
    }
}
