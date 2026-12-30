using UnityEngine;

namespace ABQ
{
    // Extends the existing GPU-faded road rubber path only for the Ducati's
    // spinning rear contact. The four-wheel Advance and all other callers are unchanged.
    internal sealed partial class TireTracks
    {
        bool bikeStamped;
        internal int BikeMarks {get;private set;}
        internal void AdvanceBikeBurnout(Vector3 point,Vector3 forward,float strength,bool grounded,float dt)
        {
            if(!rubber)return;
            float now=Time.time;
            if(expires>0)Expire(now);
            if(!grounded||strength<=.045f||dt>.32f)
            {
                // Do not sample a false world point after a crash/teleport.
                tires[2]=default;bikeStamped=false;return;
            }
            int previousSlot=slot, previousCount=count;
            if(!bikeStamped && strength>.18f)
            {
                // A stationary burnout deposits one actual footprint, not infinite
                // transparent layers. Placement is checked just like existing tracks.
                var start=point-forward*.13f;var end=point+forward*.13f;
                if(Ground(ref start,out var slopeA)&&Ground(ref end,out var slopeB))
                {
                    var edge=Vector3.Cross(Vector3.up,forward).normalized*halfWidth;
                    var startEdge=edge;startEdge.y=Vector3.Dot(startEdge,slopeA);
                    edge.y=Vector3.Dot(edge,slopeB);
                    var local=new Contact{active=true,point=start,edge=startEdge,strength=.75f};
                    Write(ref local,end,edge,.88f,now);bikeStamped=true;
                }
            }
            Sample(2,point,Mathf.Clamp01(strength),.45f,now);
            int added=(slot-previousSlot+pages.Length)%pages.Length*Capacity+count-previousCount;
            BikeMarks+=Mathf.Max(0,added);
            if(dirty)Flush(now);
        }
    }
}
