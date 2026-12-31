using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    internal sealed partial class StreetDamage
    {
        readonly List<Item> homeItems=new(16);
        Transform jesseParcel;
        MeshFilter workbench;

        void InstallHomes(Transform landmarks)
        {
            jesseParcel=landmarks.Find("Jesse Pinkman house site");
            var house=GameObject.Find("WhiteHouse");
            var grill=GameObject.Find("Detail Grill");
            var shots=GameObject.Find("ShotTargets(Clone)") ?? GameObject.Find("ShotTargets");
            if(!house || !grill || !shots){Debug.LogError("Missing White residence prop bindings.");return;}
#if UNITY_EDITOR
            HomeProps.PrepareInEditor?.Invoke(house.transform);
#endif
            var fixtures=house.transform.Find("Home fixtures");
            if(!fixtures){Debug.LogError("Missing StreetHomeBake scene extraction.");return;}

            // Keep the existing movement boxes. Shot queries are exact slices
            // of the formerly shared mesh, including the space below each table.
            var barriers=grill.transform.parent.GetComponentsInChildren<BoxCollider>(true);
            var fixedQueries=fixtures.Find("Fixed queries");
            var replaced=new HashSet<string>();
            foreach(Transform anchor in fixtures)
            {
                if(anchor==fixedQueries)continue;
                BoxCollider contact=null;
                foreach(var box in barriers)
                {
                    if(box.name is not ("Detail Garden chair" or "Detail Patio table" or "Detail Grill") &&
                        !box.name.StartsWith("Detail Stored cartons ",StringComparison.Ordinal))continue;
                    var centre=box.transform.TransformPoint(box.center);
                    if(Vector3.ProjectOnPlane(centre-anchor.position,Vector3.up).sqrMagnitude>.0001f)continue;
                    contact=box;break;
                }
                if(!contact){Debug.LogError("No matching house collision proxy at "+anchor.position);continue;}
                var item=contact.name switch
                {
                    "Detail Garden chair"=>Mounted("garden chair",anchor,6.6f,.49f,.65f,6f),
                    "Detail Patio table"=>Mounted("patio table",anchor,17f,.85f,.44f,4f),
                    "Detail Grill"=>Mounted("grill",anchor,13.4f,.71f,.49f,4.7f),
                    _=>Mounted("cartons",anchor,contact.size.y>.7f?9:5,.40f,.60f,5.25f)
                };
                Register(item,contact);
                item.originals=anchor.GetComponentsInChildren<Renderer>(true);
                foreach(var shot in anchor.GetComponentsInChildren<MeshCollider>(true))
                {
                    replaced.Add(shot.name);
                    Register(item,shot);
                }
                homeItems.Add(item);
            }
            foreach(string key in replaced)
            {
                var old=shots.transform.Find(key);
                if(old && old.TryGetComponent<Collider>(out var prior))prior.enabled=false;
                else Debug.LogError("Missing previous home query "+key);
            }
            // Keep the original static-target parent used by dropped items.
            for(int i=fixedQueries.childCount-1;i>=0;i--)
                fixedQueries.GetChild(i).SetParent(shots.transform,true);
        }

        void InstallGarage(Transform wallKit)
        {
            if(!wallKit || !jesseParcel)return;
            var parts=Resources.Load<HomeProps>("ABQ/HomeProps");
            var insert=wallKit.GetComponentInChildren<MeshFilter>(true);
            if(!parts || !parts.workbench || parts.cartons?.Length!=2 || !insert)
            {Debug.LogError("Rebuild the wall insert with StreetHomeBake.Run.");return;}
            var slots=new List<Collider>(4);
            foreach(var box in jesseParcel.GetComponentsInChildren<BoxCollider>(true))
                if(box.name is "COL_GarageBox0" or "COL_GarageBox1" or "SHOT_GarageBox0" or "SHOT_GarageBox1")slots.Add(box);
            if(slots.Count!=4){Debug.LogError("Jesse garage carton collision proxies changed.");return;}
            foreach(var old in slots)old.enabled=false;
            workbench=insert;
            // Keep the original top, tools, light, cutscene locator and LOD.
            // Only the two freestanding floor packages leave the bench batch.
            insert.sharedMesh=parts.workbench;
            var displays=new Renderer[3];
            displays[0]=insert.GetComponent<MeshRenderer>();
            homeItems.RemoveAll(item=>!item.site);
            for(int i=0;i<2;i++)
            {
                var carton=parts.cartons[i];
                var anchor=Node("Garage carton "+i,wallKit);
                Vector3 centre=insert.transform.TransformPoint(carton.mesh.bounds.center);
                anchor.position=centre-Vector3.up*.21f;
                var visual=Node(carton.mesh.name,anchor);
                visual.SetPositionAndRotation(insert.transform.position,insert.transform.rotation);
                visual.gameObject.AddComponent<MeshFilter>().sharedMesh=carton.mesh;
                var renderer=visual.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=carton.surfaces;
                displays[i+1]=renderer;
                var item=Mounted("cartons",anchor,i==0?6.6f:4.7f,.46f,.58f,5.4f);
                item.originals=new Renderer[]{renderer};
                // The old second proxy was 12.5 cm wider than its visible box.
                Hull(item,Vector3.up*.21f,new Vector3(carton.mesh.bounds.size.x,.42f,.41f));
                homeItems.Add(item);
            }
            if(wallKit.TryGetComponent<LODGroup>(out var group))
            {
                var levels=group.GetLODs();
                levels[0].renderers=displays;
                group.SetLODs(levels);group.RecalculateBounds();
            }
            if(Probe.Active)Debug.Log("ABQ HOUSE FIXTURES "+homeItems.Count+" registered");
        }

        void VerifyHomes(Walk player,Action<bool,string> check)
        {
            check(homeItems.Count==16 && workbench,"both garages and ten original garden pieces bound");
            var seen=new HashSet<string>();
            foreach(var item in homeItems)
            {
                var hit=item.contacts[0] as BoxCollider;
                if(!hit){check(false,"missing collision "+item.site.name);continue;}
                var centre=hit.transform.TransformPoint(hit.center);
                Bounds bounds=item.originals[0].bounds;
                foreach(var r in item.originals)bounds.Encapsulate(r.bounds);
                check(hit.enabled && item.contacts.Count>1 && bounds.SqrDistance(centre)<.0004f &&
                    Mathf.Abs(bounds.min.y-hit.bounds.min.y)<.045f,"registered home geometry "+item.site.name);
                string key=centre.x< -1000?"wall kit":item.kind;
                if(!seen.Add(key))continue;
                var shot=item.contacts[1];
                bool struck=shot.gameObject.layer==Revolver.TargetLayer &&
                    Hand(shot,centre,Vector3.forward,false,true);
                check(struck && item.broken && !hit.enabled && !shot.enabled && item.pieces.Count==1 &&
                    item.pieces[0].GetComponentsInChildren<MeshFilter>().Length==item.originals.Length,
                    "detached original household object "+key);
            }
            check(seen.Count==5 && workbench && workbench.gameObject.activeSelf &&
                workbench.GetComponent<MeshRenderer>().enabled,"garage worktop remains in place");
        }
    }
}
