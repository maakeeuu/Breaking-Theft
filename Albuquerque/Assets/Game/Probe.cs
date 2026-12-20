using UnityEngine;
using System.Collections;
using System.IO;
using System;

namespace ABQ
{
    // Opt-in player smoke test. No files are written in a normal game.
    [DefaultExecutionOrder(100)]
    public sealed class Probe:MonoBehaviour
    {
        public static readonly bool Active=Array.IndexOf(Environment.GetCommandLineArgs(), "-abqTest")>=0;
        public static Vector2 InputVector;
        internal static bool CapturingHead { get; private set; }
        Walk walker;
        bool followingStride;
        Pose gameplayPose;
        bool failed;
        string folder;

        void OnEnable() => Application.logMessageReceived += RecordError;
        void OnDisable() => Application.logMessageReceived -= RecordError;
        void RecordError(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                failed = true;
        }

        // The original DX12-only build could finish the route with a solid magenta frame.
        static bool HasPicture(Texture2D frame)
        {
            float light = 0, dark = 1;
            int pink = 0;
            for (int y = 1; y <= 12; y++)
                for (int x = 1; x <= 16; x++)
                {
                    Color pixel = frame.GetPixel(x * frame.width / 17, y * frame.height / 13);
                    if (pixel.r > .95f && pixel.g < .05f && pixel.b > .95f) pink++;
                    light = Mathf.Max(light, pixel.grayscale);
                    dark = Mathf.Min(dark, pixel.grayscale);
                }
            return pink < 4 && light - dark > .05f;
        }

        void Check(bool ok,string label)
        {
            if(ok) Debug.Log($"ABQ TEST PASS {label}");
            else
            {
                failed=true;
                Debug.LogError($"ABQ TEST FAIL {label} avatar={transform.position}");
            }
        }

        IEnumerator Snap(string name)
        {
            for(int i=0;i<14;i++)yield return null;
            yield return new WaitForEndOfFrame();
            SaveFrame(name);
        }

        void SaveFrame(string name)
        {
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            if(!tex)
            {
                Check(false,name+" screenshot");
                return;
            }
            try
            {
                Check(HasPicture(tex), name+" rendering");
                File.WriteAllBytes(Path.Combine(folder,name+".png"),tex.EncodeToPNG());
            }
            catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException)
            {
                Check(false,name+" screenshot: "+ex.Message);
            }
            finally { Destroy(tex); }
            Debug.Log($"ABQ TEST {name} avatar={transform.position} camera={walker.view.transform.position} frame={Time.frameCount}");
        }

        IEnumerator Measure(string name)
        {
            yield return Snap(name);
            // Exclude the screenshot readback and PNG encoding from the sample.
            yield return null;
            var ms=new float[360];
            int n=0;
            float sum=0;
            while(n<ms.Length && (sum<2000f || n<12))
            {
                yield return null;
                ms[n]=1000f*Time.unscaledDeltaTime;
                sum+=ms[n++];
            }
            Array.Sort(ms,0,n);
            Debug.Log($"ABQ TEST frames {name} quality={walker.menu.GraphicsLevel} DXR={walker.menu.RayTracing} "+
                $"n={n} mean={sum/n:F2}ms p95={ms[Mathf.CeilToInt(.95f*n)-1]:F2}ms");
        }

        // Match Walk's step cap, but time out even if a broken menu leaves timeScale at zero.
        static float Step => Mathf.Min(.05f,Time.unscaledDeltaTime);

        IEnumerator Hold(Vector2 input,float seconds)
        {
            InputVector=input;
            for(float t=0;t<seconds;t+=Step)yield return null;
        }

        IEnumerator Reverse()
        {
            float start=transform.position.z;
            bool smooth=transform.forward.z>.98f, braked=false;
            InputVector=Vector2.down;
            float peak=0;
            for(float t=0;t<1.35f;t+=Step)
            {
                float yaw=transform.eulerAngles.y;
                float z=transform.position.z;
                yield return null;
                float angle=Mathf.Abs(Mathf.DeltaAngle(yaw,transform.eulerAngles.y));
                smooth &= angle<=(t==0?320f:460f)*Step+.05f;
                if(Step>0 && Mathf.Abs(transform.position.z-z)<.2f*Step)braked=true;
                if(Step>0) peak=Mathf.Max(peak,angle/Step);
            }
            float travel=start-transform.position.z;
            Check(smooth && braked && transform.forward.z<-.98f && travel>.3f,
                $"W-S turn peak={peak:F1} deg/s braked={braked} travel={travel:F2}m");
        }

        void FrameDetail(Vector3 target, float yaw, float elevation, float distance)
        {
            var direction = transform.rotation * Quaternion.Euler(-elevation, yaw, 0) * Vector3.forward;
            walker.view.transform.SetPositionAndRotation(transform.TransformPoint(target) + distance * direction,
                Quaternion.LookRotation(-direction));
        }

        void FrameShirt(float yaw, float elevation, float height)
        {
            float distance = .82f * Mathf.Max(1f, 1.65f / walker.view.aspect);
            FrameDetail(Vector3.up * height, yaw, elevation, distance);
        }

        void LateUpdate()
        {
            if (!followingStride) return;
            walker.view.transform.GetPositionAndRotation(out gameplayPose.position, out gameplayPose.rotation);
            FrameShirt(180f, 12f, 1.39f);
        }

        IEnumerator Start()
        {
            folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../..","work","check"));
            try { Directory.CreateDirectory(folder); }
            catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException)
            {
                Check(false,ex.Message);
                Application.Quit(1);
                yield break;
            }
            walker=GetComponent<Walk>();
            var menu=walker.menu;
            Debug.Log($"ABQ TEST {SystemInfo.graphicsDeviceName} {SystemInfo.graphicsDeviceType} "+
                $"{Screen.width}x{Screen.height} vSync={QualitySettings.vSyncCount}");
            // Wait out the player splash fade, even when the first frames are very fast.
            yield return new WaitForSecondsRealtime(1f);
            yield return Snap("Start");
            var spawn=transform.position;
            menu.SetPaused(true);
            yield return Snap("Menu");
            menu.Page(1);
            yield return Snap("Settings");
            menu.Navigate(0,1);
            float sensitivity=menu.Sensitivity;
            menu.Navigate(1,0);
            Check(menu.Sensitivity>sensitivity,"adjust sensitivity");
            menu.Navigate(-1,0);
            menu.Navigate(0,1);
            int before=menu.GraphicsLevel;
            menu.Navigate(1,0);
            Check(menu.GraphicsLevel==(before+1)%3,"change quality");
            menu.Navigate(-1,0);
            // Cycle back to the last setting, with or without DXR.
            for(int i=0;i<3;i++) menu.Navigate(0,-1);
            bool hud=menu.HudVisible;
            menu.Submit();
            Check(menu.HudVisible!=hud,"map toggle");
            menu.Submit();
            menu.Page(2);
            yield return Snap("Controls");
            menu.Page(3);
            yield return Snap("Game");
            menu.Navigate(0,1);
            menu.Submit();
            yield return Snap("Confirm");
            Check(menu.ConfirmingExit,"exit prompt");
            menu.Back();
            Check(menu.Paused && !menu.ConfirmingExit && Time.timeScale==0 && AudioListener.pause && transform.position==spawn,"pause");
            menu.Back();
            Check(!menu.Paused && Time.timeScale==1 && !AudioListener.pause,"resume");

            int quality=menu.GraphicsLevel;
            bool trace=menu.RayTracing;
            menu.PreviewTrace(false);
            for(int i=0;i<3;i++)
            {
                menu.PreviewQuality(i);
                yield return Measure("Quality"+i);
            }
            menu.PreviewQuality(quality);
            if(menu.rayTracingAvailable)
            {
                menu.PreviewTrace(true);
                yield return Measure("DXR");
            }
            menu.PreviewTrace(trace);

            walker.SetOrbit(145,3,1.35f);
            yield return Snap("Face");
            // The gameplay camera's shoulder offset would crop the close-ups.
            var camera = walker.view;
            float previousFov = camera.fieldOfView;
            camera.transform.GetPositionAndRotation(out gameplayPose.position, out gameplayPose.rotation);
            void RestoreView()
            {
                followingStride = false;
                CapturingHead = false;
                camera.fieldOfView = previousFov;
                camera.transform.SetPositionAndRotation(gameplayPose.position, gameplayPose.rotation);
            }
            walker.enabled = false;
            try
            {
                CapturingHead = true;
                camera.fieldOfView = 31f;
                foreach (var shot in new[] { ("Portrait", -28f), ("LeftProfile", -90f), ("RightProfile", 90f) })
                {
                    FrameDetail(new Vector3(0, 1.665f, .034f), shot.Item2, 0f, .66f);
                    yield return Snap(shot.Item1);
                }
                FrameDetail(new Vector3(0, 1.755f, .031f), 35f, 68f, .5f);
                yield return Snap("Crown");
                FrameShirt(0f, 4f, 1.43f);
                yield return Snap("ShirtFront");
                FrameShirt(180f, 12f, 1.43f);
                yield return Snap("ShirtBack");

                walker.SetOrbit(0,12,2.34f);
                walker.enabled = true;
                InputVector = Vector2.up;
                float startZ = transform.position.z;
                followingStride = true;
                for (float t = 0; t < 1.6f; t += Mathf.Min(.05f, Time.deltaTime))
                {
                    yield return null;
                    // WalterMotion starts at phase .25. The first heel strike is .34 m away.
                    if (!followingStride || transform.position.z - startZ < .34f) continue;
                    yield return new WaitForEndOfFrame();
                    SaveFrame("ShirtStride");
                    RestoreView();
                }
                if (followingStride) Debug.LogError("ABQ TEST ShirtStride missed: player did not advance 0.34 m.");
            }
            finally
            {
                if (CapturingHead) RestoreView();
                walker.enabled = true;
            }
            float sofa=transform.position.z;
            yield return Hold(Vector2.up,.4f);
            Check(sofa>spawn.z+.6f && Mathf.Abs(sofa+1.46f)<.08f && Mathf.Abs(transform.position.z-sofa)<.02f,
                $"sofa z={sofa:F2}");
            InputVector=Vector2.zero;
            yield return Snap("Move");
            walker.SetOrbit(91,11,2.21f);
            yield return Snap("Hutch");

            walker.SetOrbit(0,8,2.31f);
            InputVector=Vector2.right;
            for(float t=0;t<2f && transform.position.x<1.7f;t+=Step)yield return null;
            yield return Hold(Vector2.zero,.3f);
            Check(Mathf.Abs(transform.position.x-1.8f)<.18f,$"aisle x={transform.position.x:F2}");
            yield return Hold(Vector2.up,1f);
            yield return Reverse();
            int firstFrame=Time.frameCount;
            double started=Time.realtimeSinceStartupAsDouble;
            yield return Hold(Vector2.up,4.4f);
            int count=Time.frameCount-firstFrame;
            double elapsed=Time.realtimeSinceStartupAsDouble-started;
            Debug.Log($"ABQ TEST walk quality={quality} n={count} mean={elapsed*1000/count:F2}ms");
            float threshold=transform.position.z;
            yield return Hold(Vector2.up,.5f);
            Check(threshold>2.2f && threshold<2.4f && Mathf.Abs(transform.position.z-threshold)<.02f,
                $"dining threshold z={threshold:F2}");
            InputVector=Vector2.zero;
            yield return Snap("Boundary");
            Debug.Log($"ABQ TEST complete at {transform.position}. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
