using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ {
    public sealed partial class Probe {
        // Explicit isolated player only. Actual player camera and district renderer; no stage teleport,
        // saves, menu, production preferences, scene edits, brightness tricks or replacement camera.
        internal IEnumerator CheckSchoolHorizonRuntime() {
            Check(Active && Application.companyName=="ABQ QA" && Application.productName.StartsWith("Breaking Theft QA ",StringComparison.Ordinal) &&
                Array.IndexOf(Environment.GetCommandLineArgs(),"-abqSchoolHorizon")>=0 && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"school horizon isolated real GPU");
            if(failed)yield break;
            var site=GameObject.Find("Walter White school site");var view=walker.view;var world=walker.MesaCar.World;
            var proxy=site?site.transform.Find("Horizon WalterSchool"):null;
            Check(site && proxy && view && view.isActiveAndEnabled,"live campus, two-level horizon object and active player camera");if(failed)yield break;
            var display=proxy.GetComponent<MeshRenderer>();var filter=proxy.GetComponent<MeshFilter>();
            var floor=Array.Find(site.GetComponentsInChildren<Collider>(),c=>c.name=="COL_SG_Fixed INT.Fieldhouse | sprung maple floor and slab");
            var physical=site.GetComponentsInChildren<Collider>(true).Where(c=>c.enabled).ToArray();
            var ray=new Ray(site.transform.TransformPoint(new Vector3(19f,1f,-35f)),Vector3.down);
            var aim=site.transform.TransformPoint(new Vector3(1f,2.1f,-12f));var axis=new Vector3(.43f,.27f,1f).normalized;
            var prior=new Pose(view.transform.position,view.transform.rotation);float fov=view.fieldOfView,far=view.farClipPlane;bool walking=walker.enabled;
            var skyTime=walker.menu.SkyMinutes;
            try {
                walker.enabled=false;view.fieldOfView=60;view.farClipPlane=20000;
                float scale=Mathf.Clamp(Mathf.Max(540f,view.pixelHeight)*.5f/Mathf.Tan(30f*Mathf.Deg2Rad)/920f,.55f,4f);
                void Place(float range){var eye=aim+axis*range;view.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));HDCamera.GetOrCreate(view).Reset();
                    walker.Sky.Advance(860,eye,1f);world.UpdateDistricts(view,walker.transform.position,false,false);}
                Place(96f);
                var original=site.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r!=display && !r.forceRenderingOff).ToArray();
                Check(original.Length>=1300,"normal campus native renderers restored before sampling: "+original.Length);
                if(failed)yield break;
                IEnumerator Sample(string name,float range,string expected){
                    Place(range);yield return new WaitForSecondsRealtime(.32f);
                    bool off=expected!=null;Check(display.enabled==off && (!off || filter.sharedMesh && filter.sharedMesh.name==expected) &&
                        original.All(r=>r && r.forceRenderingOff==off),$"{name} distance={range:F0}m original={original.Length}, proxy={(display.enabled?filter.sharedMesh.name:"off")}");
                    Check(physical.All(c=>c && c.enabled) && floor && floor.Raycast(ray,out var h,2f) && Mathf.Abs(h.point.y-site.transform.TransformPoint(new Vector3(19f,.24f,-35f)).y)<.03f,
                        $"{name} original {physical.Length} colliders and fieldhouse ground remain live");
                    yield return CaptureActualCamera(name);
                }
                yield return Sample("01_School_Near",96f,null);
                yield return Sample("02_School_Middle",1200f*scale+100f,"WalterSchool");
                yield return Sample("03_School_Skyline",3100f*scale+200f,"WalterSchoolSkyline");
                yield return Sample("04_School_Near_Return",96f,null);
            } finally {view.transform.SetPositionAndRotation(prior.position,prior.rotation);view.fieldOfView=fov;view.farClipPlane=far;
                HDCamera.GetOrCreate(view).Reset();walker.Sky.Advance(skyTime,prior.position,1f);world.UpdateDistricts(view,walker.transform.position,walker.menu.HighFps,false);walker.enabled=walking;}
        }
    }
}
