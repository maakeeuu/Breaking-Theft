using UnityEngine;

// Runtime-only bounded enabling: off from across town, nearby authored fixtures activated without allocating shadowmaps.
[DisallowMultipleComponent]
public sealed class SchoolPracticalLights : MonoBehaviour
{
    public Light[] fixtures;
    const int Budget=18;
    readonly int[] best=new int[Budget];
    readonly float[] scores=new float[Budget];
    float nextUpdate;
    Camera viewer;
    public int ActiveFixtureCount {get;private set;}
    void OnEnable(){nextUpdate=0;Update();}
    void OnDisable(){if(fixtures!=null)foreach(var l in fixtures)if(l)l.enabled=false;ActiveFixtureCount=0;}
    void Update()
    {
        if(Time.unscaledTime<nextUpdate)return;nextUpdate=Time.unscaledTime+.28f;
        if(!viewer || !viewer.isActiveAndEnabled)viewer=Camera.main;
        if(viewer)Refresh(viewer.transform);
    }
    public void Refresh(Transform viewpoint)
    {
        if(!viewpoint||fixtures==null)return;
        Vector3 eye=viewpoint.position;Vector3 facing=viewpoint.forward;
        if((eye-transform.position).sqrMagnitude>125f*125f){
            if(ActiveFixtureCount>0){for(int i=0;i<fixtures.Length;i++)fixtures[i].enabled=false;ActiveFixtureCount=0;}
            return;
        }
        for(int j=0;j<Budget;j++){scores[j]=float.MaxValue;best[j]=-1;}
        for(int i=0;i<fixtures.Length;i++)
        {
            var l=fixtures[i];if(!l)continue;
            Vector3 delta=l.transform.position-eye;float d2=delta.sqrMagnitude;
            float radius=l.range+19;if(d2>radius*radius)continue;
            // Do not light the viewed floor through upper-floor ceilings or sink into floors from below.
            if(delta.y < -2.35f || (l.transform.parent.name=="Upper-floor practicals"&&delta.y>5.6f))continue;
            float score=d2 * (Vector3.Dot(facing,delta)<0?1.32f:1f) * (l.enabled?.96f:1f);
            int k=Budget-1;if(score>=scores[k])continue;
            while(k>0&&score<scores[k-1]){scores[k]=scores[k-1];best[k]=best[k-1];k--;}
            scores[k]=score;best[k]=i;
        }
        int count=0;
        for(int i=0;i<fixtures.Length;i++){var l=fixtures[i];if(!l)continue;bool on=false;for(int j=0;j<Budget;j++)if(best[j]==i){on=true;break;}if(l.enabled!=on)l.enabled=on;if(on)count++;}
        ActiveFixtureCount=count;
    }
}
