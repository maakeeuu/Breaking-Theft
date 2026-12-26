#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEditor.SceneManagement;

namespace ABQ
{
    public static class RoadWalkCheck
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/WhiteResidence.unity", OpenSceneMode.Single);
            var vehicle=new GameObject("Road check vehicle");
            var street=new Street(vehicle.transform);
            var actor=new GameObject("Road check capsule");
            var c=actor.AddComponent<CharacterController>();
            c.height=1.79f;c.radius=.241f;c.center=new Vector3(0,.9f,0);c.skinWidth=.019f;c.stepOffset=.18f;c.slopeLimit=45;c.minMoveDistance=0;
            Physics.SyncTransforms();
            int routes=0, spikes=0;float worst=0;
            void Pass(Vector3 start,Vector3 direction,int hz,float metres)
            {
                c.enabled=false; actor.transform.position=start+Vector3.up*.03f;c.enabled=true;Physics.SyncTransforms();
                float dt=1f/hz;
                for(int j=0;j<hz;j++)c.Move(Vector3.down*1.5f*dt);
                int n=Mathf.CeilToInt(metres/(1.8f*dt));float max=0, minY=actor.transform.position.y,maxY=minY;int air=0, events=0;
                for(int i=0;i<n;i++)
                {
                    Vector3 old=actor.transform.position;
                    CollisionFlags flags=c.Move((direction*1.8f+Vector3.down*1.5f)*dt);
                    float d=Mathf.Abs(actor.transform.position.y-old.y);
                    if(d>.018f)
                    {
                        events++; if(events<=2)Debug.Log($"ROAD SPIKE {hz}Hz {old:F4} -> {actor.transform.position:F4} flags={flags}");
                    }
                    if(!c.isGrounded)air++;
                    max=Mathf.Max(max,d);minY=Mathf.Min(minY,actor.transform.position.y);maxY=Mathf.Max(maxY,actor.transform.position.y);
                }
                spikes+=events;worst=Mathf.Max(worst,max);routes++;
                Debug.Log($"ROAD ROUTE {hz}Hz start={start:F3} dir={direction} len={metres} max={max:F6} span={maxY-minY:F5} air={air} events={events} end={actor.transform.position:F3}");
            }
            foreach(int hz in new[]{30,60,120})
            {
                foreach(float off in new[]{-7.5f,-7.05f,-7f,-6.95f,-6.7f,-4f,0f,4f,6.7f,6.95f,7f,7.05f,7.5f})
                {
                    Pass(new Vector3(-10670,-.045f,-3855+off),Vector3.right,hz,145);
                }
                foreach(float x in new[]{-10850.1f,-10850f,-10849.9f,-10557f,-10556.9f,-10550f,-10543f,-10542.9f})
                    Pass(new Vector3(x,-.045f,-3863),Vector3.forward,hz,16);
            }
            Debug.Log($"ROAD SUMMARY routes={routes} spikes={spikes} worst={worst:F6}");
            if(spikes!=0||worst>.018f)throw new InvalidOperationException("Road steps are unstable");
            if(GameObject.Find("Open road network").GetComponentsInChildren<Collider>().Length!=0)throw new InvalidOperationException("Redundant road collider");
            int support=0;
            foreach(var segment in RoadNetwork.Segments())
            for(float q=segment.start+1;q<segment.end;q+=100)
            {
                var p=segment.vertical?new Vector3(segment.coordinate,1,q):new Vector3(q,1,segment.coordinate);
                if(!RoadNetwork.TryHeight(p,out float y))continue;
                if(!Physics.Raycast(p,Vector3.down,out var hit,2,1) || Mathf.Abs(hit.point.y-y)>.025f)throw new InvalidOperationException("Road shared support missing "+p);
                support++;
            }
            Debug.Log("ROAD SHARED SUPPORT PASS points="+support);
            UnityEngine.Object.DestroyImmediate(actor);
        }
    }
}
#endif
