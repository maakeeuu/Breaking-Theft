using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Probe
    {
        IEnumerator LightingOnly()
        {
            var sky=walker.Sky;
            var homes=PiermontDistrict.Homes;
            var cam=walker.view;
            var quality=walker.menu.Budget;
            var previous=new Pose(cam.transform.position,cam.transform.rotation);
            float fov=cam.fieldOfView;
            int mask=cam.cullingMask;
            bool walking=walker.enabled;
            var lounge=new Vector3(1.94f,.03f,-3.04f);
            Vector3 Site(float x,float z)=>new(x,Street.Height(new Vector3(x,0,z)),z);
            var porch=Site(4,-16.3f);

            IEnumerator Compare(string label,float minutes,Vector3 feet,float height,Vector3 aim,float angle)
            {
                var eye=feet+Vector3.up*height;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye));
                cam.fieldOfView=angle;
                HDCamera.GetOrCreate(cam).Reset();
                sky.Advance(minutes,feet,1);
                walker.MesaCar.World.UpdateDistricts(cam,feet,walker.menu.HighFps,false);
                // Discard the first lighting frames after requesting a fresh sky
                // cubemap, including the frames while shadow caches are updated.
                for(int i=0;i<8;i++){sky.Advance(minutes,feet,.05f);yield return null;}
                // A StandardRequest uses a separate HDRP history. Observe that
                // actual render, even when the window render loop is suspended.
                bool sampled=false,scattering=false,volumes=false;
                sky.MistPass.ObserveCamera=rendered=>{
                    if(rendered.camera!=cam || !cam.targetTexture)return;
                    var fog=rendered.volumeStack.GetComponent<Fog>();
                    sampled=fog!=null;
                    scattering=sampled && fog.enabled.value && rendered.frameSettings.IsEnabled(FrameSettingsField.AtmosphericScattering);
                    volumes=scattering && fog.enableVolumetricFog.value && rendered.frameSettings.IsEnabled(FrameSettingsField.Volumetrics);
                };
                try { yield return CaptureActualCamera(label); }
                finally { sky.MistPass.ObserveCamera=null; }
                Check(sampled && scattering && volumes==!quality.CheapLighting,
                    $"{label} submitted HDRP scattering sampled={sampled} haze={scattering} volume={volumes}");
                Debug.Log($"ABQ LIGHTING {label} sun={walker.sun.intensity:F1} EV={sky.ExposureEV:F2} volume={volumes} lamps={sky.FixtureCount} windows={homes.LitWindows} spill={homes.ActivePools}");
            }

            try
            {
                walker.enabled=false;
                cam.cullingMask=mask&~(1<<8);
                Check(homes!=null && homes.LitWindows>1500,"Piermont window positions decoded from real openings");
                sky.Advance(840,porch,1);
                float street=sky.ExposureEV;
                sky.Advance(840,lounge,1f/60);
                float entering=sky.ExposureEV;
                for(int i=1;i<60;i++)sky.Advance(840,lounge,1f/60);
                float second=sky.ExposureEV;
                sky.Advance(840,porch,1);
                for(int i=0;i<30;i++)sky.Advance(840,lounge,1f/30);
                Check(street>entering && entering>second && street-second>1 &&
                    Mathf.Abs(second-sky.ExposureEV)<.005f,"indoor adaptation independent of frame time");
                sky.Advance(840,porch,.33f);
                Check(sky.ExposureEV>second+.8f && sky.ExposureEV<street,"sunlit recovery is faster and bounded");
                Check(sky.FixtureCount>23,"lights in both playable houses");
                Check(!sky.StreetLit && !sky.StreetGlassLit && homes.Brightness==0 && homes.ActivePools==0,"no daylight pools");
                yield return Compare("01_HighSun",840,Site(-2,-21),1.58f,new(3.8f,1.9f,-3),60);
                yield return Compare("02_GoldenHour",1279,Site(18,-23.6f),1.6f,new(-90,12,-27),59);
                Check(walker.sun.intensity>80 && walker.sun.intensity<490,"sunset key light");
                yield return Compare("03_NightStreet",120,Site(2.8f,-26.2f),1.63f,new(8.7f,2.4f,-7.3f),61);
                Check(sky.StreetLit && sky.StreetGlassLit && homes.Brightness>.4f && walker.sun.intensity<16,"night lamps and moonlight");
                DayNight.StreetFixtureDown(true);
                sky.Advance(90,porch,1);
                Check(!sky.StreetLit && !sky.StreetGlassLit,"damaged streetlight stays dark after sky update");
                DayNight.StreetFixtureDown(false);
                Check(sky.StreetLit && sky.StreetGlassLit,"repaired streetlight follows clock");
                yield return Compare("04_Neighbours",1350,Site(23.3f,-26.2f),1.71f,new(30.8f,.78f,-37.4f),58);
                Check(homes.ActivePools<=8 && (quality.CheapLighting?homes.ActivePools==0:homes.ActivePools>0),"bounded local window light pool");
                yield return Compare("05_LivingRoom",1040,lounge,1.53f,new(-1.32f,1.22f,1.25f),68);
                yield return Compare("06_Lamps",110,lounge,1.53f,new(-1.32f,1.22f,1.25f),68);
                sky.Advance(830,porch,1);
                Check(!sky.StreetLit && !sky.StreetGlassLit && homes.Brightness==0 && homes.ActivePools==0,"reset to daylight after midnight");
            }
            finally
            {
                DayNight.StreetFixtureDown(false);
                cam.transform.SetPositionAndRotation(previous.position,previous.rotation);
                cam.fieldOfView=fov;cam.cullingMask=mask;
                HDCamera.GetOrCreate(cam).Reset();
                sky.Advance(walker.menu.SkyMinutes,walker.transform.position,1);
                walker.enabled=walking;
            }
            Debug.Log($"ABQ LIGHTING complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
