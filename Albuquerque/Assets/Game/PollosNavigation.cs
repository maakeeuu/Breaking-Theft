using UnityEngine;
using UnityEngine.AI;

namespace ABQ
{
    // One small pre-baked site-local navigation asset, transformed with the
    // restaurant instance. No runtime source collection, build or NPC driver.
    [DisallowMultipleComponent]
    public sealed class PollosNavigation : MonoBehaviour
    {
        [SerializeField] NavMeshData data;
        NavMeshDataInstance instance;
        bool started;
        public void Configure(NavMeshData nav){data=nav;}
        // Install instantiates first, then sets the site transform. Start runs
        // after that positioning, unlike the initial OnEnable/Awake callback.
        void Start(){started=true;Register();}
        void OnEnable(){if(started)Register();}
        void Register()
        {
            if(Application.isPlaying&&data&&!instance.valid)
                instance=NavMesh.AddNavMeshData(data,transform.position,transform.rotation);
        }
        void OnDisable(){if(instance.valid)instance.Remove();instance=default;}
        public bool ValidateWorldPath(Vector3 start,Vector3 goal,out string detail)
        {
            detail="local navigation not registered";
            if(!instance.valid)return false;
            var filter=new NavMeshQueryFilter{agentTypeID=0,areaMask=1<<0};
            bool a=NavMesh.SamplePosition(start,out var from,.48f,filter);
            bool b=NavMesh.SamplePosition(goal,out var to,.48f,filter);
            if(!a||!b || (from.position-start).sqrMagnitude>.23f || (to.position-goal).sqrMagnitude>.23f)
            {detail=$"world samples start={a} office={b}";return false;}
            var path=new NavMeshPath();
            bool found=NavMesh.CalculatePath(from.position,to.position,filter,path);
            var corners=path.corners;
            float metres=0;for(int i=1;i<corners.Length;i++)metres+=Vector3.Distance(corners[i],corners[i-1]);
            detail=$"world samples start={from.position:F3} office={to.position:F3}, {corners.Length} corners, {metres:F2} m, {path.status}";
            return found&&path.status==NavMeshPathStatus.PathComplete&&corners.Length>1&&
                   (corners[corners.Length-1]-to.position).sqrMagnitude<.04f;
        }
    }
}
