#if UNITY_EDITOR
using System;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ {
    // Opt-in, isolated prefab check. Does not load the live scene or any player profile.
    public static class SchoolInteriorFixture {
        public static void Run() {
            var asset=Resources.Load<GameObject>("Landmarks/WalterSchool");
            if(!asset)throw new InvalidOperationException("Missing school asset");
            var site=Object.Instantiate(asset);
            try {
                site.name="Walter White school site";site.transform.position=CityBuildings.SchoolCentre;
                Physics.SyncTransforms();var world=new WorldInterior();int checks=0;
                foreach(var (id,x,y,z,indoor) in Samples) {
                    var where=site.transform.TransformPoint(new Vector3(x,y,z));
                    var got=world.At(where).ToString();checks++;
                    if(got!=(indoor?"School":"Outside"))throw new InvalidOperationException($"SCHOOL INTERIOR {id}: {got}, expected {(indoor?"School":"Outside")}");
                }
                Debug.Log($"ABQ SCHOOL INTERIOR PASS {checks} indoor/exterior samples; real prefab");
            } finally { Object.DestroyImmediate(site); }
        }
        internal static readonly (string,float,float,float,bool)[] Samples={
            ("foyer",2.4f,.256f,-1.2f,true),("classroom",-6.1f,.256f,-8.7f,true),
            ("upper gallery",-.2f,4.356f,-8.2f,true),("main indoor stair",1.15f,1.28f,-12.1f,true),
            ("fieldhouse",19f,.256f,-35f,true),("gallery lower",-25f,.31f,-3f,true),
            ("gallery stair",-28.4f,3.8f,-11.4f,true),("above glazed walkway",-19f,4.51f,-5f,true),
            ("below glazed walkway",-19f,.26f,-5f,false),("above glazed walkway roof",-19f,7.36f,-5f,false),
            ("open court",2f,-.58f,12f,false),("parking",0f,-.68f,31f,false),
            ("rear yard",-12f,.026f,-51f,false),("outside foyer wall",2.4f,.256f,.3f,false),
            ("on main roof",0f,8.41f,-8f,false),("on gallery roof",-26f,9.02f,-8f,false),
            ("above fieldhouse roof",19f,12.56f,-35f,false),("fieldhouse edge roof",19f,9.70f,-48f,false),("under pitched ridge",19f,11.70f,-36f,true),
            ("outdoor grand stair",1f,.06f,6f,false),("outside gallery",-26f,.3f,4.60f,false),
            ("beneath main floors",0f,-.42f,-8f,false),("open lane",0f,-.6f,-35f,false)};
    }
}
#endif
