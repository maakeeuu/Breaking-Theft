using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // Installed on the three mixed lights by the Windows scene build callback.
    // Outside their reach a settled room needs neither the six-face copy
    // into the dynamic atlas nor the extra pass over its moving casters.
    [DefaultExecutionOrder(1200)]
    public sealed class PiermontRoomShadows : MonoBehaviour
    {
        HDAdditionalLightData lamp;
        Walk walker;
        float reach;
        int previousHits;
        float activeUntil;
        readonly List<Caster> movable=new();

        sealed class Caster
        {
            public Renderer renderer;
            public Matrix4x4 pose;
            public bool active;
        }

        void Start()
        {
            lamp=GetComponent<HDAdditionalLightData>();
            walker=FindAnyObjectByType<Walk>();
            if(!lamp || !walker || lamp.shadowUpdateMode!=ShadowUpdateMode.OnDemand)
            {
                enabled=false;
                return;
            }
            reach=GetComponent<Light>().range;
            var centre=transform.position;
            // Bind after the gameplay window components are instantiated.
            // Include the entire swept volume of a slider or hinged door.
            foreach(var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if(r.staticShadowCaster || r.shadowCastingMode==ShadowCastingMode.Off)continue;
                if(r.bounds.SqrDistance(centre)>(reach+3)*(reach+3))continue;
                movable.Add(new Caster{renderer=r});
            }
            activeUntil=Time.unscaledTime+1;
            lamp.RequestShadowMapRendering();
        }

        void LateUpdate()
        {
            if(!walker || lamp.shadowUpdateMode!=ShadowUpdateMode.OnDemand)return;
            var centre=transform.position;
            // A carried item can reach beyond the player's root. Only blend
            // moving shadows when a caster can actually enter the light.
            float radius=reach+(lamp.alwaysDrawDynamicShadows?2.45f:1.75f);
            bool live=(walker.transform.position-centre).sqrMagnitude<radius*radius;
            int hits=walker.Weapon?.Hits??0;
            if(hits!=previousHits)activeUntil=Time.unscaledTime+2;
            previousHits=hits;
            if(!live)
            {
                foreach(var c in movable)
                {
                    var r=c.renderer;
                    bool active=r && r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy &&
                        r.bounds.SqrDistance(centre)<=(reach+.25f)*(reach+.25f);
                    if(active!=c.active || (active && (r is SkinnedMeshRenderer ||
                        !r.localToWorldMatrix.Equals(c.pose))))
                        activeUntil=Time.unscaledTime+.5f;
                    c.active=active;
                    if(active)c.pose=r.localToWorldMatrix;
                }
            }
            live|=Time.unscaledTime<activeUntil;
            if(lamp.alwaysDrawDynamicShadows==live)return;
            lamp.alwaysDrawDynamicShadows=live;
            // Both transitions need a full refresh. In the mixed case the
            // static cube must no longer contain the last moving silhouette.
            lamp.RequestShadowMapRendering();
            if(Probe.Active)Debug.Log($"PIERMONT LAMP {name} mixed={live} watched={movable.Count}");
        }
    }
}
