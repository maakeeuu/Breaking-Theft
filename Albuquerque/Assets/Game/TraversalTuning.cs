using System;
using UnityEngine;

namespace ABQ
{
    // One small editable project resource; fallback values are the verified
    // authored profile. Invalid data fails closed to defaults, not sky-climbing.
    [Serializable] internal sealed class TraversalTuning
    {
        public float walterReachExtra=.61f,jesseReachExtra=.70f;
        public float walterAbsoluteReach=2.43f,jesseAbsoluteReach=2.54f;
        public float walterTimeScale=1.08f,jesseTimeScale=.94f;
        public float clearanceMargin=.075f, crestClearance=.075f, stepClearance=.045f;
        public float highCrossingExtra=.32f,maximumDuration=4.15f;
        public float[] duration={.67f,.92f,1.18f,1.82f,2.28f,2.88f,3.36f};
        static TraversalTuning current;
        internal static TraversalTuning Current
        {
            get
            {
                if(current!=null)return current;
                current=new TraversalTuning();
                var text=Resources.Load<TextAsset>("TraversalSettings");
                if(!text)return current;
                try
                {
                    var proposed=JsonUtility.FromJson<TraversalTuning>(text.text);
                    if(proposed!=null&&proposed.Valid())current=proposed;
                    else Debug.LogWarning("TraversalSettings invalid; using safe authored values.");
                }
                catch(Exception e){Debug.LogWarning("TraversalSettings unreadable: "+e.Message);}
                return current;
            }
        }
        static bool Between(float n,float min,float max)=>float.IsFinite(n)&&n>=min&&n<=max;
        bool Valid()
        {
            if(duration==null||duration.Length!=7||!Between(walterReachExtra,.20f,.75f)||!Between(jesseReachExtra,.20f,.80f)||
               !Between(walterAbsoluteReach,1.8f,2.60f)||!Between(jesseAbsoluteReach,1.8f,2.60f)||
               !Between(walterTimeScale,.9f,1.25f)||!Between(jesseTimeScale,.85f,1.15f)||
               !Between(clearanceMargin,.035f,.19f)||!Between(crestClearance,.035f,.15f)||!Between(stepClearance,.025f,.10f)||
               !Between(highCrossingExtra,.15f,.6f)||!Between(maximumDuration,3.5f,4.7f))return false;
            for(int i=0;i<duration.Length;i++)if(!Between(duration[i],.45f,4f)||(i>0&&duration[i]<duration[i-1]))return false;
            return true;
        }
    }
}