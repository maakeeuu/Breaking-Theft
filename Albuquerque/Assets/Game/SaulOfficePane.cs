using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // Baked directly onto a single pane's shot proxy. Nothing is selected by
    // material, proximity, renderer bounds or a shared parent (including a door).
    [DisallowMultipleComponent]
    public sealed class SaulOfficePane : MonoBehaviour
    {
        [SerializeField] BoxCollider query;
        [SerializeField] MeshRenderer glass;
        [SerializeField] Collider movement;
        [SerializeField] MeshRenderer[] lettering = Array.Empty<MeshRenderer>();
        public BoxCollider Query => query;
        public MeshRenderer Glass => glass;
        public Collider Movement => movement;
        public IReadOnlyList<MeshRenderer> Lettering => lettering;
        public bool IsBroken { get; private set; }

        public void Configure(BoxCollider queryBox, MeshRenderer glass, Collider movementPane, MeshRenderer[] lettering)
        {
            if (!queryBox || queryBox.gameObject != gameObject || gameObject.layer != Revolver.TargetLayer ||
                queryBox.isTrigger || !glass || !movementPane || movementPane == queryBox ||
                movementPane.gameObject.layer == Revolver.TargetLayer)
                throw new ArgumentException("Expected one office glazing section, its movement slab and a separate shot proxy.");
            query = queryBox;
            this.glass = glass;
            movement = movementPane;
            this.lettering = lettering ?? Array.Empty<MeshRenderer>();
        }

        // Called for the nearest actual contact only. Both physical sides map
        // to the same slab. Opaque frame, jambs, hinge and siblings stay live.
        internal bool Shatter(Collider struck)
        {
            if (IsBroken || struck != query || !query || !query.enabled || !glass || !movement) return false;
            IsBroken = true;
            query.enabled = false;
            movement.enabled = false;
            glass.enabled = false;
            foreach (var ink in lettering) if (ink) ink.enabled = false;
            return true;
        }

        internal MesaGlassBurst.Template ShardShape()
        {
            // Bake can orient a box along any of its axes. The two broad sides
            // define the fracture template in the current query's local space.
            Vector3 e = query.size * .5f, c = query.center;
            int thin = e.x <= e.y && e.x <= e.z ? 0 : e.y <= e.z ? 1 : 2;
            var u = Vector3.zero; var v = Vector3.zero;
            int a = (thin + 1) % 3, b = (thin + 2) % 3;
            u[a] = e[a]; v[b] = e[b];
            Vector3 n = Vector3.Cross(u,v).normalized;
            return new MesaGlassBurst.Template(new List<Vector3>{c-u-v,c+u-v,c+u+v,c-u+v},
                new[]{0,1,2,0,2,3},new[]{0,0},0,new[]{n,n,n,n},
                new[]{Vector2.zero, Vector2.right, Vector2.one, Vector2.up});
        }
    }

    // Same bounded debris and audio as the game's other glazing. No per-frame
    // scene scans and no spawned physics objects; allocate only on an office hit.
    internal sealed class SaulOfficeGlass : IDisposable
    {
        readonly MesaGlassBurst[] bursts = new MesaGlassBurst[2];
        AudioClip chime;
        internal int Broken { get; private set; }

        internal bool TryBreak(RaycastHit hit, Vector3 incoming)
        {
            var c = hit.collider;
            if (!c || !c.TryGetComponent<SaulOfficePane>(out var pane) || !pane.Shatter(c)) return false;
            int slot = Broken++ % bursts.Length;
            if (!bursts[slot]) { bursts[slot] = MesaGlassBurst.Make(); bursts[slot].name = "Office glass fragments"; }
            if (!chime) chime = MesaGlassBurst.MakeChime();
            bursts[slot].Launch(pane.ShardShape(), pane.Query.transform, pane.Glass, hit.point, incoming, Vector3.zero, chime);
            return true;
        }

        public void Dispose()
        {
            foreach (var b in bursts) if (b) b.Dispose();
            if (chime) Object.Destroy(chime);
        }
    }
}
