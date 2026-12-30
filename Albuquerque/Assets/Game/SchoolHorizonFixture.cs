#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

namespace ABQ {
    public static class SchoolHorizonFixture {
        public static void Run() {
            var asset=Resources.Load<GameObject>("Landmarks/WalterSchool");
            if(!asset)throw new InvalidOperationException("Missing school asset");
            var root=new GameObject("School horizon QA");
            var eye=new GameObject("School horizon lens");var view=eye.AddComponent<Camera>();view.enabled=false;view.fieldOfView=60;view.farClipPlane=12500;view.aspect=16f/9;
            var frame=new RenderTexture(1280,720,0);view.targetTexture=frame;
            DistrictVisibility visibility=null;
            try {
                var site=Object.Instantiate(asset,root.transform,false);site.name="Walter White school site";
                site.transform.position=CityBuildings.SchoolCentre;Physics.SyncTransforms();
                var surfaces=site.GetComponentsInChildren<MeshRenderer>(true).Where(p=>!p.forceRenderingOff).ToArray();
                var physical=site.GetComponentsInChildren<Collider>(true).Where(c=>c.enabled).ToArray();
                var floor=Array.Find(physical,c=>c.name=="COL_SG_Fixed INT.Fieldhouse | sprung maple floor and slab");
                var ray=new Ray(site.transform.TransformPoint(new Vector3(19f,1f,-35f)),Vector3.down);
                void Require(bool good,string message){if(!good)throw new InvalidOperationException("School LOD: "+message);}
                Require(floor && floor.Raycast(ray,out _,2),"original fieldhouse has real ground");
                long Tris(Mesh m){long n=0;if(!m)return n;for(int s=0;s<m.subMeshCount;s++)n+=m.GetIndexCount(s)/3;return n;}
                long full=surfaces.Sum(r=>Tris(r.GetComponent<MeshFilter>()?.sharedMesh));
                visibility=new DistrictVisibility(root.transform);
                var shell=site.transform.Find("Horizon WalterSchool");
                Require(shell,"no distant mesh loaded");var display=shell.GetComponent<MeshRenderer>();var filter=shell.GetComponent<MeshFilter>();
                var origin=site.transform.position;
                void Go(float distance){eye.transform.position=origin+new Vector3(0,8,distance);eye.transform.LookAt(origin);visibility.Update(view,origin,false,false);}
                void Data(bool distant){Require(physical.All(c=>c.enabled) && floor.Raycast(ray,out _,2),"transition changed physical ground");
                    Require(surfaces.All(r=>r.forceRenderingOff==distant),"inconsistent original art visibility");}
                Go(5);Data(false);Require(!display.enabled && full>5000000 && surfaces.Length>1300,"normal campus replaced");
                Go(1150);Data(true);long mid=Tris(filter.sharedMesh);
                Require(display.enabled && filter.sharedMesh.name=="WalterSchool" && filter.sharedMesh.subMeshCount==1 && mid>60 && mid*15<full,"no effective one-draw middle shell");
                Go(6800);Data(true);long far=Tris(filter.sharedMesh);
                Require(display.enabled && filter.sharedMesh.name=="WalterSchoolSkyline" && far>20 && far<mid,"skyline not cheaper than middle shell");
                Go(52000);Data(true);Require(!display.enabled,"visible beyond camera reach");
                Go(5);Data(false);Require(!display.enabled,"shell stayed visible on return");
                Debug.Log($"ABQ SCHOOL HORIZON PASS original={full} renderers={surfaces.Length} nativeColliders={physical.Length} middle={mid} skyline={far}; near/middle/far/culled/near verified.");
            } finally {visibility?.Dispose();view.targetTexture=null;Object.DestroyImmediate(eye);Object.DestroyImmediate(frame);Object.DestroyImmediate(root);}
        }
    }
}
#endif
