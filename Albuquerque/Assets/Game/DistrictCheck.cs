#if UNITY_EDITOR
using System;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ
{
    // One empty batch scene. Does not load or edit the residence.
    public static class DistrictCheck
    {
        static void Expect(bool ok,string detail)
        {
            if(!ok)throw new InvalidOperationException("Districts: "+detail);
        }

        public static void Run()
        {
            if(!Application.isBatchMode)throw new InvalidOperationException("Batch only");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var view=new GameObject("Test eye").AddComponent<Camera>();
            view.farClipPlane=150;
            view.fieldOfView=60;
            view.aspect=16f/9f;
            var root=new GameObject("Test landmarks").transform;
            var wash=Object.Instantiate(Resources.Load<GameObject>("Landmarks/A1ACarWash"),root,false);
            wash.name="A1A Car Wash site";
            var centre=wash.transform.position=CityBuildings.CarWashCentre;
            var pane=wash.GetComponentInChildren<SaulOfficePane>();
            var lamp=Array.Find(wash.GetComponentsInChildren<Light>(),l=>l.enabled);
            var group=Array.Find(wash.GetComponentsInChildren<LODGroup>(),g=>g.lodCount>1);
            float original=group.size;
            _=new FuelStations(root);
            var nozzle=root.GetChild(1).Find("Handle 0").GetChild(0).GetComponent<Renderer>();
            var districts=new DistrictVisibility(root);

            districts.Update(view,Vector3.zero,false,false);
            Expect(pane.Glass.forceRenderingOff && !lamp.enabled && pane.Movement.enabled,"far collision remains");
            Expect(!nozzle.forceRenderingOff && group.size==original,"unchanged baseline");
            districts.Update(view,Vector3.zero,true,false);
            Expect(nozzle.forceRenderingOff && group.size<original,"optional detail");
            view.transform.position=root.GetChild(1).position;
            districts.Update(view,root.GetChild(1).position,true,false);
            Expect(!nozzle.forceRenderingOff,"pump detail on approach");
            var station=root.GetChild(1);
            var goods=station.Find("SM_Mercado_Goods").GetComponent<Renderer>();
            view.transform.position=station.position+new Vector3(0,1.8f,18);
            districts.Update(view,station.position,true,false);
            Expect(goods.forceRenderingOff && !nozzle.forceRenderingOff,"solid rear wall");
            view.transform.position=station.position+new Vector3(0,1.8f,5);
            districts.Update(view,station.position,true,false);
            Expect(!goods.forceRenderingOff,"visible storefront");
            view.transform.position=station.position+new Vector3(15,1.8f,11);
            districts.Update(view,station.position,false,false);
            Expect(!goods.forceRenderingOff,"stock restored in standard mode");
            view.farClipPlane=36000;
            view.transform.position=centre+Vector3.right*3200;
            districts.Update(view,Vector3.zero,false,true);
            var proxy=wash.transform.Find("Horizon A1ACarWash").GetComponent<Renderer>();
            Expect(proxy.enabled && pane.Glass.forceRenderingOff && !lamp.enabled,"distant aerial shell");
            view.transform.position=centre;
            districts.Update(view,Vector3.zero,false,true);
            Expect(!proxy.enabled,"full facade restored");
            Expect(!pane.Glass.forceRenderingOff && lamp.enabled && group.size==original,"aerial wake and LOD restore");
            Expect(pane.Shatter(pane.Query),"glass setup");
            view.transform.position=Vector3.zero;
            districts.Update(view,Vector3.zero,false,false);
            view.transform.position=centre;
            districts.Update(view,centre,false,false);
            Expect(!pane.Glass.enabled && !pane.Query.enabled && !pane.Movement.enabled && lamp.enabled,"broken glass retained");

            districts.Dispose();
            var tar=GameObject.CreatePrimitive(PrimitiveType.Cube);
            tar.name="Street__FtTar";
            tar.transform.position=Vector3.up*30;
            _=new RoadNetwork();
            Physics.SyncTransforms();
            var roads=GameObject.Find("Open road network");
            Expect(roads.GetComponentsInChildren<MeshCollider>().Length==0,"no duplicate lane collider");
            int checkedPoints=0;
            foreach(var segment in RoadNetwork.Segments())
            {
                float mid=(segment.start+segment.end)*.5f;
                var origin=segment.vertical?new Vector3(segment.coordinate,1,mid):new Vector3(mid,1,segment.coordinate);
                Expect(Physics.Raycast(origin,Vector3.down,out var hit,2,1) && hit.collider is BoxCollider &&
                    hit.collider.name=="Road collision" && Mathf.Abs(hit.point.y+.045f)<.0002f,"lane at "+origin);
                checkedPoints++;
            }
            int tiles=roads.GetComponentsInChildren<MeshRenderer>().Length;
            Expect(tiles>0,"asphalt renderers");
            Debug.Log($"ABQ DISTRICTS PASS: remote lights, display and LOD restoration, broken glass, pump, {checkedPoints} lane contacts, {tiles} asphalt tiles.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        }
    }
}
#endif
