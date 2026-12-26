#if UNITY_EDITOR
using System;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ABQ
{
    public static class WindowVaultCheck
    {
        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Run in a separate batch editor");
            EditorSceneManager.OpenScene("Assets/WhiteResidence.unity");
            UnityEngine.Object.FindFirstObjectByType<Walk>().CheckWindowPath();
        }
    }

    public sealed partial class Walk
    {
        internal void CheckWindowPath()
        {
            body=GetComponent<CharacterController>();
            motion=GetComponent<WalterMotion>();
            var asset=Resources.Load<GameObject>("NM/HousePanes");
            var pane=Array.Find(asset.GetComponentsInChildren<MeshFilter>(true),f=>f.name=="BronzeGlass@DiningWest_A");
            if(!pane)throw new Exception("Missing DiningWest_A");
            var b=pane.sharedMesh.bounds;
            var proxy=new GameObject("HouseWindow_DiningWest_A"){layer=Revolver.TargetLayer}.AddComponent<BoxCollider>();
            proxy.center=b.center;proxy.size=b.size;
            RememberWindow(proxy,b);
            if(openings.Count!=0)throw new Exception("Intact pane accepted");
            proxy.enabled=false;
            RememberWindow(proxy,b);
            if(openings.Count!=1)throw new Exception("Broken pane rejected "+b);
            Physics.SyncTransforms();
            var inside=new Vector3(b.center.x+.65f,.146f,b.center.z);
            if(!FindWindowPath(openings[0],inside,Vector3.left,out var path) || !path.wall)
                throw new Exception("Missing outbound path "+b);
            if(!FindWindowPath(openings[0],path.finish,Vector3.right,out var back) || back.wall!=path.wall)
                throw new Exception("Missing return path "+path.finish);
            var barrier=new GameObject("Blocked landing").AddComponent<BoxCollider>();
            barrier.transform.position=path.finish+Vector3.up;
            Physics.SyncTransforms();
            if(FindWindowPath(openings[0],inside,Vector3.left,out _))throw new Exception("Blocked landing accepted");
            barrier.enabled=false;
            body.enabled=false;
            var head=Array.Find(GetComponentsInChildren<Transform>(true),t=>t.name=="WW_Head");
            foreach(var route in new[]{path,back})
            {
                crossing=route;
                crossing.rotation=Quaternion.LookRotation(route.forward);
                float load=0,peak=0,error=0;
                for(int i=0;i<=60;i++)
                {
                    PoseWindowVault(i/60f,.024f);
                    load=Mathf.Max(load,motion.TraversalSecondPalmLoad);
                    if(motion.TraversalPalmLoad>.95f)error=Mathf.Max(error,motion.TraversalPalmError);
                    if(Mathf.Abs(head.position.x-b.center.x)<.17f)peak=Mathf.Max(peak,head.position.y);
                }
                if(load<.95f || !float.IsFinite(peak) || !float.IsFinite(error) || peak<=0 ||
                    Vector3.Distance(transform.position,route.finish)>.001f)
                    throw new Exception("Unexpected vault pose "+load+" "+peak+" "+error);
                Debug.Log($"Window vault {route.forward} peak head joint {peak:F3}, glass top {b.max.y:F3}, support error {error:F3}");
            }
            Debug.Log("Window vault OK: intact, broken, outbound, return, blocked landing, pose");
        }
    }
}
#endif
