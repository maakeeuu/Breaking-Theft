using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // Activated only by -abqTest -abqSaulOffice. Uses the actual city, controller, clock, and player HDRP camera.
    public sealed partial class Probe
    {
        IEnumerator SaulOfficeOnly()
        {
            var args=Environment.GetCommandLineArgs(); int opt=Array.IndexOf(args,"-saulOutput");
            if(opt>=0 && opt+1<args.Length){ folder=Path.GetFullPath(args[opt+1]); Directory.CreateDirectory(folder); }
            var site=GameObject.Find("Saul Goodman office site");
            Check(site && !GameObject.Find("Saul strip mall"),"unique authored office replaces proxy");
            if(!site){Application.Quit(1);yield break;}
            var centre=site.transform.position;
            Vector3 W(float x,float y,float z)=>centre+new Vector3(x,y,z);
            var solids=site.GetComponentsInChildren<Collider>();
            var rr=site.GetComponentsInChildren<MeshRenderer>();
            Check(rr.Length>10 && rr.All(r=>r.sharedMaterial && r.sharedMaterial.shader.name=="HDRP/Lit"),"HDRP render/material coverage: "+rr.Length);
            Check(solids.Length>=10 && solids.All(c=>c is BoxCollider && !c.isTrigger),"simple physical collision proxies: "+solids.Length);
            Check(site.transform.Find("Interior") && site.transform.Find("Architecture") && site.transform.Find("SaulBranding") && site.transform.Find("Environment"),"four imported Blender assemblies");
            Check(rr.All(r=>r.bounds.max.y<40 && r.bounds.size.magnitude<120),"asset dimensions in metres");
            Check(site.GetComponentsInChildren<LODGroup>().Length>=4,"authored location uses distance-based rendering");
            bool HitsSite(Vector3 origin, Vector3 dir, float distance, out string hitName)
            {
                hitName="";
                foreach(var h in Physics.RaycastAll(origin,dir,distance,1,QueryTriggerInteraction.Ignore))
                    if(h.collider.transform.IsChildOf(site.transform)){hitName=h.collider.name;return true;}
                return false;
            }
            Physics.SyncTransforms();
            Check(!HitsSite(W(0,1.08f,-6.0f),Vector3.forward,1.5f,out var obstruction),"centre of open entrance clear: "+obstruction);
            Check(HitsSite(W(-3f,1.3f,-6.2f),Vector3.forward,1.25f,out var glass),"window prevents walking into front glass: "+glass);
            Check(HitsSite(W(-2f,1.35f,11),Vector3.back,3.8f,out var wall),"rear shell stops player: "+wall);
            Check(HitsSite(W(0,3,-4.75f),Vector3.down,3.6f,out var floor),"solid waiting room floor: "+floor);
            var roadBox=Physics.OverlapBox(new Vector3(420,1.45f,320),new Vector3(21,1.35f,4f),Quaternion.identity,1,QueryTriggerInteraction.Ignore);
            Check(!roadBox.Any(c=>c.transform.IsChildOf(site.transform)),"frontage road and vehicle envelope clear");
            // Four wheels remain supported from road shoulder into a marked bay; use a full car-sized envelope.
            var lane=W(4.54f,.95f,-22f);
            var ingress=Physics.BoxCastAll(lane,new Vector3(.94f,.77f,2.1f),Vector3.forward,Quaternion.identity,10f,1,QueryTriggerInteraction.Ignore);
            Check(!ingress.Any(h=>h.collider.transform.IsChildOf(site.transform)),"car-sized passage from road to a marked parking bay");
            bool supported=true;
            foreach(float x in new[]{3.82f,5.25f})foreach(float z in new[]{-18.55f,-15.0f,-12.1f})
                supported &= HitsSite(W(x,.6f,z),Vector3.down,.8f,out _);
            Check(supported,"both wheel tracks supported by actual parking slab");
            // Traverse the front door under normal Walk input. The only setup teleport is into the parking lot.
            yield return Place(centre.x,centre.z-9f,0,0);
            walker.SetOrbit(0,8,2.1f);
            yield return Visit(centre.x,centre.z-4.1f);
            Check(!blocked && transform.position.z>centre.z-5.0f, "actual player walked through open front door");
            yield return Visit(centre.x+2.10f,centre.z-2.7f);
            yield return Visit(centre.x+2.10f,centre.z+3.0f);
            Check(!blocked && transform.position.z>centre.z+2.5f,"actual player walked through reception into private office");
            yield return Visit(centre.x+2.10f,centre.z-.4f);
            Check(!blocked && transform.position.z<centre.z,"player returned through clear private doorway");
            var date=walker.menu.Clock.Now.Date;
            walker.menu.Clock.SkipTo(date.AddHours(14));
            yield return Hold(Vector2.zero,.8f);
            var cam=walker.view;
            IEnumerator Capture(string label,Vector3 station,Vector3 target,float fov)
            {
                bool was=walker.enabled; int layers=cam.cullingMask;float fo=cam.fieldOfView;
                var pose=new Pose(cam.transform.position,cam.transform.rotation);
                try
                {
                    CapturingHead=true;walker.enabled=false;cam.cullingMask=layers&~(1<<8);
                    cam.transform.SetPositionAndRotation(station,Quaternion.LookRotation(target-station));
                    cam.fieldOfView=fov;HDCamera.GetOrCreate(cam).Reset();
                    // A hidden/minimized player on Windows may not present a desktop backbuffer.
                    // Ask the active HDRP to render THIS live game camera, with its normal pipeline/volumes,
                    // into an explicit target instead of ScreenCapture of that missing backbuffer.
                    int width=Mathf.Max(640,Screen.width), height=Mathf.Max(360,Screen.height);
                    var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    var request=new RenderPipeline.StandardRequest{destination=rt};
                    var prior=RenderTexture.active;Texture2D image=null;
                    try
                    {
                        Check(RenderPipeline.SupportsRenderRequest(cam,request),"HDRP player camera supports offscreen capture "+label);
                        for(int sample=0;sample<4;sample++)
                        {
                            yield return null;
                            RenderPipeline.SubmitRenderRequest(cam,request);
                        }
                        RenderTexture.active=rt;
                        image=new Texture2D(width,height,TextureFormat.RGB24,false);
                        image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply(false);
                        Check(HasPicture(image),label+" rendered by player camera");
                        File.WriteAllBytes(Path.Combine(folder,label+".png"),image.EncodeToPNG());
                        Debug.Log($"SAUL CAMERA {label}: {cam.name}, eye={station}, aim={target}, FOV={fov}, mask={cam.cullingMask}, {width}x{height}");
                    }
                    finally
                    {
                        RenderTexture.active=prior;if(image)Destroy(image);RenderTexture.ReleaseTemporary(rt);
                    }
                }
                finally
                {
                    cam.transform.SetPositionAndRotation(pose.position,pose.rotation);
                    cam.fieldOfView=fo;cam.cullingMask=layers;HDCamera.GetOrCreate(cam).Reset();
                    walker.enabled=was;CapturingHead=false;
                }
            }
            yield return Capture("01_Road_Day",W(-10,1.62f,-26),W(0,3.55f,-4),57);
            yield return Capture("02_Facade",W(0,2.3f,-22.3f),W(0,3.2f,-4.8f),62);
            yield return Capture("03_Parking_Angle",W(10.2f,1.62f,-15.8f),W(0,2.55f,-5.45f),66);
            yield return Capture("04_Door_Player",W(-1.6f,1.61f,-9.6f),W(0,1.65f,-5),69);
            yield return Capture("05_Roof_Service",W(18,16,14),W(0,3,1),63);
            yield return Capture("06_Rear_Side",W(21,2.1f,16.9f),W(1,2.45f,6.6f),64);
            yield return Capture("07_Sign_Detail",W(2.4f,3.4f,-12.1f),W(0,4.0f,-5.5f),62);
            yield return Capture("08_Reception",W(0,1.58f,-4.8f),W(1.0f,1.45f,.65f),76);
            yield return Capture("09_Office",W(2.05f,1.55f,2.1f),W(0,1.47f,7.9f),72);
            walker.menu.Clock.SkipTo(date.AddDays(1).AddHours(1));
            yield return Hold(Vector2.zero,1.05f);
            Check(walker.Sky.Moon.y>0,"real evening sky active for night view");
            yield return Capture("10_Frontage_Night",W(-5,1.62f,-23),W(0,3.15f,-4.8f),60);
            Debug.Log($"SAUL OFFICE PLAYER complete. Passed = {!failed}; evidence={folder}");
            Application.Quit(failed?1:0);
        }
    }
}
