using UnityEngine;

namespace ABQ {
    // Measured shoulder-to-wrist endpoints, independent of handset orientation.
    // Convex radial interpolation alone is unsafe: the ear and reading rays can
    // straddle the shoulder, contracting through its minimum anatomical reach.
    internal static class PhoneContactMath {
        static Vector3 Unit(Vector3 v,Vector3 fallback) => v.sqrMagnitude>1e-8f?v.normalized:fallback;
        internal static Vector3 Wrist(Vector3 shoulder,Vector3 screen,Vector3 ear,float amount,
            float side,float upper,float lower) {
            var a=screen-shoulder;var b=ear-shoulder;
            float t=Mathf.Clamp01(amount);
            var guide=new Vector3(side*.48f,.12f,1).normalized;
            var ar=Unit(a,guide);var br=Unit(b,guide);
            var left=Vector3.Slerp(ar,guide,t);
            var right=Vector3.Slerp(guide,br,t);
            var ray=Unit(Vector3.Slerp(left,right,t),guide);
            // Retain the real grip-to-ear distance at the two endpoints,
            // adding a small clearance only while the hand is in transit.
            float bend=151.5f*Mathf.Deg2Rad;
            float min=Mathf.Sqrt(Mathf.Max(0,upper*upper+lower*lower+2*upper*lower*Mathf.Cos(bend)));
            float radius=Mathf.Lerp(a.magnitude,b.magnitude,t)+.025f*(4*t*(1-t));
            radius=Mathf.Clamp(radius,min+.002f,upper+lower-.001f);
            return shoulder+ray*radius;
        }
        // Forward elbow plane near the temporal receiver. Combined
        // with the angled grip, the native hinge keeps the elbow in front of
        // the shoulder instead of rotating the humerus over/behind the head.
        internal static Vector3 Pole(float side)=>new Vector3(side,-.10f,1f);
    }
}
