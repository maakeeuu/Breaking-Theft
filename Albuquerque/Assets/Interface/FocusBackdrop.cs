using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    // One captured frame keeps UI sharp while the world falls out of focus.
    internal sealed class FocusBackdrop
    {
        readonly PauseMenu menu;
        readonly Material lens;
        RenderTexture backdrop;
        Coroutine pending;
        float opacity;
        internal bool Active { get; private set; }
        internal bool Visible => Active || opacity > 0;

        internal FocusBackdrop(PauseMenu menu)
        {
            this.menu = menu;
            var shader = Resources.Load<Shader>("NM/CastBlur");
            if (shader && shader.isSupported) lens = new Material(shader);
        }

        internal void Begin()
        {
            ClearImage();
            Active = true;
            if (lens) pending = menu.StartCoroutine(Capture());
        }

        internal void End()
        {
            Active = false;
            if (pending != null) ClearImage();
        }

        internal void Advance()
        {
            if (!Visible || pending != null) return;
            opacity = Mathf.MoveTowards(opacity, Active ? 1f : 0f, Time.unscaledDeltaTime / .14f);
            if (!Visible) ClearImage();
        }

        IEnumerator Capture()
        {
            // The very first presented frame can still be the black player fade.
            // Keep the live room visible until the camera has provided a usable frame.
            var end = new WaitForEndOfFrame();
            do { yield return end; } while (!SplashScreen.isFinished);
            for (int attempt = 0; attempt < 8; attempt++)
            {
                CaptureRoom();
                if (!backdrop || !SystemInfo.supportsAsyncGPUReadback) break;

                // Check just 64 pixels off the render thread. A quick tap can cancel
                // the coroutine while this request still owns the temporary texture.
                var sample = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32);
                var saved = RenderTexture.active;
                Graphics.Blit(backdrop, sample);
                RenderTexture.active = saved;
                bool ready = false, usable = false;
                AsyncGPUReadback.Request(sample, 0, request =>
                {
                    if (!request.hasError)
                    {
                        int darkest = 765, brightest = 0;
                        foreach (var pixel in request.GetData<Color32>())
                        {
                            int value = pixel.r + pixel.g + pixel.b;
                            darkest = Mathf.Min(darkest, value);
                            brightest = Mathf.Max(brightest, value);
                        }
                        usable = brightest - darkest > 32;
                    }
                    RenderTexture.ReleaseTemporary(sample);
                    ready = true;
                });
                while (!ready) yield return null;
                if (usable) break;
                ReleaseBackdrop();
                yield return end;
            }
            pending = null;
        }

        void CaptureRoom()
        {
            int w = Screen.width, h = Screen.height;
            if (!Active || w < 4 || h < 4) return;
            var saved = RenderTexture.active;
            var source = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var row = RenderTexture.GetTemporary(w / 4, h / 4, 0, RenderTextureFormat.ARGB32);
            try
            {
                source.wrapMode = row.wrapMode = TextureWrapMode.Clamp;
                source.filterMode = row.filterMode = FilterMode.Bilinear;
                ScreenCapture.CaptureScreenshotIntoRenderTexture(source);
                backdrop = new RenderTexture(row.width, row.height, 0, RenderTextureFormat.ARGB32)
                {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                    name = "Selection focus"
                };
                lens.SetFloat("_AspectScale", (float)h / w);
                Graphics.Blit(source, row, lens, 0);
                Graphics.Blit(row, backdrop, lens, 1);
            }
            finally
            {
                RenderTexture.active = saved;
                RenderTexture.ReleaseTemporary(source);
                RenderTexture.ReleaseTemporary(row);
            }
        }

        internal float DrawBackground()
        {
            float alpha = Mathf.SmoothStep(0f, 1f, opacity);
            if (alpha <= 0f) return 0f;
            GUI.color = backdrop ? new Color(1,1,1,alpha) : new Color(.05f,.06f,.04f,.6f*alpha);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height), backdrop ? (Texture)backdrop : Texture2D.whiteTexture);
            return alpha;
        }

        internal void ClearImage()
        {
            if (pending != null) menu.StopCoroutine(pending);
            pending = null;
            opacity = 0f;
            ReleaseBackdrop();
        }

        void ReleaseBackdrop()
        {
            if (!backdrop) return;
            backdrop.Release();
            Object.Destroy(backdrop);
            backdrop = null;
        }

        internal void Dispose()
        {
            ClearImage();
            if (lens) Object.Destroy(lens);
        }
    }
}
