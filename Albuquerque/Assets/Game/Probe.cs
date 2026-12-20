using UnityEngine;
using System.Collections;
using System.IO;
using System;

namespace ABQ
{
    // Opt-in player smoke test. No files are written in a normal game.
    [DefaultExecutionOrder(100)] // Frame the moving shoulders after Walk.LateUpdate.
    public sealed class Probe:MonoBehaviour
    {
        public static bool Active { get; } = Array.IndexOf(Environment.GetCommandLineArgs(), "-abqTest") >= 0;
        public static Vector2 InputVector;
        internal static bool CapturingHead { get; private set; }
        Walk walker;
        bool followingStride;
        Pose gameplayPose;
        static readonly string Folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../..","work","check"));
        IEnumerator Snap(string name)
        {
            for(int i=0;i<14;i++)yield return null;
            yield return new WaitForEndOfFrame();
            SaveFrame(name);
        }
        void SaveFrame(string name)
        {
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Folder,name+".png"),tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log($"ABQ TEST {name} avatar={transform.position} camera={walker.view.transform.position} frame={Time.frameCount}");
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

        // Sample every rendered frame, including the transitions. The test
        // does not move the player or supply any camera input during this cycle.
        IEnumerator CheckPhoneCamera()
        {
            var view = walker.view;
            var phone = walker.menu.Phone;
            view.transform.GetPositionAndRotation(out var position, out var rotation);
            float fov = view.fieldOfView;
            float drift = 0f, turn = 0f, zoom = 0f;
            int samples = 0;
            var endOfFrame = new WaitForEndOfFrame();
            foreach (bool opening in new[] { true, false })
            {
                phone.Toggle();
                float end = Time.time + (opening ? .69f : .52f);
                do
                {
                    yield return endOfFrame;
                    drift = Mathf.Max(drift, Vector3.Distance(position, view.transform.position));
                    turn = Mathf.Max(turn, Quaternion.Angle(rotation, view.transform.rotation));
                    zoom = Mathf.Max(zoom, Mathf.Abs(fov - view.fieldOfView));
                    samples++;
                } while (Time.time < end);
                if (opening ? !phone.Raised : phone.Visible)
                    Debug.LogError("ABQ TEST incomplete phone transition");
            }
            string report = $"ABQ CAMERA frames={samples} position={drift:F6}m rotation={turn:F4}deg fov={zoom:F4}deg";
            if (drift > .0001f || turn > .001f || zoom > .001f) Debug.LogError(report);
            else Debug.Log(report);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            walker=GetComponent<Walk>();
            yield return Snap("Start");
            walker.menu.SetPaused(true);
            yield return Snap("Menu");
            walker.menu.Page(1);
            yield return Snap("Settings");
            walker.menu.Page(2);
            yield return Snap("Controls");
            walker.menu.Page(3);
            yield return Snap("Game");
            walker.menu.SetPaused(false);
            var phone = walker.menu.Phone;
            yield return CheckPhoneCamera();
            phone.Toggle();
            yield return new WaitForSeconds(.69f);
            if (!phone.Raised || phone.Page != 0) Debug.LogError("ABQ TEST missed phone standby");
            yield return Snap("Phone");
            phone.Navigate(0,0);
            for (int i = 1; i <= 9; i++)
            {
                phone.Navigate(0,0);
                if (phone.Page != i) Debug.LogError($"ABQ TEST invalid app tile {i}");
                phone.Navigate(1,0);
                if (i % 3 == 0) phone.Navigate(0,1);
            }
            phone.Navigate(-1,0);
            phone.Navigate(0,-1);
            if (phone.Page != 9) Debug.LogError("ABQ TEST missed phone settings");
            walker.SetOrbit(145,3,1.35f);
            yield return Snap("PhoneMenu");
            walker.menu.SetPaused(true);
            yield return null;
            if (!phone.Raised || phone.Page != 9) Debug.LogError("ABQ TEST phone lost on pause");
            walker.menu.SetPaused(false);
            walker.enabled = false;
            CapturingHead = true;
            float phoneFov = walker.view.fieldOfView;
            try
            {
                walker.view.fieldOfView = 31f;
                Vector3 centre = GetComponent<WalterMotion>().Handset.localPosition;
                FrameDetail(centre, 135f, 27f, .52f);
                yield return Snap("PhoneGrip");
                FrameDetail(centre, 28f, 2f, .58f);
                yield return Snap("PhoneBack");
                FrameDetail(new Vector3(.05f,1.395f,.13f), 68f, 6f, 1.38f);
                yield return Snap("PhonePose");
            }
            finally
            {
                CapturingHead = false;
                walker.view.fieldOfView = phoneFov;
                walker.enabled = true;
            }
            phone.Back();
            if (phone.Page != 0 || !phone.Open) Debug.LogError("ABQ TEST phone back");
            phone.Back();
            yield return new WaitForSeconds(.52f);
            if (phone.Visible || phone.Open) Debug.LogError("ABQ TEST phone remained visible");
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
            yield return Snap("Move");
            InputVector=Vector2.zero;
            if(walker.menu.rayTracingAvailable)
            {
                walker.menu.PreviewTrace(true);
                yield return Snap("DXR");
                walker.menu.PreviewTrace(false);
            }
            walker.SetOrbit(91,11,2.21f);
            yield return Snap("Hutch");
            walker.SetOrbit(0,8,2.31f);
            phone.Toggle();
            yield return new WaitForSeconds(.65f);
            phone.Navigate(0,0);
            float beforeWalk = transform.position.z;
            InputVector=Vector2.down;
            yield return new WaitForSeconds(.45f);
            yield return new WaitForEndOfFrame();
            SaveFrame("PhoneWalk");
            if (!phone.Raised || beforeWalk - transform.position.z < .25f)
                Debug.LogError("ABQ TEST missed movement with phone");
            phone.Toggle();
            InputVector=Vector2.up;
            for(float t=0;t<3.6f;t+=Mathf.Min(.05f,Time.deltaTime))yield return null;
            InputVector=Vector2.zero;
            yield return Snap("Boundary");
            Debug.Log($"ABQ TEST boundary at {transform.position}. In bounds = {transform.position.z<2.61f}");
            var controller=GetComponent<CharacterController>();
            controller.enabled=false;
            transform.SetPositionAndRotation(new Vector3(1.09f,.016f,-2.36f),Quaternion.Euler(0,-29,0));
            controller.enabled=true;
            walker.SetOrbit(-28,9,1.86f);
            yield return new WaitForSeconds(.46f);
            var cast=GetComponent<Cast>();
            var selector=walker.menu.Selector;
            int grips=0;
            foreach(var skin in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if(skin.sharedMesh.GetBlendShapeIndex(WalterMotion.GripName)>=0)grips++;
            if(grips!=2) Debug.LogError($"ABQ TEST expected two grip shapes, found {grips}");
            bool Visible(string hero)
            {
                var fb=transform.Find(hero);
                if(!fb) return false;
                var surfaces=fb.GetComponentsInChildren<Renderer>(true);
                foreach(var r in surfaces)if(!r.enabled)return false;
                return surfaces.Length>0;
            }
            var home=transform.position;
            var facing=transform.rotation;
            float speed=Time.timeScale;
            selector.Begin();
            selector.Move(1);
            yield return new WaitForSecondsRealtime(.28f);
            yield return Snap("Cast");
            selector.End(false);
            if(cast.IsJesse || Time.timeScale!=speed) Debug.LogError("ABQ TEST cancel failed");
            selector.Begin();
            selector.Move(1);
            selector.End(true);
            if(!cast.IsJesse || !Visible("Jesse") || Visible("Walter") || Time.timeScale!=speed ||
                Vector3.Distance(home,transform.position)>.0001f || Quaternion.Angle(facing,transform.rotation)>.001f)
                Debug.LogError("ABQ TEST Jesse switch failed");
            yield return Snap("JesseBack");
            walker.menu.SetPaused(true);
            yield return Snap("JesseMenu");
            walker.menu.SetPaused(false);
            yield return CheckPhoneCamera();
            walker.enabled=false;
            CapturingHead=true;
            try
            {
                camera.fieldOfView=33;
                FrameDetail(Vector3.up*1.25f,22,6,1.97f);
                yield return Snap("JesseFront");
                FrameDetail(new Vector3(0,1.614f,.022f),-22,3,.78f);
                yield return Snap("JesseHead");
                FrameDetail(new Vector3(0,1.615f,.022f),86,2,.78f);
                yield return Snap("JesseProfile");
            }
            finally
            {
                camera.fieldOfView=previousFov;
                CapturingHead=false;
                walker.enabled=true;
            }
            phone.Toggle();
            yield return new WaitForSeconds(.72f);
            selector.Begin();
            if(selector.Active)Debug.LogError("ABQ TEST selector active with phone");
            walker.enabled=false;
            CapturingHead=true;
            try
            {
                camera.fieldOfView=34;
                FrameDetail(new Vector3(.05f,1.395f,.13f),68f,6f,1.42f);
                yield return Snap("JessePhone");
                FrameDetail(GetComponent<WalterMotion>().Handset.localPosition,135f,27f,.52f);
                yield return Snap("JesseGrip");
            }
            finally
            {
                camera.fieldOfView=previousFov;
                CapturingHead=false;
                walker.enabled=true;
            }
            phone.Toggle();
            yield return new WaitForSeconds(.55f);
            walker.SetOrbit(0,12,2.34f);
            InputVector=Vector2.up;
            yield return new WaitForSeconds(.56f);
            yield return new WaitForEndOfFrame();
            SaveFrame("JesseStride");
            InputVector=Vector2.zero;
            if(transform.position.z-home.z<.26f)Debug.LogError("ABQ TEST Jesse failed to advance");
            selector.Begin();
            selector.Move(-1);
            selector.End(true);
            if(cast.IsJesse || !Visible("Walter") || Visible("Jesse"))Debug.LogError("ABQ TEST Walter switch failed");
            Debug.Log($"ABQ CAST complete grips={grips} advance={transform.position.z-home.z:F3}m");
            // After the return test, inspect the material response facing
            // the room window. No lights or camera changes are saved.
            cast.SwitchTo(true);
            transform.rotation=Quaternion.Euler(0,-133,0);
            yield return new WaitForSeconds(.65f);
            walker.enabled=false;
            CapturingHead=true;
            camera.fieldOfView=33;
            FrameDetail(new Vector3(0,1.608f,.026f),23,2,.765f);
            yield return Snap("JesseWindow");
            cast.SwitchTo(false);
            Debug.Log("ABQ TEST complete");
            Application.Quit();
        }
    }
}
