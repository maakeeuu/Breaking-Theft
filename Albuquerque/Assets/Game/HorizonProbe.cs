using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator MistOnly()
        {
            var cam=walker.view;
            var world=walker.MesaCar.World;
            walker.enabled=false;
            CapturingHead=true;
            cam.cullingMask&=~(1<<8);
            Check(Screen.width==1920 && Screen.height==1080,"1080p");
            IEnumerator Shot(string name,Vector3 eye,Vector3 aim,float far,double time,float wait)
            {
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                cam.fieldOfView=61;
                cam.farClipPlane=far;
                HDCamera.GetOrCreate(cam).Reset();
                walker.Sky.Advance(time,eye,1f);
                world.Stations.Advance(eye,walker.Sky.Sun.y,1);
                world.UpdateDistricts(cam,eye,false,false);
                yield return new WaitForSecondsRealtime(wait);
                yield return Snap(name);
            }
            foreach(int far in new[]{150,1500,36000})
                yield return Shot("Road"+far,new(52,5,-23),new(160,2,-23),far,950,.32f);
            foreach(int far in new[]{150,400})
                yield return Shot("Menaul"+far,new(300,35,-1806),new(0,0,-1799),far,950,.28f);
            yield return Shot("Sunset",new(75,3,-23),new(111,4,0),150,1290,.75f);
            yield return Shot("Night",new(75,3,-23),new(111,4,0),150,40,2.2f);
            CapturingHead=false;
        }

        IEnumerator HorizonOnly()
        {
            var menu=walker.menu;
            var cam=walker.view;
            var world=walker.MesaCar.World;
            var road=GameObject.Find("Street__FtTar").GetComponent<Renderer>().sharedMaterial;
            var streets=GameObject.Find("Open road network").GetComponentsInChildren<MeshRenderer>();
            var pavement=Array.Find(streets,r=>r.name.StartsWith("Road asphalt"));
            Check(Resources.Load<Texture2D>("NM/Sandia") && road.GetTexture("_BaseColorMap").name=="Blacktop" &&
                road.GetTexture("_NormalMap").name=="Blacktop normal" && pavement && pavement.sharedMaterial==road,
                "relief and shared asphalt");
            Check(Screen.width==1920 && Screen.height==1080,"1080p");
            Check(cam.farClipPlane==1500,"default 1.5 km");
            var warm=Resources.Load<ShaderVariantCollection>("ABQ/StreetVariants");
            var rubber=Resources.Load<Material>("ABQ/TireTracksShared");
            Check(warm && warm.variantCount==3 && warm.isWarmedUp && rubber && rubber.GetFloat("_Life")==75 &&
                Resources.Load<Material>("ABQ/ShotFxShared") && Resources.Load<Material>("ABQ/DesertDustShared"),
                "street variants and shared materials");
            menu.SetPaused(true);
            menu.Page(1);
            Check(menu.ProbeNavigateTo("DrawDistance") && menu.ProbeSamplingLayout(),"distance row fits");
            foreach(int metres in new[]{2000,3000,5000,10000,36000,150,400,800,1500})
            {
                menu.Navigate(1,0);
                yield return new WaitForEndOfFrame();
                Check(menu.DrawDistance==metres && cam.farClipPlane==metres,"distance "+metres);
                if(metres==36000)yield return Snap("Menu");
            }
            menu.Navigate(-1,0);
            Check(menu.DrawDistance==800,"previous distance");
            menu.Navigate(1,0);
            menu.SetPaused(false);
            yield return null;
            walker.enabled=false;
            // Hide IMGUI on the actual swapchain. A second HDRP render request
            // can reuse daytime ambient lighting after a clock jump.
            CapturingHead=true;
            cam.cullingMask&=~(1<<8);
            var centre=CityBuildings.CarWashCentre;
            var shell=GameObject.Find("Horizon A1ACarWash").GetComponent<MeshRenderer>();
            var filter=shell.GetComponent<MeshFilter>();
            var station=GameObject.Find("Horizon SolMesa");
            Check(station && shell.sharedMaterial==station.GetComponent<Renderer>().sharedMaterial &&
                shell.sharedMaterial.enableInstancing,"shared horizon material");
            Check(QualitySettings.streamingMipmapsActive && Texture.streamingTextureCount>0,"streaming maps "+Texture.streamingTextureCount);
            Check(GraphicsSettings.useScriptableRenderPipelineBatching && RenderPipelineManager.currentPipeline!=null,
                "HDRP renders to an active window with SRP batching");
            Debug.Log($"ABQ HORIZON SRP batching={GraphicsSettings.useScriptableRenderPipelineBatching}, active GPU={SystemInfo.graphicsDeviceName}");
            void PlaceEye(Vector3 eye,Vector3 aim,float far,double time=950)
            {
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                cam.fieldOfView=61;
                cam.farClipPlane=far;
                HDCamera.GetOrCreate(cam).Reset();
                walker.Sky.Advance(time,eye,1f);
                world.Stations.Advance(eye,walker.Sky.Sun.y,1);
                world.UpdateDistricts(cam,eye,false,false);
            }
            var frames=new FrameTiming[1];
            IEnumerator Sample()
            {
                for(int i=0;i<30;i++)yield return null;
                var values=new float[64];
                double gpu=0;
                int measured=0;
                for(int i=0;i<values.Length;i++)
                {
                    FrameTimingManager.CaptureFrameTimings();
                    yield return null;
                    values[i]=Time.unscaledDeltaTime*1000;
                    if(FrameTimingManager.GetLatestTimings(1,frames)>0 && frames[0].gpuFrameTime>0)
                    {gpu+=frames[0].gpuFrameTime;measured++;}
                }
                Check(measured>0 || !FrameMetrics,"frame timings available");
                Array.Sort(values);
                Debug.Log($"ABQ HORIZON SAMPLE {cam.farClipPlane} m, n=64 median={values[32]:F2}ms p95={values[60]:F2}ms GPU mean={(measured>0?gpu/measured:0):F2}ms samples={measured}");
            }
            Vector3 street=new(52,5,-23);
            Vector3 ahead=new(160,2,-23);
            foreach(int far in new[]{150,1500,36000})
            {
                PlaceEye(street,ahead,far);
                yield return Sample();
                if(far!=1500)yield return Snap("Road"+far);
            }
            int paint=0,active=0;
            foreach(var r in streets)if(r.name.StartsWith("Road markings")){paint++;if(r.enabled)active++;}
            Check(active>0 && active<paint,$"visible paint sectors {active}/{paint} at maximum distance");
            PlaceEye(centre+new Vector3(-75,18,-540),centre,150);
            Check(!shell.enabled,"outside minimum");
            PlaceEye(centre+new Vector3(-75,18,-540),centre,1500);
            Check(shell.enabled && filter.sharedMesh.name=="A1ACarWash","medium shell");
            yield return Snap("Middle");
            PlaceEye(centre+Vector3.back*2600,centre,36000);
            Check(shell.enabled && filter.sharedMesh.name=="A1ACarWashSkyline","skyline");
            var front=centre+new Vector3(-31,5.5f,-42);
            PlaceEye(front,centre+Vector3.up*2,1500);
            Check(!shell.enabled,"restored close view");
            for(int i=0;i<24;i++)yield return null;
            yield return Snap("Day");
            PlaceEye(new Vector3(75,3,-23),new Vector3(111,4,0),36000,1290);
            // Let the asynchronous sky cubemap and ambient probe catch up after the clock jump.
            yield return new WaitForSecondsRealtime(.55f);
            yield return Snap("Sunset");
            PlaceEye(new Vector3(75,3,-23),new Vector3(111,4,0),36000,40);
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Snap("Night");
            PlaceEye(new Vector3(221,105,-58),new Vector3(50,0,9),36000,970);
            yield return new WaitForSecondsRealtime(.55f);
            yield return Snap("Overlook");
            foreach(int far in new[]{150,36000})
            {
                PlaceEye(new Vector3(300,35,-1806),new Vector3(0,0,-1799),far);
                yield return Snap("Menaul"+far);
            }
            var campus=GameObject.Find("Walter White school site");
            Check(campus,"campus present");
            if(campus)
            {
                var aim=campus.transform.TransformPoint(new Vector3(1,2.1f,-12));
                var ray=new Vector3(.43f,.27f,1).normalized;
                var proxy=campus.transform.Find("Horizon WalterSchool").GetComponent<Renderer>();
                PlaceEye(aim+ray*90,aim,36000);
                var parts=campus.GetComponentsInChildren<MeshRenderer>(true);
                var before=Array.ConvertAll(parts,r=>r.forceRenderingOff);
                var colliders=campus.GetComponentsInChildren<Collider>(true);
                var solid=Array.ConvertAll(colliders,c=>c.enabled);
                PlaceEye(aim+ray*550,aim,36000);
                int hidden=0,unexpected=0;
                for(int i=0;i<parts.Length;i++)
                {
                    if(before[i] || !parts[i].forceRenderingOff)continue;
                    string name=parts[i].name;
                    if(name.StartsWith("INT.",StringComparison.Ordinal) || name.StartsWith("LAB.",StringComparison.Ordinal))hidden++;
                    else unexpected++;
                }
                Check(!proxy.enabled && hidden>100 && unexpected==0,$"campus fittings hidden={hidden}/{parts.Length} exterior lost={unexpected}");
                yield return Snap("CampusStreet");
                PlaceEye(aim+ray*1450,aim,36000);
                Check(proxy.enabled && proxy.GetComponent<MeshFilter>().sharedMesh.name=="WalterSchool","campus shell at medium distance");
                PlaceEye(aim+ray*3700,aim,36000);
                Check(proxy.enabled && proxy.GetComponent<MeshFilter>().sharedMesh.name=="WalterSchoolSkyline","campus skyline at long distance");
                PlaceEye(aim+ray*90,aim,36000);
                bool restored=!proxy.enabled;
                for(int i=0;i<parts.Length;i++)restored&=before[i]==parts[i].forceRenderingOff;
                for(int i=0;i<colliders.Length;i++)restored&=solid[i]==colliders[i].enabled;
                Check(restored,"campus restored with all original render flags and colliders");
                yield return Snap("CampusReturn");
            }
            CapturingHead=false;
        }
    }
}
