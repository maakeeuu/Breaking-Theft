#if UNITY_EDITOR
using System;
using UnityEngine;

namespace ABQ
{
    // Test the production physics casts on an empty stretch of level asphalt.
    public static class WheelContactCheck
    {
        static void Check(Vector3 point,float radius,float rise,string detail)
        {
            float measured=Street.WheelHeight(point,radius)-point.y;
            if(!(Mathf.Abs(measured-rise)<.003f))
                throw new Exception($"ABQ wheel contact: {detail} r={radius:F3} rise={measured:F4} expected={rise:F4}");
        }

        static void Box(GameObject fixture,float x,float height)
        {
            var box=fixture.AddComponent<BoxCollider>();
            box.center=new Vector3(x,height*.5f,0);
            box.size=new Vector3(1,height,1);
        }

        public static void Run()
        {
            const float step=.20f,gap=.25f;
            var origin=new Vector3(80,0,-22.7f);
            if(!RoadNetwork.TryHeight(origin,out float road))
                throw new Exception("ABQ wheel contact: fixture outside road network");
            origin.y=road;
            var edge=origin+Vector3.right*(.5f+gap);
            var wall=origin+Vector3.right*3;
            var stop=origin+Vector3.right*5;
            var clear=origin+Vector3.forward*2;
            Physics.SyncTransforms();
            foreach(var point in new[]{origin,edge,wall,stop,clear})
                Check(point,.475f,0,"empty fixture");

            var fixture=new GameObject("QA obstacle");
            try
            {
                fixture.transform.position=origin;
                Box(fixture,0,step);
                Box(fixture,3,.50f);
                // Above the climb limit but below the start of the sweep.
                // Its absolute top is only .205 m on this road.
                Box(fixture,5,.25f);
                Physics.SyncTransforms();
                Check(origin,0,step,"point on step");
                Check(edge,0,0,"point outside step");
                foreach(float radius in new[]{.355f,.335f,.475f})
                {
                    float rise=step+Mathf.Sqrt(radius*radius-gap*gap)-radius;
                    Check(origin,radius,step,"step");
                    Check(edge,radius,rise,"sphere on edge");
                    Check(clear,radius,0,"clear road");
                    Check(stop,radius,0,"over-height stop");
                    Check(wall,radius,0,"high wall");
                    // Offset the wheel so the cast starts clear of the wall
                    // and its curved surface would otherwise lift by .24 m.
                    float dy=radius-(.50f-.24f);
                    float offset=Mathf.Sqrt(radius*radius-dy*dy);
                    Check(wall+Vector3.right*(.5f+offset),radius,0,"high wall edge");
                    Debug.Log($"ABQ WHEEL CONTACT passed: r={radius:F3} road={road:F3} edge rise={rise:F4}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(fixture);
            }
        }
    }
}
#endif
