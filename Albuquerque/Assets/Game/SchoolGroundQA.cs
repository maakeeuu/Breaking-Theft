using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // Only called by the explicit integration probe. Production gameplay does
    // not allocate this fixture. Tests use actual scene/PhysX and production CC dimensions.
    public static class SchoolGroundQA
    {
#if UNITY_EDITOR
        public static bool RunEditorFixture(GameObject site)
        {
            site.transform.position=CityBuildings.SchoolCentre;SchoolGround.Register(site.transform);
            try{return Run(site);}finally{SchoolGround.Clear();}
        }
#endif
        public static bool Run(GameObject site)
        {
            if(!site)throw new ArgumentNullException(nameof(site));
            int checks=0;var failed=new List<string>();var root=site.transform;
            void Check(string id,bool ok,string detail="")
            {
                checks++;if(!ok)failed.Add(id);Debug.Log($"ABQ SCHOOL GROUND {(ok?"PASS":"FAIL")} {id} {detail}");
            }
            Vector3 W(float x,float y,float z)=>root.TransformPoint(new Vector3(x,y,z));
            void Support(string id,float x,float y,float z,float tolerance=.022f)
            {
                var feet=W(x,y,z);var ray=feet+Vector3.up*.053f;
                bool hit=Physics.Raycast(ray,Vector3.down,out var h,.14f,1,QueryTriggerInteraction.Ignore);
                Check(id,hit && h.collider.transform.IsChildOf(root) && h.normal.y>.65f && Mathf.Abs(h.point.y-feet.y)<=tolerance,
                    hit?$"surface={h.collider.name} dy={h.point.y-feet.y:F3}":"no physical floor");
            }
            Physics.SyncTransforms();
            Support("parking south",0,-.695f,31);Support("parking west",28,-.695f,14);Support("buried-court regression",2,-.600f,12);
            Support("foyer",2.4f,.240f,-1.2f);Support("lab",-6.1f,.240f,-8.7f);Support("upper gallery",-.2f,4.34f,-8.2f);
            Support("athletics floor",19,.240f,-35);Support("rear motor court",-12,.010f,-51);
            for(int i=0;i<6;i++)Support($"front tread {i+1}",1f,-.600f+(i+1)*.14f,7.65f-(i+.55f)*.40f);
            for(int i=0;i<12;i++)
            {
                Support($"inside lower tread {i+1}",1.15f,.24f+(i+1)*4.10f/24f,-10.4f-(i+.55f)*.295f);
                Support($"inside upper tread {i+1}",-.9f,2.29f+(i+1)*4.10f/24f,-13.94f+(i+.55f)*.295f);
                Support($"arts lower tread {i+1}",-26.87f,.285f+(i+1)*4.203f/24f,-9.95f-(i+.55f)*.29f);
                Support($"arts upper tread {i+1}",-28.40f,2.3865f+(i+1)*4.203f/24f,-13.43f+(i+.55f)*.29f);
            }
            float run=20.12f;for(int i=0;i<10;i++){float depth=i==4?1.08f:.35f;Support($"reading terrace tread {i+1}",-7f,-.6f+(i+1)*.145f,run+depth*.5f,.024f);run+=depth;}
            var feetSampler=new GaitTerrain();
            void Foot(string id,float x,float top,float z,int index)
            {
                var physical=W(x,top,z);var p=feetSampler.Sample(physical,physical.y);
                Check("shoe contact "+id,p.Valid && p.stair.Discrete && p.stair.Index==index && Mathf.Abs(p.position.y-physical.y)<.022f,
                    $"index={p.stair.Index} mapped={p.stair.Mapped} delta={p.position.y-physical.y:F3}");
            }
            Foot("front tread",1,-.60f+.14f*3,7.65f-.4f*2.5f,2);
            Foot("switchback",1.15f,.24f+4.10f/24*6,-10.4f-.295f*5.5f,5);
            Foot("arts return",-28.4f,2.3865f+4.203f/24*3,-13.43f+.29f*2.5f,2);
            Foot("reading terrace",-7f,-.6f+.145f*3,20.12f+.35f*2.5f,2);
            void Grade(string id,float x,float y,float z)
            {
                var w=W(x,y,z);float analytic=Street.Height(w),wheel=Street.WheelHeight(w);
                Check(id,Mathf.Abs(w.y-analytic)<.035f && Mathf.Abs(wheel-w.y)<.045f,$"authored={w.y:F3} height={analytic:F3} wheel={wheel:F3}");
            }
            Grade("parking analytic south",0,-.695f,31);Grade("parking analytic west",28,-.695f,14);
            Grade("ramp analytic",-4.91f,-.18f,11.55f);Grade("courtyard analytic",2,-.6f,12);
            if(Application.isPlaying || GameObject.Find("Open road network")){
            float street=Street.WheelHeight(W(0,-.695f,35.18f)),lot=Street.WheelHeight(W(0,-.695f,34.82f));
            Check("road seam",Mathf.Abs(lot-street)<.018f,$"road={street:F3} parking={lot:F3}");
            }else Debug.Log("ABQ SCHOOL EDITOR isolated asset, external road seam deferred to production Street in player");
            bool table=Physics.Raycast(W(-8.24f,.72f,-9.24f),Vector3.back,out var tableHit,.84f,1,QueryTriggerInteraction.Ignore);
            Check("real table blocks a lateral cast",table && tableHit.collider.transform.IsChildOf(root),table?tableHit.collider.name:"miss");
            bool wall=Physics.Raycast(W(-3.2f,1.24f,-10.25f),Vector3.left,out var wallHit,1.55f,1,QueryTriggerInteraction.Ignore);
            Check("real partition blocks a lateral cast",wall && wallHit.collider.transform.IsChildOf(root),wall?wallHit.collider.name:"miss");
            void Traverse(string id,Vector3[] path)
            {
                var actor=new GameObject("School QA controller");actor.layer=2;
                actor.transform.position=root.TransformPoint(path[0])+Vector3.up*.026f;
                var cc=actor.AddComponent<CharacterController>();cc.height=1.79f;cc.radius=.241f;cc.center=Vector3.up*.90f;
                cc.skinWidth=.019f;cc.stepOffset=.18f;cc.minMoveDistance=0;cc.excludeLayers=~1;
                float maxFloorError=0;int unsupported=0;bool reached=true;
                try
                {
                    cc.Move(Vector3.down*.12f);
                    for(int i=1;i<path.Length;i++)
                    {
                        Vector3 target=root.TransformPoint(path[i]);int count=Mathf.CeilToInt(Vector2.Distance(new Vector2(path[i].x,path[i].z),new Vector2(path[i-1].x,path[i-1].z))/.025f)+15;
                        for(int j=0;j<count;j++)
                        {
                            var delta=target-actor.transform.position;delta.y=0;if(delta.magnitude<.006f)break;
                            cc.Move(Vector3.ClampMagnitude(delta,.025f)+Vector3.down*.028f);
                            Vector3 pos=actor.transform.position;
                            if(!Physics.Raycast(pos+Vector3.up*.105f,Vector3.down,out var h,.37f,1,QueryTriggerInteraction.Ignore))
                            {
                                if(++unsupported<=6)
                                {
                                    bool recover=Physics.Raycast(pos+Vector3.up*.105f,Vector3.down,out var below,3.8f,1,QueryTriggerInteraction.Ignore);
                                    Debug.Log($"ABQ SCHOOL GROUND SAMPLE {id} local={root.InverseTransformPoint(pos):F4} supportedCapsule={cc.isGrounded} next={(recover?below.collider.name:"none")} distance={(recover?below.distance:0):F4}");
                                }
                            }
                            else maxFloorError=Mathf.Max(maxFloorError,Mathf.Abs(h.point.y-pos.y));
                        }
                        var err=target-actor.transform.position;
                        if(new Vector2(err.x,err.z).magnitude>.055f || Mathf.Abs(err.y)>.13f){reached=false;break;}
                    }
                    Check(id,reached && unsupported==0 && maxFloorError<.24f,$"end={root.InverseTransformPoint(actor.transform.position):F3} maxFeetToStep={maxFloorError:F3} unsupported={unsupported}");
                }
                finally{cc.enabled=false;if(Application.isPlaying)Object.Destroy(actor);else Object.DestroyImmediate(actor);}
            }
            var front=new[]{new Vector3(1,-.60f,8.25f),new Vector3(1,.24f,4.85f)};
            var ramp=new[]{new Vector3(-4.91f,-.6f,18.05f),new Vector3(-4.91f,.24f,5.04f)};
            var main=new[]{new Vector3(1.15f,.24f,-10.00f),new Vector3(1.15f,2.29f,-14.5f),
                new Vector3(-.90f,2.29f,-14.5f),new Vector3(-.90f,4.34f,-9.90f)};
            var arts=new[]{new Vector3(-26.87f,.285f,-9.65f),new Vector3(-26.87f,2.3865f,-13.95f),
                new Vector3(-28.40f,2.3865f,-13.95f),new Vector3(-28.40f,4.488f,-9.58f)};
            foreach(var pair in new[]{("front",front),("ramp",ramp),("switchback",main),("arts",arts)})
            {
                Traverse(pair.Item1+" up",pair.Item2);Array.Reverse(pair.Item2);Traverse(pair.Item1+" down",pair.Item2);
            }
            Debug.Log($"ABQ SCHOOL GROUND SUMMARY checks={checks} failed={failed.Count} {string.Join(";",failed)}");
            return failed.Count==0;
        }
    }
}
