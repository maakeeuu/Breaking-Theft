using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static partial class PollosBake
{
    const string NavigationPath=Gen+"PollosNavigation.asset";
    static bool WalkableFloor(string n)=>n is "COL_EXT_floor" or "COLM_EXT_floor" or "COL_EXT_annex_floor" or "COLM_EXT_approach_ramp";

    // Editor only, using the exact baked architecture's movement solids.
    // Moving leaves are absent from static nav geometry: later NPCs must request
    // opening these real doors and wait for traversal clearance at runtime.
    static void BuildLocalNavigation(GameObject root,Dictionary<string,Transform> markers)
    {
        var sources=new List<NavMeshBuildSource>();
        var basis=root.transform.worldToLocalMatrix;
        int solidCount=0,walkableCount=0,dynamicCount=0;
        foreach(var c in root.GetComponentsInChildren<Collider>(true))
        {
            if(c.gameObject.layer!=0||!c.enabled||c.isTrigger)continue;
            if(c.GetComponentInParent<ABQ.SaulOfficeDoor>(true)){dynamicCount++;continue;}
            var src=new NavMeshBuildSource{area=WalkableFloor(c.name)?0:1,transform=basis*c.transform.localToWorldMatrix};
            if(c is BoxCollider box)
            {
                src.shape=NavMeshBuildSourceShape.Box;
                src.transform*=Matrix4x4.Translate(box.center);
                src.size=box.size;
            }
            else if(c is MeshCollider mesh && mesh.sharedMesh)
            {
                src.shape=NavMeshBuildSourceShape.Mesh;src.sourceObject=mesh.sharedMesh;
            }
            else continue;
            sources.Add(src);solidCount++;if(src.area==0)walkableCount++;
        }
        Check(walkableCount>=2&&dynamicCount>=5,"invalid navigation sources");
        // Site parking spans +/-23m, z[-17,27.8] with the actual terrain support
        // at y=-.05. This editor-only source creates no duplicate runtime solid.
        sources.Add(new NavMeshBuildSource{shape=NavMeshBuildSourceShape.Box,area=0,
            transform=Matrix4x4.Translate(new Vector3(0,-.15f,5.4f)),size=new Vector3(46f,.20f,44.8f)});
        var cfg=NavMesh.GetSettingsByID(0);Check(cfg.agentTypeID==0,"default built-in humanoid type unavailable");
        // Override only this bake, never modify global NavMeshProjectSettings.
        cfg.agentRadius=.24f;cfg.agentHeight=1.79f;cfg.agentSlope=45;cfg.agentClimb=.18f;
        cfg.overrideVoxelSize=true;cfg.voxelSize=.06f;cfg.overrideTileSize=true;cfg.tileSize=128;cfg.minRegionArea=.06f;
        var bounds=new Bounds(new Vector3(0,1.3f,5.4f),new Vector3(46,.0f+3.1f,44.8f));
        var report=cfg.ValidationReport(bounds);
        Check(report.Length==0,"invalid local navigation settings: "+string.Join("; ",report));
        var data=NavMeshBuilder.BuildNavMeshData(cfg,sources,bounds,Vector3.zero,Quaternion.identity);
        Check(data,"built-in NavMeshBuilder returned no data");
        try
        {
            // Validate before replacing the resource. Do not retain any temporary
            // editor registration, even when a test fails.
            var active=NavMesh.AddNavMeshData(data,Vector3.zero,Quaternion.identity);
            try
            {
                Check(active.valid,"could not register local NavMesh for verification");
                var filter=new NavMeshQueryFilter{agentTypeID=cfg.agentTypeID,areaMask=1<<0};
                Vector3 Sample(Vector3 p,string label)
                {
                    bool ok=NavMesh.SamplePosition(p,out var h,.48f,filter);
                    var d=h.position-p;
                    Check(ok&&Mathf.Abs(d.y)<.22f&&new Vector2(d.x,d.z).magnitude<.38f,
                        "nav sample unavailable "+label+" at "+p+" nearest "+h.position);
                    return h.position;
                }
                var visits=new List<(string name,Vector3 local)>{("F6",new Vector3(0,-.05f,-11f))};
                foreach(string n in new[]{"QA_WALK_10_EXT","QA_WALK_14_DINING_PUBLICAISLE","QA_WALK_16_COUNTER",
                    "QA_WALK_18_DINING_STAFFAPPROACH","QA_WALK_31_BOH_CLEAR","QA_WALK_32_KITCHEN_AISLE",
                    "QA_WALK_39_OFFICE_INSIDE","QA_WALK_35_BACK_AISLE"})
                {
                    Check(markers.ContainsKey(n),"missing navigation witness "+n);
                    visits.Add((n,basis.MultiplyPoint3x4(markers[n].position)));
                }
                visits.Add(("EXT_STAFF landing",new Vector3(-3.7f,.115f,19.28f)));
                var start=Sample(visits[0].local,visits[0].name);
                var from=start;
                for(int i=1;i<visits.Count;i++)
                {
                    var (name,pt)=visits[i];var target=Sample(pt,name);
                    var path=new NavMeshPath();
                    bool ok=NavMesh.CalculatePath(from,target,filter,path);
                    var corners=path.corners;
                    Check(ok&&path.status==NavMeshPathStatus.PathComplete&&corners.Length>1&&
                          (corners[corners.Length-1]-target).sqrMagnitude<.04f,"unreachable nav witness "+name+" from "+visits[i-1].name);
                    float metres=0;for(int j=1;j<corners.Length;j++)metres+=Vector3.Distance(corners[j],corners[j-1]);
                    Debug.Log($"POLLOS NAV PATH OK {visits[i-1].name} -> {name}: {corners.Length} corners, {metres:F2} m");
                    from=target;
                }
                var tri=NavMesh.CalculateTriangulation();Check(tri.indices.Length>=12,"no local navmesh triangles");
                Debug.Log($"POLLOS NAV OK {tri.indices.Length/3} triangles, {solidCount} static movement sources + lot, {walkableCount} floor sources, {dynamicCount} moving leaf solids excluded; {visits.Count-1} connected paths.");
            }
            finally{if(active.valid)active.Remove();}
            var saved=AssetDatabase.LoadAssetAtPath<NavMeshData>(NavigationPath);
            data.name="Los Pollos local walkable navigation";
            if(saved)
            {
                EditorUtility.CopySerialized(data,saved);EditorUtility.SetDirty(saved);
            }
            else{AssetDatabase.CreateAsset(data,NavigationPath);saved=data;}
            root.AddComponent<ABQ.PollosNavigation>().Configure(saved);
        }
        finally{if(data&&!AssetDatabase.Contains(data))Object.DestroyImmediate(data);}
    }
}

