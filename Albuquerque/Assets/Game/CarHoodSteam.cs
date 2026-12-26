using UnityEngine;

namespace ABQ
{
    internal sealed partial class CarExhaustVfx
    {
        bool isHoodPool;
        float leakTime,leakSide,leakBudget;
        internal bool HoodActive=>leakTime>0f;

        // A separate lazily allocated pool; never move or replace rear exhaust.
        internal void Leak(float side,float strength)
        {
            if(!isHoodPool)
            {
                string label=vehicleLabel+" hood steam";
                root.name=label;mesh.name=label+" billboards";
                if(material)material.name=label;
                isHoodPool=true;
            }
            leakSide=side;leakTime=Mathf.Max(leakTime,Mathf.Lerp(15f,30f,strength));
            leakBudget=Mathf.Max(leakBudget,1);
        }

        internal void TickHood(float dt,Vector3 carVelocity)
        {
            if(dt<=0 || !body || (leakTime<=0 && count==0))return;
            if(leakTime>0f)
            {
                float activeElapsed=Mathf.Min(dt,leakTime);
                leakTime=Mathf.Max(0,leakTime-dt);
                leakBudget+=activeElapsed*Mathf.Lerp(.55f,2.4f,Mathf.Clamp01(leakTime/12f));
                while(leakBudget>=1f && count<Capacity)
                {
                    leakBudget-=1f;
                    Vector3 local=hoodOutlets==null?new Vector3(leakSide*.75f,1.015f,1.70f+Roll(random,-.04f,.04f)):
                        hoodOutlets[leakSide<0?0:1]+Vector3.forward*Roll(random,-.04f,.04f);
                    puffs[count++]=new Puff {
                        point=body.TransformPoint(local),
                        velocity=carVelocity*.55f+body.up*Roll(random,.31f,.52f)+body.right*Roll(random,-.07f,.07f),
                        color=new Color(.65f,.67f,.66f,Roll(random,.11f,.17f)),
                        size=Roll(random,.07f,.12f),lifetime=Roll(random,.85f,1.35f),
                        angle=Roll(random,-Mathf.PI,Mathf.PI),angular=Roll(random,-.6f,.6f)
                    };
                }
                if(count==Capacity)leakBudget=Mathf.Repeat(leakBudget,1f);
            }
            Advance(dt);
        }

        internal void RepairHood(){leakTime=leakBudget=0;}
    }
}
