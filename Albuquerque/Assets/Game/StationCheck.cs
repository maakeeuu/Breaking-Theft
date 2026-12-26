#if UNITY_EDITOR
using System;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ABQ
{
    // One disposable empty scene. No player boot or changes to the residence.
    public static class StationCheck
    {
        static void Expect(bool value,string label)
        {
            if(!value)throw new InvalidOperationException("Sol Mesa check failed: "+label);
        }

        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var root=new GameObject("Test stations");
            var all=new FuelStations(root.transform);
            Expect(root.transform.childCount==4,"site count");
            foreach(Transform station in root.transform)
            {
                var origin=station.position;
                bool Clear(float x,float z)
                {
                    Vector3 feet=origin+new Vector3(x,.12f,z);
                    return !Physics.CheckCapsule(feet+Vector3.up*.29f,feet+Vector3.up*1.52f,.245f,1,QueryTriggerInteraction.Ignore);
                }
                Physics.SyncTransforms();
                Expect(!Clear(0,7.61f),"closed glass");
                all.Advance(origin+new Vector3(0,.1f,6.51f),.5f,.5f);
                Physics.SyncTransforms();
                for(int i=0;i<34;i++)Expect(Clear(0,5.5f+i*.21f),"entrance "+i);
                foreach(float x in new[]{-9.26f,-6.18f,-.5f,1.15f,3.8f,6.65f,9.42f})
                    for(int i=0;i<20;i++)Expect(Clear(x,8.52f+i*.22f),"aisle "+x);
                Expect(!Clear(5.25f,10.8f) && !Clear(-3.6f,9.9f) && !Clear(5,7.26f),"shop solids");
                Expect(FuelStations.InShop(origin+Vector3.forward*10) && !FuelStations.InShop(origin),"inside");
                all.Advance(origin+Vector3.forward*11,0,2);
                Physics.SyncTransforms();
                Expect(!Clear(0,7.61f),"return to closed");
                all.Advance(origin+Vector3.forward*8.6f,0,.7f);
                Physics.SyncTransforms();
                Expect(Clear(0,7.61f),"exit from inside");
                foreach(int s in new[]{-1,1})
                foreach(float x in new[]{-4f,4f})
                foreach(float z in new[]{-6.8f,-1.2f})
                {
                    Vector3 feet=origin+new Vector3(x+1.24f*s,0,z-.414f*s);
                    var outlet=all.AtHand(feet);
                    Expect(outlet!=null && Vector3.Distance(feet+Vector3.up*1.56f,outlet.dock)<.56f,"hose reach");
                    Expect(Clear(x+1.24f*s,z-.414f*s),"standing at dispenser");
                    Vector3 port=origin+new Vector3(x+2.42f*s,.88f,z-1.42f);
                    Expect(outlet.CanServe(port,Vector3.right*s) && !outlet.CanServe(port,Vector3.left*s),"hose side");
                    using(var rig=new PumpRig(outlet,station,port))
                    {
                        rig.Pose(rig.Inserted,rig.Angle,1);
                        rig.Meter.Show(49.99);
                        Vector3 tip=outlet.grip.TransformPoint(0,.32f,.172f);
                        Expect(Vector3.Distance(tip,rig.Port)<.09f && !outlet.loop.gameObject.activeSelf,"filler alignment");
                    }
                    Expect(outlet.loop.gameObject.activeSelf && (outlet.grip.position-outlet.dock).sqrMagnitude<.00001f,"return");
                }
            }
            var account=new Finances(new GameClock());
            var tank=new FuelTank();
            tank.Burn(1800,50,50);
            var offer=tank.Quote(account.For(false),true);
            Expect(Math.Abs(offer.Volume-20)<.001 && offer.Total==13,"quote");
            Expect(tank.Purchase(account,false,offer) && !tank.Purchase(account,false,offer) && tank.Litres==50,"single payment");
            Debug.Log("ABQ Station OK: four entrances both ways, aisles, solids, 32 hose docks and purchase");
        }
    }
}
#endif
