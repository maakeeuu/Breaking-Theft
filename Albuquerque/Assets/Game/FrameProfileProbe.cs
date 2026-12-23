using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace ABQ
{
    // Activated only by Probe.Start in a -abqTest -abqPerfProfile player.
    public sealed partial class Probe
    {
        const int ProfileFrames=240;
        [Serializable] sealed class ProfileEnv
        {
            public int schema=1,frames=ProfileFrames,width,height,vSync,targetFps,quality,videoMB,threads,ramMB;
            public string engine,cpu,device,graphicsVersion,backend,os,buildGuid,run;
            public bool dxr,development,frameTimingStats;
        }
        [Serializable] sealed class SampleLine
        {
            public string view,metric;
            public int n;
            public double mean,p50,p95;
        }
        [Serializable] sealed class PoseLine
        {
            public string view;
            public Vector3 actor,eye,forward;
            public float fov;
            public int gc0Collections;
        }
        sealed class PerformanceCounter : IDisposable
        {
            readonly string engineName, label;
            readonly ProfilerMarkerDataUnit unit;
            readonly double scale;
            readonly bool zeroOK;
            ProfilerRecorder recorder;
            internal PerformanceCounter(string name,string label,ProfilerMarkerDataUnit unit,double scale=1,bool zeroOK=false)
            {engineName=name;this.label=label;this.unit=unit;this.scale=scale;this.zeroOK=zeroOK;}
            internal void Bind(List<ProfilerRecorderHandle> handles)
            {
                foreach(var h in handles)
                {
                    if(!h.Valid)continue;
                    var d=ProfilerRecorderHandle.GetDescription(h);
                    if(d.Name!=engineName || d.UnitType!=unit)continue;
                    try {recorder=new ProfilerRecorder(h,ProfileFrames,ProfilerRecorderOptions.Default);}
                    catch(Exception ex) {Debug.Log("ABQ PERF unavailable "+engineName+": "+ex.GetType().Name);}
                    break;
                }
            }
            internal void Start() {if(recorder.Valid){recorder.Reset();recorder.Start();}}
            internal void Stop() {if(recorder.Valid)recorder.Stop();}
            internal void Emit(string view)
            {
                var values=new List<double>(ProfileFrames);
                if(recorder.Valid)
                {
                    var samples=new List<ProfilerRecorderSample>(ProfileFrames);
                    recorder.CopyTo(samples);
                    foreach(var sample in samples)
                    {
                        if(sample.Value<0 || (!zeroOK && sample.Value==0))continue;
                        values.Add(sample.Value*scale);
                    }
                }
                WriteSamples(view,label,values);
            }
            public void Dispose() {if(recorder.Valid)recorder.Dispose();}
        }

        static void WriteSamples(string view,string metric,List<double> values)
        {
            var s=new SampleLine{view=view,metric=metric,n=values.Count};
            if(s.n>0)
            {
                values.Sort();
                double sum=0;foreach(var v in values)sum+=v;
                s.mean=sum/s.n;
                s.p50=(values[(s.n-1)/2]+values[s.n/2])*.5;
                s.p95=values[(int)Math.Ceiling(.95*s.n)-1];
            }
            // n=0 is unavailable; numeric fields at n=0 are never to be interpreted.
            Debug.Log("ABQ PERF SERIES "+JsonUtility.ToJson(s));
        }

        IEnumerator SampleProfileView(string name,Vector3 station,float yaw,float pitch,PerformanceCounter[] counters)
        {
            yield return Place(station.x,station.z,yaw,station.y);
            walker.SetOrbit(yaw,pitch,2.38f);
            walker.menu.Clock.SkipTo(walker.menu.Clock.Now.Date.AddDays(1).AddHours(12));
            UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(walker.view).Reset();
            // Includes screenshot, PNG encoding, TAA history and counter activation;
            // none of those setup frames contribute wall timings or counters.
            yield return Hold(Vector2.zero,1f);
            yield return Shot("Profile"+name);
            foreach(var c in counters)c.Start();
            for(int i=0;i<60;i++)yield return null;
            foreach(var c in counters)c.Stop();
            var pose=new PoseLine{view=name,actor=transform.position,eye=walker.view.transform.position,
                forward=walker.view.transform.forward,fov=walker.view.fieldOfView};
            var intervals=new List<double>(ProfileFrames);
            foreach(var c in counters)c.Start();
            int gcBefore=GC.CollectionCount(0);
            double previous=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<ProfileFrames;i++)
            {
                yield return null;
                double stamp=Time.realtimeSinceStartupAsDouble;
                intervals.Add((stamp-previous)*1000.0);
                previous=stamp;
            }
            pose.gc0Collections=GC.CollectionCount(0)-gcBefore;
            foreach(var c in counters)c.Stop();
            Debug.Log("ABQ PERF POSE "+JsonUtility.ToJson(pose));
            WriteSamples(name,"wall_ms",intervals);
            foreach(var c in counters)c.Emit(name);
        }

        IEnumerator ProfileRoute()
        {
            var menu=walker.menu;
            bool dxr=Array.IndexOf(Environment.GetCommandLineArgs(),"-abqPerfDxr")>=0;
            if(dxr && !menu.rayTracingAvailable)
            {
                Check(false,"requested DXR is unsupported; not substituting a non-DXR profile");
                Application.Quit(1);yield break;
            }
            var prevTrace=menu.RayTracing;var prevQuality=menu.GraphicsLevel;
            var ns=ProfilerMarkerDataUnit.TimeNanoseconds;
            var count=ProfilerMarkerDataUnit.Count;
            var counters=new[]{
                new PerformanceCounter("CPU Total Frame Time","cpu_total_ms",ns,1e-6),
                new PerformanceCounter("CPU Main Thread Frame Time","cpu_main_ms",ns,1e-6),
                new PerformanceCounter("CPU Render Thread Frame Time","cpu_render_ms",ns,1e-6),
                new PerformanceCounter("GPU Frame Time","gpu_ms",ns,1e-6),
                new PerformanceCounter("Draw Calls Count","draws",count),
                new PerformanceCounter("SetPass Calls Count","setpass",count),
                new PerformanceCounter("Triangles Count","triangles",count),
                new PerformanceCounter("GC Allocated In Frame","gc_alloc_bytes",ProfilerMarkerDataUnit.Bytes,1,true)
            };
            try
            {
                menu.PreviewQuality(1);menu.PreviewTrace(dxr);
                yield return null;
                var env=new ProfileEnv{engine=Application.unityVersion,device=SystemInfo.graphicsDeviceName,
                    graphicsVersion=SystemInfo.graphicsDeviceVersion,buildGuid=Application.buildGUID,run=Guid.NewGuid().ToString("N"),backend=SystemInfo.graphicsDeviceType.ToString(),
                    cpu=SystemInfo.processorType,threads=SystemInfo.processorCount,ramMB=SystemInfo.systemMemorySize,
                    videoMB=SystemInfo.graphicsMemorySize,os=SystemInfo.operatingSystem,width=Screen.width,height=Screen.height,
                    vSync=QualitySettings.vSyncCount,targetFps=Application.targetFrameRate,dxr=menu.RayTracing,
                    quality=menu.GraphicsLevel,development=Debug.isDebugBuild,frameTimingStats=FrameTimingManager.IsFeatureEnabled()};
                Debug.Log("ABQ PERF ENV "+JsonUtility.ToJson(env));
                var handles=new List<ProfilerRecorderHandle>();
                ProfilerRecorderHandle.GetAvailable(handles);
                foreach(var c in counters)c.Bind(handles);
                yield return SampleProfileView("Interior",new Vector3(1.09f,.13f,-2.36f),-28,9,counters);
                yield return SampleProfileView("PatioDoor",new Vector3(1.18f,.13f,5.51f),-16,9,counters);
                yield return SampleProfileView("Exterior",new Vector3(5.65f,0,-15.10f),-7,1,counters);
            }
            finally
            {
                foreach(var c in counters)c.Dispose();
                menu.PreviewQuality(prevQuality);menu.PreviewTrace(prevTrace);
            }
            Debug.Log($"ABQ PERF COMPLETE pass={!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
