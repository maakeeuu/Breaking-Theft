using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator PPhoto(string name,Vector3 eye,Vector3 aim,float fov)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){Check(false,"photo requires real GPU "+name);yield break;}
            var cam=walker.view;var oldPos=new Pose(cam.transform.position,cam.transform.rotation);int mask=cam.cullingMask;float field=cam.fieldOfView;
            var rt=RenderTexture.GetTemporary(Mathf.Clamp(Screen.width,960,1920),Mathf.Clamp(Screen.height,540,1080),24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var shot=new RenderPipeline.StandardRequest{destination=rt};Texture2D tex=null;var active=RenderTexture.active;
            try{
                if(!RenderPipeline.SupportsRenderRequest(cam,shot)){Check(false,"HDRP cannot render "+name);yield break;}
                // Do not disable Walk: OnDisable resets gameplay/sound systems. Hold the
                // camera pose only for each explicit render, not during any simulated step.
                for(int s=0;s<5;s++){
                    yield return null;
                    cam.transform.GetPositionAndRotation(out oldPos.position,out oldPos.rotation);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye,Vector3.up));cam.fieldOfView=fov;cam.cullingMask=mask&~(1<<8);
                    if(s==0)HDCamera.GetOrCreate(cam).Reset();RenderPipeline.SubmitRenderRequest(cam,shot);
                    cam.fieldOfView=field;cam.cullingMask=mask;cam.transform.SetPositionAndRotation(oldPos.position,oldPos.rotation);
                }
                RenderTexture.active=rt;tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply(false);
                bool valid=HasPicture(tex);Check(valid,"Pollos real HDRP image "+name);WriteUniqueFrame(name+(valid?".png":".invalid.png"),tex);
                Debug.Log($"POLLOS PHOTO {name} eyeLocal={pollosSite.InverseTransformPoint(eye):F3} aimLocal={pollosSite.InverseTransformPoint(aim):F3} fov={fov:F2} clock={walker.menu.Clock.Now:O} res={rt.width}x{rt.height}");
            }finally{cam.fieldOfView=field;cam.cullingMask=mask;cam.transform.SetPositionAndRotation(oldPos.position,oldPos.rotation);RenderTexture.active=active;if(tex)Destroy(tex);RenderTexture.ReleaseTemporary(rt);HDCamera.GetOrCreate(cam).Reset();}
        }
        IEnumerator PViews()
        {
            yield return PF6(4);var clock=walker.menu.Clock;var date=clock.Now.Date;
            clock.SkipTo(date.AddDays(1).AddHours(14));yield return Hold(Vector2.zero,1.3f);
            Check(walker.Sky.Sun.y>.5f,"Pollos daylight sky for captures");
            yield return PPhoto("Day_Front",PW(.8f,1.62f,-21),PW(0,2.1f,-4),57);
            yield return PPhoto("Day_Parking",PW(-16.5f,1.64f,-23),PW(0,1.55f,-2),65);
            yield return PPhoto("Day_Left",PW(-16,1.64f,8),PW(-6.8f,2f,6),67);
            yield return PPhoto("Day_Right",PW(16.5f,1.64f,8),PW(7,1.6f,8),67);
            yield return PPhoto("Day_Rear",PW(11.5f,1.68f,26.8f),PW(0,2.4f,17.4f),64);
            yield return PPhoto("Day_Roof",PW(-15,19,-13),PW(.5f,1.8f,6.8f),68);
            var cameras=PM("QA_CAM_");bool cust=false,kitchen=false,office=false,cash=false,menu=false,service=false;
            foreach(var c in cameras){
                var label=c.name.Substring("QA_CAM_".Length);var look=PM1("QA_LOOK_"+label);
                Check(look,"Pollos matched still target "+label);if(!look)continue;
                if(label.Length>58||label.IndexOfAny(Path.GetInvalidFileNameChars())>=0){Check(false,"invalid QA camera label "+label);continue;}
                var s=label.ToUpperInvariant();cust|=s.Contains("DIN")||s.Contains("HALL");kitchen|=s.Contains("KITCH")||s.Contains("COOK");office|=s.Contains("OFFICE");cash|=s.Contains("CASH")||s.Contains("COUNTER");menu|=s.Contains("MENU");service|=s.Contains("SERV")||s.Contains("CORR")||s.Contains("BOH")||s.Contains("STORE");
                yield return PPhoto("Day_"+label,c.position,look.position,60f);
            }
            // Only optical inspection viewpoints; no key-frame is labelled a screen match without external comparison.
            if(!cust)yield return PPhoto("Day_DiningRoom",PW(-5.65f,1.59f,-2.4f),PW(.75f,1.16f,4.7f),70);
            if(!cash)yield return PPhoto("Day_Cashier",PW(.25f,1.6f,3.8f),PW(-.12f,1.45f,8.35f),65);
            if(!menu)yield return PPhoto("Day_Menu",PW(-.2f,1.68f,4.95f),PW(-.12f,2.3f,9.24f),48);
            if(!kitchen)yield return PPhoto("Day_Kitchen",PW(4.5f,1.65f,10.6f),PW(-3.2f,1.27f,14.3f),65);
            if(!service)yield return PPhoto("Day_Service",PW(-3.6f,1.6f,16.3f),PW(-2.2f,1.5f,11.3f),63);
            if(!office)yield return PPhoto("Day_Office",PW(4.68f,1.58f,14.15f),PW(5.3f,1.2f,17.7f),66);
            clock.SkipTo(date.AddDays(2).AddHours(1));yield return Hold(Vector2.zero,1.45f);
            Check(walker.Sky.Moon.y>0&&walker.sun.intensity<35,"Pollos actual night for matched still");
            yield return PPhoto("Night_Front",PW(.8f,1.62f,-21),PW(0,2.1f,-4),57);
            yield return PPhoto("Night_Dining",PW(-5.65f,1.59f,-2.4f),PW(.75f,1.16f,4.7f),70);
            clock.SkipTo(date.AddDays(2).AddHours(14));yield return Hold(Vector2.zero,.45f);
        }
        IEnumerator PProfile()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){Check(false,"Pollos profiling requires real graphics backend");yield break;}
            yield return PF6(4);var sync=QualitySettings.vSyncCount;var target=Application.targetFrameRate;
            try{
                QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
                yield return Hold(Vector2.zero,2.2f);yield return SampleFrames("Pollos_front",5000,3500);
                var stations=PM("QA_WALK_");var inside=stations.FirstOrDefault(t=>t.name.Contains("CASH")||t.name.Contains("COUNTER")||t.name.Contains("DIN"));
                var at=inside?inside.position:PW(.1f,.115f,2.7f);
                yield return Place(at.x,at.z,0,at.y);walker.SetOrbit(0,10,1.8f);yield return Hold(Vector2.zero,2.2f);yield return SampleFrames("Pollos_dining",5000,3500);
                yield return PF6(0);yield return Hold(Vector2.zero,2.2f);yield return SampleFrames("Pollos_distant_Walter_control",5000,3500);
            }finally{QualitySettings.vSyncCount=sync;Application.targetFrameRate=target;}
        }

        bool pRecording;int pFilmFrames,pInvalid;
        IEnumerator PFilmFrames(string dest)
        {
            var cam=walker.view;
            const int w=1024,h=576;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var shot=new RenderPipeline.StandardRequest{destination=rt};Texture2D tex=null;
            try{
                if(!RenderPipeline.SupportsRenderRequest(cam,shot)){Check(false,"Film requires live HDRP GPU camera");yield break;}
                tex=new Texture2D(w,h,TextureFormat.RGB24,false);
                using(var csv=new StreamWriter(Path.Combine(dest,"timing.csv"))){
                    csv.WriteLine("image,unityFrame,gameTime,realTime,x,y,z,yaw");
                    while(pRecording&&pFilmFrames<6000){
                        yield return new WaitForEndOfFrame();if(!pRecording)break;
                        var old=RenderTexture.active;
                        try{
                            RenderPipeline.SubmitRenderRequest(cam,shot);RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply(false);
                            bool ok=HasPicture(tex);if(!ok)pInvalid++;
                            ++pFilmFrames;
                            File.WriteAllBytes(Path.Combine(dest,pFilmFrames.ToString("D6")+".jpg"),tex.EncodeToJPG(80));
                            var p=transform.position;csv.WriteLine(FormattableString.Invariant($"{pFilmFrames},{Time.frameCount},{Time.timeAsDouble:F4},{Time.realtimeSinceStartupAsDouble:F4},{p.x:F3},{p.y:F3},{p.z:F3},{cam.transform.eulerAngles.y:F2}"));
                        }finally{RenderTexture.active=old;}
                    }
                }
            }finally{if(tex)Destroy(tex);RenderTexture.ReleaseTemporary(rt);}
        }
        IEnumerator PFilm()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null){Check(false,"film cannot use null GPU");yield break;}
            string dest=Path.Combine(folder,"tour_frames");
            if(Directory.Exists(dest)){Check(false,"refuse to overwrite film frames: "+dest);yield break;}
            Directory.CreateDirectory(dest);
            var old=Time.captureFramerate;
            try{
                pTourYaw=0;Time.captureFramerate=15;pRecording=true;pFilmFrames=pInvalid=0;
                var recording=StartCoroutine(PFilmFrames(dest));yield return Hold(Vector2.zero,.7f);
                yield return PPerimeter();if(pollosArrived)yield return POrderedWalk(true);
                yield return Hold(Vector2.zero,1.1f);pRecording=false;yield return recording;
                Check(pFilmFrames>45&&pFilmFrames<6000&&pInvalid==0,$"Pollos native player camera film: {pFilmFrames} unique captures, {pInvalid} black/pink, 15 simulated frames/s (silent)");
            }finally{pRecording=false;Time.captureFramerate=old;}
        }
    }
}