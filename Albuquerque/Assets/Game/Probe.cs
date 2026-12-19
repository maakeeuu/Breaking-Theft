using UnityEngine;
using System.Collections;
using System.IO;
using System;

namespace ABQ
{
    // Opt-in player smoke test. No files are written in a normal game.
    public sealed class Probe:MonoBehaviour
    {
        public static bool Active => Array.IndexOf(Environment.GetCommandLineArgs(), "-abqTest")>=0;
        public static Vector2 InputVector;
        Walk walker;
        static readonly string Folder=Path.GetFullPath(Path.Combine(Application.dataPath,"../../..","work","check"));
        IEnumerator Snap(string name)
        {
            for(int i=0;i<14;i++)yield return null;
            yield return new WaitForEndOfFrame();
            var tex=ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(Folder,name+".png"),tex.EncodeToPNG());
            Destroy(tex);
            Debug.Log($"ABQ TEST {name} avatar={transform.position} camera={walker.view.transform.position} frame={Time.frameCount}");
        }
        IEnumerator Start()
        {
            Directory.CreateDirectory(Folder);
            walker=GetComponent<Walk>();
            yield return Snap("Start");
            walker.menu.SetPaused(true);
            yield return Snap("Menu");
            walker.menu.SetPaused(false);
            walker.SetOrbit(145,3,1.35f);
            yield return Snap("Face");
            walker.SetOrbit(0,12,2.34f);
            InputVector=Vector2.up;
            for(float t=0;t<1.6f;t+=Mathf.Min(.05f,Time.deltaTime))yield return null;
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
            InputVector=Vector2.up;
            for(float t=0;t<3.6f;t+=Mathf.Min(.05f,Time.deltaTime))yield return null;
            InputVector=Vector2.zero;
            yield return Snap("Boundary");
            Debug.Log($"ABQ TEST complete at {transform.position}. In bounds = {transform.position.z<2.61f}");
            Application.Quit();
        }
    }
}
