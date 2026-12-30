using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // Opt-in QA commands exercise exactly the same map input handler as the
    // keyboard, mouse and controller dispatcher. No test-only route algorithm.
    public sealed partial class PauseMenu
    {
        internal void MapPerfPrepare()
        {
            // No preferences or settings files: this opt-in process has a
            // fixed HUD state, time, and road guidance for both compared modes.
            HudVisible=true;fpsVisible=false;timeInRoom=20f;enteredAt=0f;
            mapPerfFreezeClock=true;
            Vector3 p=MapPlayerPosition;
            SetNavigationDestination(new Vector2(p.x,p.z),new Vector2(330,-500));
        }
        internal void MapPerfBegin()
        {
            mapPerfSampleCount=0;mapPerfDrawTicks=new long[8192];mapPerfDashCalls=new int[8192];
        }
        internal (int count,long[] ticks,int[] dashes,bool original) MapPerfEnd()
        {
            var result=(mapPerfSampleCount,mapPerfDrawTicks,mapPerfDashCalls,mapOriginalDashes);
            mapPerfDrawTicks=null;mapPerfDashCalls=null;mapPerfFreezeClock=false;
            return result;
        }
        internal void MapProbeCommand(Vector2 axis=default,float zoomDelta=0f,bool submit=false,bool clear=false,bool recenter=false,bool overview=false)
        {
            Measure();Rect r=MapViewportRect();
            ApplyMapInput(r,new MapInput(axis,r.center,zoomDelta,.05f,submit,clear,recenter,overview));
        }
        internal void MapProbePanTo(Vector2 world)
        {
            Measure();Rect r=MapViewportRect();Vector2 cursor=r.center;
            ApplyMapInput(r,new MapInput(Vector2.zero,cursor,0,.05f,dragStart:true,dragHeld:true));
            Vector2 before=MapWorldAtMouse(r,false);
            float size=MapViewSize(r,StreetMapFor(true));
            Vector2 delta=new Vector2(before.x-world.x,world.y-before.y)*size;
            ApplyMapInput(r,new MapInput(Vector2.zero,cursor+delta,0,.05f,dragHeld:true));
            ApplyMapInput(r,new MapInput(Vector2.zero,cursor+delta,0,.05f));
        }
        internal Vector2 MapProbeCentre(){Measure();return MapWorldAtMouse(MapViewportRect(),false);}
        internal float MapProbeZoom=>zoom;
        internal bool MapProbeCity=>StreetMapFor(true);
        internal bool MapProbeOverview=>mapOverview;
        internal bool MapProbeHasTarget=>navigationHasTarget;
        internal Vector2 MapProbeRawTarget=>navigationRawTarget;
        internal Vector2 MapProbeStart=>navigationRoute!=null&&navigationRoute.Count>0?navigationRoute[0]:new Vector2(float.NaN,float.NaN);
        internal float MapProbeLength
        {
            get
            {
                float result=0;
                if(navigationRoute!=null)for(int i=1;i<navigationRoute.Count;i++)result+=Vector2.Distance(navigationRoute[i-1],navigationRoute[i]);
                return result;
            }
        }
        internal string MapProbeLocation=>Location;
        internal (string title,string subtitle) MapProbeSplash=>MapLocationSplash(player.position,enteredAt<=0);
        internal Rect MapProbePixels(){Measure();return Pixels(MapViewportRect());}
        internal Vector2 MapProbePixelPoint(Vector2 point)=>point*scale;
        internal float MapProbeScale=>scale;
        internal (Rect marker,Rect label,float textWidth) MapProbeLosPollosPixels()
        {
            Rect r=MapViewportRect();Vector3 p=MapPlayerPosition;
            float size=MapViewSize(r,true);
            // Actual DrawStreet is inside GUI.BeginGroup(Pixels(r)). Round the
            // local marker/label independently and then translate by the
            // rounded group origin, exactly like the real draw calls. Rounding
            // one absolute rectangle can sample the background at small sizes.
            Vector2 origin=r.size*.5f+new Vector2(-p.x+mapPan.x,p.z+mapPan.y)*size;
            Vector2 groupOrigin=Pixels(r).position;
            for(int i=0;i<MapBuildings.Length;i++)
            {
                var site=MapBuildings[i];if(site.label!="Los Pollos Hermanos")continue;
                Vector2 c=origin+new Vector2(site.centre.x,-site.centre.y)*size;
                float w=Mathf.Max(8f,site.size.x*size),h=Mathf.Max(8f,site.size.y*size);
                Rect marker=Pixels(new Rect(c.x-w*.5f,c.y-h*.5f,w,h));marker.position+=groupOrigin;
                Rect label=Pixels(mapLabelRects[i]);label.position+=groupOrigin;
                return (marker,label,mapLabelWidths[i]*scale);
            }
            return default;
        }
        internal Vector2 MapProbeArrowAtRight()
        {
            Measure();Rect r=MapViewportRect();Vector3 p=MapPlayerPosition;
            float size=MapViewSize(r,true);
            MapProbePanTo(new Vector2(p.x-(r.width*.5f-1f)/size,p.z));
            Vector2 origin=r.center+new Vector2(-p.x+mapPan.x,p.z+mapPan.y)*size;
            return origin+new Vector2(p.x,-p.z)*size;
        }
    }

    public sealed partial class Probe
    {
        // Read the exact saved backbuffer frame, not a second render. A bright
        // UI alone is insufficient to pass the marker/atlas regressions.
        Texture2D ReadMapFrame(string name)
        {
            var frame=new Texture2D(2,2,TextureFormat.RGBA32,false);
            string path=Path.Combine(folder,name+".png");
            if(File.Exists(path)&&frame.LoadImage(File.ReadAllBytes(path)))return frame;
            Destroy(frame);
            if(AuditLogicOnly)Debug.LogWarning("ABQ UI PIXEL CHECK NOT RUN (hidden swap chain pixel analysis) "+name);
            else Check(false,name+" exact PNG readback");
            return null;
        }
        static Color32 MapPixel(Color32[] pixels,int width,int height,int x,int y)
            =>pixels[(height-1-y)*width+x];
        void CheckMapArrowPixels(PauseMenu menu,Vector2 rawPoint)
        {
            var frame=ReadMapFrame("MapArrowClipped");if(!frame)return;
            try
            {
                var pixels=frame.GetPixels32();Rect viewport=menu.MapProbePixels();
                Vector2 point=menu.MapProbePixelPoint(rawPoint);float scale=menu.MapProbeScale;
                int radius=Mathf.CeilToInt(100f*scale),inside=0,outside=0;
                int minX=frame.width,minY=frame.height,maxX=-1,maxY=-1;
                for(int y=Mathf.Max(0,Mathf.FloorToInt(point.y)-radius);y<Mathf.Min(frame.height,Mathf.CeilToInt(point.y)+radius);y++)
                for(int x=Mathf.Max(0,Mathf.FloorToInt(point.x)-radius);x<Mathf.Min(frame.width,Mathf.CeilToInt(point.x)+radius);x++)
                {
                    Color32 c=MapPixel(pixels,frame.width,frame.height,x,y);
                    if(c.g<=c.r+15 || c.g<=c.b+35 || c.g<=120)continue;
                    if(viewport.Contains(new Vector2(x+.5f,y+.5f)))
                    {inside++;minX=Mathf.Min(minX,x);maxX=Mathf.Max(maxX,x);minY=Mathf.Min(minY,y);maxY=Mathf.Max(maxY,y);}
                    else outside++;
                }
                Check(inside>=Mathf.Max(12f,100f*scale*scale) && maxX-minX>=12f*scale && maxY-minY>=12f*scale && outside==0,
                    $"rotated player marker visible entirely inside map: green pixels {inside} in/{outside} out, bounds {minX},{minY}..{maxX},{maxY}");
            }
            finally {Destroy(frame);}
        }
        void CheckMapAtlasPixels(PauseMenu menu)
        {
            var frame=ReadMapFrame("MapCityFromHouse");if(!frame)return;
            try
            {
                var pixels=frame.GetPixels32();Rect viewport=menu.MapProbePixels();
                var site=menu.MapProbeLosPollosPixels();float scale=menu.MapProbeScale;
                bool geometry=site.marker.xMin>=viewport.xMin+30f*scale && site.marker.xMax<=viewport.xMax-30f*scale &&
                    site.marker.yMin>=viewport.yMin+30f*scale && site.marker.yMax<=viewport.yMax-30f*scale &&
                    site.label.width>=site.textWidth+9f*scale && site.label.xMin>=viewport.xMin && site.label.xMax<=viewport.xMax &&
                    site.label.yMin>=viewport.yMin && site.label.yMax<=viewport.yMax;
                Check(geometry,$"Los Pollos marker and full measured label fit atlas: marker {site.marker}, label {site.label}, ink width {site.textWidth:F1}");
                if(!geometry)return;
                int sides=0;
                foreach(Vector2 p in new[]{new Vector2(site.marker.xMin+scale,site.marker.center.y),new Vector2(site.marker.xMax-scale,site.marker.center.y),
                    new Vector2(site.marker.center.x,site.marker.yMin+scale),new Vector2(site.marker.center.x,site.marker.yMax-scale)})
                {
                    int x=Mathf.Clamp(Mathf.FloorToInt(p.x),0,frame.width-1),y=Mathf.Clamp(Mathf.FloorToInt(p.y),0,frame.height-1);
                    // The marker's sage outline must survive on all four sides.
                    Color32 c=MapPixel(pixels,frame.width,frame.height,x,y);
                    if(c.g>=95 && c.g<=180 && c.r>=80 && c.b>=75 && c.g>c.r && c.g>c.b)sides++;
                }
                int inkPixels=0;
                // Sample the terminal part of the actual measured text line;
                // this catches plates that truncate the last word or omit it.
                for(int y=Mathf.Max(0,Mathf.FloorToInt(site.label.yMin));y<Mathf.Min(frame.height,Mathf.CeilToInt(site.label.yMax));y++)
                for(int x=Mathf.Max(0,Mathf.FloorToInt(site.label.xMin+5f*scale+site.textWidth*.82f));x<Mathf.Min(frame.width,Mathf.CeilToInt(site.label.xMax-3f*scale));x++)
                {
                    Color32 c=MapPixel(pixels,frame.width,frame.height,x,y);
                    if(c.r>180 && c.g>170 && c.b>130 && c.r>=c.g && c.g>c.b+10)inkPixels++;
                }
                Check(sides==4 && inkPixels>=Mathf.Max(3f,8f*scale*scale),$"Los Pollos actual full marker/label pixels: {sides}/4 sides, {inkPixels} terminal ink pixels");
            }
            finally {Destroy(frame);}
        }

        IEnumerator MapPerformanceOnly()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {Check(false,"map performance requires actual GPU/backbuffer");Application.Quit(1);yield break;}
            var menu=walker.menu;
            Check(menu.Upscaler.ActiveBackend==UpscalerBackend.NativeFullResolution,"map A/B native output");
            if(failed){Application.Quit(1);yield break;}
            var cam=walker.view;
            menu.SetPaused(false);
            yield return Place(330,-210,0,RoadNetwork.TryHeight(new Vector3(330,0,-210),out float roadY)?roadY:-.05f);
            DateTime fixedTime=menu.Clock.Now.Date.AddDays(1).AddHours(14);
            menu.Clock.SkipTo(fixedTime);
            yield return Hold(Vector2.zero,.25f);
            walker.enabled=false;
            menu.MapPerfPrepare();
            walker.Sky.Advance(14*60,transform.position,1f);
            if(RenderPipelineManager.currentPipeline is HDRenderPipeline pipeline)pipeline.RequestSkyEnvironmentUpdate();
            QualitySettings.vSyncCount=0;Application.targetFrameRate=-1;
            cam.fieldOfView=61f;
            cam.transform.SetPositionAndRotation(new Vector3(331.7f,1.9f,-212.4f),Quaternion.Euler(10f,-25f,0f));
            HDCamera.GetOrCreate(cam).Reset();
            Check(menu.MapProbeCity && menu.HudVisible && !menu.Paused && menu.MapProbeHasTarget,"active street minimap and real route for A/B");
            Debug.Log($"ABQ MAP PERF scene avatar={transform.position}, camera={cam.transform.position}, clock={menu.Clock.Now:O}, native={menu.Upscaler.ActiveBackend}");
            yield return new WaitForSecondsRealtime(3f);
            yield return Snap("MapPerfStreet");
            yield return new WaitForSecondsRealtime(1.5f);
            menu.MapPerfBegin();
            yield return SampleFrames("MapPerfStreet",10000f,6000);
            var draws=menu.MapPerfEnd();
            Check(draws.count>12,"actual street map repaint measurements captured");
            if(draws.count>0)
            {
                double sum=0;int minDashes=int.MaxValue,maxDashes=0;long sumDashes=0;
                double tickMs=1000.0/System.Diagnostics.Stopwatch.Frequency;
                using(var writer=new StreamWriter(new FileStream(Path.Combine(folder,"MapPerfDashFrames.csv"),FileMode.CreateNew,FileAccess.Write)))
                {
                    writer.WriteLine("repaint,dash_draws,draw_cpu_wall_ms");
                    for(int i=0;i<draws.count;i++)
                    {
                        sum+=draws.ticks[i];sumDashes+=draws.dashes[i];
                        minDashes=Math.Min(minDashes,draws.dashes[i]);maxDashes=Math.Max(maxDashes,draws.dashes[i]);
                        writer.WriteLine(FormattableString.Invariant($"{i},{draws.dashes[i]},{draws.ticks[i]*tickMs:F6}"));
                    }
                }
                Array.Sort(draws.ticks,0,draws.count);
                double p95=draws.ticks[Mathf.CeilToInt(.95f*draws.count)-1]*tickMs;
                Debug.Log(FormattableString.Invariant($"ABQ MAP PERF originalDashes={draws.original} repaints={draws.count} dashMin={minDashes} dashMax={maxDashes} dashMean={(double)sumDashes/draws.count:F2} drawMeanMs={sum/draws.count*tickMs:F4} drawP95Ms={p95:F4} clockEnd={menu.Clock.Now:O}"));
                // Eubank at (330,-210), logical HUD 291x168, has 11
                // visible marks plus 2 conservative edge candidates. The
                // complete surveyed network contributes 17262 old calls.
                int expectedDashes=draws.original?17262:13;
                Check(minDashes==expectedDashes && maxDashes==expectedDashes,
                    $"fixed benchmark exact dash count {expectedDashes}, observed {minDashes}..{maxDashes}");
            }
            Check(menu.Clock.Now==fixedTime,"A/B map clock remained fixed");
            Debug.Log("ABQ MAP PERF complete. Passed = "+(!failed));
            Application.Quit(failed?1:0);
        }

        IEnumerator MapRuntimeOnly()
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)
            {
                Check(false,"map runtime requires an actual GPU/backbuffer");Application.Quit(1);yield break;
            }
            var menu=walker.menu;
            Pose home=new Pose(transform.position,transform.rotation);
            menu.SetPaused(false);
            // Start at the end of the local survey, just before the legacy connector.
            yield return Place(284,-34.506f,90,Street.Height(new Vector3(284,0,-34.506f)));
            menu.SetPaused(true);
            Check(menu.MapProbeCity,"road opens the city map");
            menu.MapProbeCommand(zoomDelta:-6);
            menu.MapProbePanTo(new Vector2(330,0));
            Check(Vector2.Distance(menu.MapProbeCentre(),new Vector2(330,0))<.25f,"mouse drag preserves the fixed crosshair world coordinates");
            menu.MapProbeCommand(submit:true);
            Check(menu.MapProbeHasTarget&&Vector2.Distance(menu.MapProbeRawTarget,new Vector2(330,0))<.25f,"first real cross-road UI submit places raw waypoint");
            Check(Mathf.Abs(menu.MapProbeLength-80.506f)<1f,"first GPS route uses the short turn, no U-turn");
            yield return Snap("MapFirstRoute");

            Vector2 before=menu.MapProbeCentre();
            for(int i=0;i<5;i++)menu.MapProbeCommand(axis:new Vector2(1,1));
            Vector2 after=menu.MapProbeCentre();
            Check(after.x>before.x && after.y<before.y,"stick pans diagonally without switching tabs");
            float oldZoom=menu.MapProbeZoom;
            menu.MapProbeCommand(zoomDelta:1);
            Check(menu.MapProbeZoom>oldZoom&&Vector2.Distance(menu.MapProbeCentre(),after)<.25f,"zoom holds the crosshair's world point");
            Vector2 arrow=menu.MapProbeArrowAtRight();Rect rect=menu.MapViewportRect();
            Check(Mathf.Abs(arrow.x-(rect.xMax-1f))<.25f,"player arrow staged across the clipped right map edge");
            yield return Snap("MapArrowClipped");
            CheckMapArrowPixels(menu,arrow);

            menu.SetPaused(false);
            Check(menu.MapProbeHasTarget,"road guidance survives closing pause");
            var roadSplash=menu.MapProbeSplash;
            Check(roadSplash.title=="Пустыня" && roadSplash.subtitle=="ОКРЕСТНОСТИ АЛЬБУКЕРКЕ","HUD desert splash names the actual region, not Walter's house");
            yield return Snap("MapRoadHud");
            yield return Place(-2500,-2200,0,-.045f);
            Check(Vector2.Distance(menu.MapProbeStart,new Vector2(-2500,-2200))<1f,"runtime Update recomputes road guidance after distant respawn/teleport");

            yield return Place(home.position.x,home.position.z,home.rotation.eulerAngles.y,home.position.y-.015f);
            menu.SetPaused(true);
            Check(!menu.MapProbeCity,"inside Walter's house starts with local floor plan");
            menu.MapProbeCommand(clear:true);
            Check(!menu.MapProbeHasTarget,"cancel clears active city route while inside local floor plan");
            menu.MapProbeCommand(overview:true);
            Check(menu.MapProbeCity&&menu.MapProbeOverview,"inside house can open fitted whole-city atlas using same input path");
            yield return Snap("MapCityFromHouse");
            CheckMapAtlasPixels(menu);
            menu.MapProbeCommand(overview:true);
            Check(!menu.MapProbeCity,"overview control returns to house plan");
            yield return Snap("MapHousePlan");
            menu.SetPaused(false);

            Vector3 jesse=JesseHouseSite.Centre+new Vector3(-3.75f,-2f,-3.50f);
            yield return Place(jesse.x,jesse.z,180,jesse.y);
            menu.SetPaused(true);
            Check(transform.position.y<-.5f&&menu.MapProbeCity&&menu.MapProbeLocation.Contains("Джесси"),"Jesse basement remains in city map with the correct location");
            yield return Snap("MapJesseBasement");
            menu.SetPaused(false);
            Debug.Log("ABQ MAP complete. Passed = "+(!failed));
            Application.Quit(failed?1:0);
        }
    }
}
