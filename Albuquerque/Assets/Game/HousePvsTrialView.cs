using System;
using UnityEngine;

namespace ABQ
{
    // Attached exclusively to the experimental copied scene's gameplay camera. No runtime
    // registration hooks, door-state heuristics, renderer switches or quality changes.
    [DefaultExecutionOrder(32000)]
    [DisallowMultipleComponent]
    public sealed class HousePvsTrialView : MonoBehaviour
    {
        public static readonly Vector3 ViewCentre = new Vector3(7.5f,1f,-.5f);
        public static readonly Vector3 ViewSize = new Vector3(24f,6f,18f);
        Camera view;
        bool requested;
        Bounds usable;

        void Awake()
        {
            view=GetComponent<Camera>();
            requested=Array.IndexOf(Environment.GetCommandLineArgs(),"-abqPvsOn")>=0;
            usable=new Bounds(ViewCentre,ViewSize);
            Apply();
            Debug.Log("ABQ PVS trial requested="+requested+" active="+view.useOcclusionCulling);
        }
        void LateUpdate() => Apply();
        void Apply()
        {
            // Camera motion and turns are handled natively in THIS frame. Outside the tested
            // volume (e.g. driving into the distance), leave the normal frustum path untouched.
            bool enabledHere=requested && usable.Contains(view.transform.position);
            if (view.useOcclusionCulling!=enabledHere) view.useOcclusionCulling=enabledHere;
        }
    }
}
