#if UNITY_EDITOR
using System;
using UnityEngine;
using UnityEditor.SceneManagement;

namespace ABQ
{
    // One batch invocation for this change set. Does not enter play mode.
    public static class CityDriveCheck
    {
        static void Expect(bool ok,string label)
        {
            if(!ok)throw new InvalidOperationException("City drive: "+label);
        }

        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            CarTractionCheck.Run();
            TireTracksCheck.Run();
            foreach(string name in new[]{"Dog","Siren","Flight","Freight","Cicadas"})
            {
                var clip=Resources.Load<AudioClip>("CityAudio/"+name);
                Expect(clip && clip.channels==1 && clip.length>4 && clip.samples>0,name);
            }
            foreach(string name in new[]{"WheelSkin","Portrait","JessePortrait"})
                Expect(Resources.Load<Texture2D>("NM/"+name),name);
            for(int g=0;g<=2;g++)
            {
                var normal=new RenderBudget(g,false,true,true);
                var fast=new RenderBudget(g,true,true,true);
                var lights=new RenderBudget(g,true,false,true);
                var shadows=new RenderBudget(g,true,true,false);
                var back=new RenderBudget(g,false,false,false);
                Expect(normal.Key==back.Key && normal.ShadowResolution==(g==2?2048:g==1?1536:1024)
                    && normal.Contacts==(g>0) && normal.Reflections==(g>0) && normal.Indirect==(g==2)
                    && normal.SkyPeriod==2,"normal preset");
                Expect(!fast.Contacts && !fast.Reflections && !fast.Indirect && fast.ShadowResolution<normal.ShadowResolution
                    && fast.SkyPeriod>normal.SkyPeriod,"fast preset");
                Expect(shadows.Reflections==normal.Reflections && shadows.Indirect==normal.Indirect &&
                    lights.ShadowResolution==normal.ShadowResolution && lights.Contacts==normal.Contacts,"independent controls");
            }
            var eye=new Vector3(1,1,1);
            var wall=new GameObject("Test wall").AddComponent<BoxCollider>();
            wall.transform.position=eye+Vector3.back*1.6f;
            wall.size=new Vector3(6,5,.15f);
            Physics.SyncTransforms();
            foreach(int layer in new[]{0,Revolver.TargetLayer,9})
            {
                wall.gameObject.layer=layer;
                Physics.SyncTransforms();
                float d=Car.ClearBoom(eye,Vector3.back,6.6f);
                Expect(layer==9 ? d==6.6f : d>1.1f && d<1.4f,"camera layer "+layer);
            }
            CheckContacts(wall);
            Debug.Log("ABQ CITY DRIVE OK: five mono clips, menu resources, reversible render budgets, chase camera");
            DistrictCheck.Run();
        }

        static void CheckContacts(BoxCollider ledge)
        {
            ledge.gameObject.layer=0;
            ledge.size=new Vector3(.3f,.2f,.3f);
            ledge.transform.position=new Vector3(3,-.1f,2);
            Physics.SyncTransforms();
            var terrain=new GaitTerrain();
            var foot=new Vector3(3.14f,0,2);
            Expect(GaitFootSolver.CanHold(ledge) && terrain.Sample(foot,0).collider==ledge,"solid support");
            Expect(!terrain.Sample(foot+Vector3.right*.04f,0).Valid,"off ledge");
            ledge.enabled=false;
            Expect(!GaitFootSolver.CanHold(ledge),"lost support");
            ledge.enabled=true;
            ledge.isTrigger=true;
            Expect(!GaitFootSolver.CanHold(ledge),"trigger");
            Debug.Log("ABQ FOOT CONTACT OK: ledge, lost support, trigger");
        }

        public static void CheckRefinements()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            CheckContacts(new GameObject("Ledge").AddComponent<BoxCollider>());
            DistrictCheck.Run();
        }
    }
}
#endif
