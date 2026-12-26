using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    public sealed partial class DynamicEnvironment
    {
        // Keep the build's native leaf partitions and light probes. Only the
        // small branches and foliage move. Trunks retain the authored roots.
        readonly List<(Transform part,Vector3 rest,float gain,float phase)> crowns=new();
        float windTime;

        static float Flex(string name)
        {
            if(name.StartsWith("Street__FtLeaf",System.StringComparison.Ordinal))return 1;
            return name switch
            {
                "Street__FtTwig"=>.34f,
                "Street__FtNeedle" or "Street__FtShade"=>.68f,
                "Backyard__YOlive"=>.38f, "Backyard__YGreen"=>.56f,
                "Backyard__YBrush"=>.69f, "Backyard__YLime"=>.83f,
                _=>0
            };
        }
#if UNITY_EDITOR
        public static bool Moves(string name)=>Flex(name)>0;
#endif
        void FindCrowns()
        {
            foreach(var r in Object.FindObjectsByType<MeshRenderer>())
            {
                float gain=Flex(r.name);
                if(gain<=0 || r.isPartOfStaticBatch)continue;
                crowns.Add((r.transform,r.transform.localPosition,gain,r.bounds.center.x*.087f+r.bounds.center.z*.112f));
            }
        }

        void Sway(Vector3 p,float dt)
        {
            if(Mathf.Abs(p.x)>165 || Mathf.Abs(p.z)>165)return;
            windTime=Mathf.Repeat(windTime+dt,Mathf.PI*200);
            float t=windTime;
            var wind=WindVector;
            Vector3 cross=new(-wind.z,0,wind.x);
            foreach(var (part,rest,gain,phase) in crowns)
            {
                float sway=.045f+.046f*Mathf.Sin(2.36f*t+phase)+.018f*Mathf.Sin(4.63f*t-phase);
                float ripple=.010f*Mathf.Sin(8.42f*t+gain*4+phase);
                var offset=(wind*(sway+ripple)+cross*(.022f*Mathf.Sin(2.82f*t+phase)+ripple))*gain;
                offset.y=-.065f*offset.magnitude;
                part.localPosition=rest+(part.parent?part.parent.InverseTransformVector(offset):offset);
            }
        }
    }
}
