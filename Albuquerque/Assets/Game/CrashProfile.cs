using UnityEngine;

namespace ABQ
{
    internal static class CrashProfile
    {
        // The closest point to the centre of a box misses its leading
        // corner on an oblique approach. Keep the target point along a
        // parallel face, but move toward the support corner as it turns.
        internal static Vector3 Contact(Vector3 centre,Vector3 half,Quaternion pose,Vector3 normal,Vector3 near)
        {
            var inv=Quaternion.Inverse(pose);
            var n=inv*normal;
            var p=inv*(near-centre);
            for(int i=0;i<3;i++)
            {
                float anchor=Mathf.Clamp(p[i],-half[i],half[i]);
                float edge=-Mathf.Sign(n[i])*half[i];
                float gap=Mathf.Abs((edge-anchor)*n[i]);
                p[i]=Mathf.Lerp(anchor,edge,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.002f,.055f,gap)));
            }
            return centre+pose*p;
        }

        // A wall takes none of the vehicle's change of speed. A lighter
        // vehicle meeting the coach yields more than the coach does.
        internal static float Dose(float closing,float kg,float otherKg)=>
            otherKg<=0?closing:closing*Mathf.Min(1.36f,2*otherKg/(kg+otherKg));

        // Localised panel compression, an uneven fold either side of the
        // contact, and its analytic gradient for split normals and tangents.
        internal static float Displace(Vector3 delta,Vector3 inward,float severity,Vector3 tangent,out Vector3 gradient)
        {
            gradient=Vector3.zero;
            float radius=.43f+.59f*severity;
            if(delta.sqrMagnitude>radius*radius*2.56f)return 0;
            float slip=Mathf.Clamp01(tangent.magnitude);
            var along=slip>.001f?tangent.normalized:Vector3.Cross(inward,Vector3.up).normalized;
            if(along.sqrMagnitude<.01f)along=Vector3.right;
            var across=Vector3.Cross(inward,along);
            float a=radius*(1+.56f*slip),b=radius*(.86f-.23f*slip),c=radius*.79f;
            float x=Vector3.Dot(delta,along)/a,y=Vector3.Dot(delta,across)/b,z=Vector3.Dot(delta,inward)/c;
            float w=1-x*x-y*y-z*z;
            if(w<=0)return 0;
            float peak=(.050f+.260f*severity)*(1-.23f*slip);
            // A rounded, slightly skewed crease rather than a spherical crater.
            float line=13*y+3*x+1.6f*x*x;
            float ridge=1/(1+line*line);
            float fold=.78f+.22f*ridge;
            float slope=-.44f*line*ridge*ridge;
            gradient=peak*w*(-4*fold*(along*(x/a)+across*(y/b)+inward*(z/c))+
                w*slope*((3+3.2f*x)/a*along+13/b*across));
            return peak*w*w*fold;
        }

        internal static Vector3 RubDirection(Vector3 velocity,Vector3 normal)
        {
            var sliding=Vector3.ProjectOnPlane(velocity,normal);
            return sliding.normalized*Mathf.InverseLerp(1.5f,14,sliding.magnitude);
        }
    }
}

