#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEditor.SceneManagement;

namespace ABQ
{
    // Independent in-engine PhysX geometry contract. Does not use hero motion,
    // modify the world, save an asset, or launch a build.
    public static class TraversalSurveyCheck
    {
        static int passed,failed;
        static void Check(bool ok,string detail)
        {
            if(ok){passed++;Debug.Log("TRAVERSAL SURVEY PASS "+detail);}
            else{failed++;Debug.LogError("TRAVERSAL SURVEY FAIL "+detail);}
        }
        static BoxCollider Box(Transform root,string label,Vector3 centre,Vector3 size)
        {
            var o=new GameObject(label);o.transform.SetParent(root);o.transform.position=centre;
            var c=o.AddComponent<BoxCollider>();c.size=size;return c;
        }
        static bool Query(CharacterController cc,Vector3 desired,float reach,out TraversalCandidate result,out string reason)
        {
            Physics.SyncTransforms();
            return TraversalSurvey.TryFind(cc.transform.position,desired,Vector3.forward,1.8f,
                cc,reach,(1<<0)|(1<<9),out result,out reason);
        }

        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Run the geometry check in a separate batch editor");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            passed=failed=0;
            var heights=new[]{.20f,.40f,.60f,.80f,1f,1.20f,1.40f,1.60f,1.80f,2f,2.20f,2.40f,2.60f,2.80f,3.0f};
            foreach(float h in heights)
            {
                foreach(float depth in new[]{.10f,1.15f})
                {
                    var r=new GameObject("Geometry fixture");
                    try
                    {
                        Box(r.transform,"Ground",Vector3.down*.10f,new Vector3(8,.20f,8));
                        var wall=Box(r.transform,"Static masonry",new Vector3(0,h*.5f,.64f+depth*.5f),new Vector3(2f,h,depth));
                        var player=new GameObject("Controller");player.transform.SetParent(r.transform,false);
                        var cc=player.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.28f;cc.center=Vector3.up*.90f;cc.skinWidth=.03f;
                        bool ok=Query(cc,Vector3.forward,2.48f,out var result,out string reason);
                        bool expected=h<=2.48f;
                        Check(ok==expected,$"height={h:F2} depth={depth:F2}, expected={expected}, {reason}");
                        if(!ok)continue;
                        Check(Mathf.Abs(result.Height-h)<.025f && Mathf.Abs(result.Depth-depth)<.035f && result.Support==wall &&
                            result.Mount==(depth>.9f) && result.LandingSupport && Mathf.Abs(result.End.y-(result.Mount?h:0))<.035f,
                            $"measured {result.Kind} h={result.Height:F3} depth={result.Depth:F3} end={result.End}");
                        Check((result.LeftPalm-result.Lip).sqrMagnitude<.25f || !result.HasLeftPalm,
                            "actual left contact bounded");
                        Check((result.RightPalm-result.Lip).sqrMagnitude<.25f || !result.HasRightPalm,
                            "actual right contact bounded");
                        if(h>1.20f)Check(result.HasLeftPalm && result.HasRightPalm &&
                            Vector3.Distance(result.LeftPalm,result.RightPalm)>=.20f,
                            "high climb has bilateral contacts");
                    }
                    finally{UnityEngine.Object.DestroyImmediate(r);}
                }
            }

            var root=new GameObject("Denial fixture");
            try
            {
                var ground=Box(root.transform,"Ground",Vector3.down*.10f,new Vector3(8,.20f,8));
                var wall=Box(root.transform,"Static masonry",new Vector3(0,.70f,.69f),new Vector3(2f,1.40f,.10f));
                var p=new GameObject("Controller");p.transform.SetParent(root.transform,false);
                var cc=p.AddComponent<CharacterController>();cc.height=1.8f;cc.radius=.28f;cc.center=Vector3.up*.90f;cc.skinWidth=.03f;
                Check(Query(cc,Vector3.forward,2.48f,out var valid,out _),"baseline narrow wall");
                Check(!Query(cc,Vector3.right,2.48f,out _,out _),"wrong-facing traversal denied");
                Check(Query(cc,Vector3.zero,2.48f,out _,out _),"standing intentional jump survey");
                var block=Box(root.transform,"Ceiling",new Vector3(0,2.1f,.70f),new Vector3(3f,.30f,1.30f));
                Check(!Query(cc,Vector3.forward,2.48f,out _,out _),"ceiling denied");
                // Recreate the actual in-game course: narrow 1m wall with a
                // low overhead slab, whose leading edge overhangs by 38cm.
                wall.transform.position=new Vector3(0,.50f,.73f);
                wall.size=new Vector3(2f,1f,.26f);
                block.transform.position=new Vector3(0,2.03f,1.02f);
                block.size=new Vector3(2.4f,.15f,1.6f);
                Check(!Query(cc,Vector3.forward,2.48f,out _,out var floatingReason) &&
                    floatingReason=="unsupported overhanging face","course floating ceiling denied explicitly");
                block.transform.position=new Vector3(0,2.03f,1.40f);
                Check(!Query(cc,Vector3.forward,2.48f,out _,out var gapReason) &&
                    gapReason=="unsupported overhanging face","aligned floating slab with vertical gap denied");
                wall.transform.position=new Vector3(0,.95f,1.40f);
                wall.size=new Vector3(2.4f,1.90f,1.6f);
                Check(Query(cc,Vector3.forward,2.48f,out var joined,out _) &&
                    joined.Support==block && joined.Mount,"contiguous independent masonry roof slab accepted");
                block.enabled=false;
                wall.transform.position=new Vector3(0,.75f,.69f);
                wall.size=new Vector3(2f,1.30f,.10f);
                Check(Query(cc,Vector3.forward,2.48f,out _,out _),"fence with 10cm bottom clearance accepted");
                wall.transform.position=new Vector3(0,.70f,.69f);
                wall.size=new Vector3(2f,1.40f,.10f);
                block.enabled=false;
                block.transform.position=valid.End+Vector3.up*.80f;block.size=new Vector3(.35f,1.60f,.35f);block.enabled=true;
                Check(!Query(cc,Vector3.forward,2.48f,out _,out _),"blocked landing denied");
                block.enabled=false;
                wall.name="GlassPane";Check(!Query(cc,Vector3.forward,2.48f,out _,out _),"glass denied");
                wall.name="DoorLeaf";Check(!Query(cc,Vector3.forward,2.48f,out _,out _),"door denied");
                wall.name="Static masonry";var rb=wall.gameObject.AddComponent<Rigidbody>();rb.isKinematic=true;
                Check(!Query(cc,Vector3.forward,2.48f,out _,out _),"moving body denied");
                UnityEngine.Object.DestroyImmediate(rb);
                wall.gameObject.layer=9;
                Check(!Query(cc,Vector3.forward,2.48f,out _,out _),"transform-driven vehicle hull denied without rigidbody");
                wall.gameObject.layer=0;
                wall.size=new Vector3(.17f,1.4f,.1f);
                Check(!Query(cc,Vector3.forward,2.48f,out _,out _),"no bilateral high handhold denied");
                wall.size=new Vector3(2f,1.4f,.1f);
                ground.center=new Vector3(0,0,-1.7f);ground.size=new Vector3(8f,.2f,4.0f);
                Check(!Query(cc,Vector3.forward,2.48f,out _,out _),"missing far support denied");
            }
            finally{UnityEngine.Object.DestroyImmediate(root);}

            Check(TraversalSurvey.DetectionDistance(7,.28f)>TraversalSurvey.DetectionDistance(1,.28f),
                "adaptive lookahead");
            Check(!TraversalSurvey.Classify(2.42f,1.8f,2.30f,out _),"rig capability ceiling");
            Debug.Log($"TRAVERSAL SURVEY COMPLETE {passed} PASS {failed} FAIL");
            if(failed!=0)throw new Exception($"Traversal Survey {failed} failed checks");
        }
    }
}
#endif
