using System.Collections;
using UnityEngine;

namespace ABQ
{
    // One captured frame keeps the portraits sharp while the world falls out of focus.
    internal sealed class CastSelector
    {
        const float TapTime = .22f;
        readonly PauseMenu menu;
        readonly Cast cast;
        readonly MenuAudio cues;
        readonly Material lens;
        readonly Texture2D walter, jesse;
        RenderTexture backdrop;
        Coroutine pending;
        float started, previousSpeed, opacity;
        bool explicitChoice;
        int consumedFrame = -1;

        internal bool Active { get; private set; }
        internal bool Choosing => Active || consumedFrame == Time.frameCount;
        internal bool Visible => Active || opacity > 0;
        internal bool SelectedJesse { get; private set; }
        internal string CurrentName => cast.IsJesse ? "Джесси Пинкман" : "Уолтер Уайт";
        internal string Title(bool isJesse) => isJesse ? "ДЖЕССИ ПИНКМАН" : "УОЛТЕР УАЙТ";
        internal Texture2D Portrait(bool isJesse) => isJesse ? jesse : walter;
        internal string CurrentTitle => Title(cast.IsJesse);
        internal Texture2D CurrentPortrait => Portrait(cast.IsJesse);

        internal CastSelector(PauseMenu menu, Cast cast, MenuAudio cues)
        {
            this.menu = menu;
            this.cast = cast;
            this.cues = cues;
            walter = Resources.Load<Texture2D>("NM/Portrait");
            jesse = Resources.Load<Texture2D>("NM/JessePortrait");
            var shader = Resources.Load<Shader>("NM/CastBlur");
            if (shader && shader.isSupported) lens = new Material(shader);
        }

        internal void Begin()
        {
            if (Active || menu.Paused || menu.Phone.Open || menu.Phone.Visible) return;
            ClearImage();
            Active = true;
            explicitChoice = false;
            SelectedJesse = cast.IsJesse;
            previousSpeed = Time.timeScale;
            Time.timeScale = previousSpeed * .12f;
            started = Time.unscaledTime;
            cues.Open();
            if (lens) pending = menu.StartCoroutine(Capture());
        }

        internal void Move(int direction)
        {
            if (!Active || direction == 0) return;
            explicitChoice = true;
            if (SelectedJesse == (direction > 0)) return;
            SelectedJesse = direction > 0;
            cues.Tick();
        }

        internal void End(bool commit)
        {
            if (!Active) return;
            Active = false;
            Time.timeScale = previousSpeed;
            if (pending != null) ClearImage();
            if (commit && SelectedJesse != cast.IsJesse) cast.SwitchTo(SelectedJesse);
            if (commit) cues.Close();
            else cues.Back();
        }

        internal bool HandleKeys()
        {
            if (!Active && Input.GetKeyDown(KeyCode.LeftAlt)) Begin();
            if (!Active) return false;
            // Do not feed a wheel notch or held direction to Walk on the release frame.
            consumedFrame = Time.frameCount;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKey(KeyCode.Tab))
            {
                End(false);
                return true;
            }
            if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) Move(-1);
            else if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) Move(1);
            else if (Mathf.Abs(Input.mouseScrollDelta.y) > .01f) Move(SelectedJesse ? -1 : 1);

            if (!Input.GetKey(KeyCode.LeftAlt))
            {
                if (!explicitChoice && Time.unscaledTime - started < TapTime)
                    SelectedJesse = !cast.IsJesse;
                End(true);
            }
            return true;
        }

        internal void Advance()
        {
            if (!Visible || pending != null) return;
            opacity = Mathf.MoveTowards(opacity, Active ? 1f : 0f, Time.unscaledDeltaTime / .14f);
            if (!Visible) ClearImage();
        }

        IEnumerator Capture()
        {
            // PauseMenu suppresses its HUD during this frame.
            yield return new WaitForEndOfFrame();
            pending = null;
            int w = Screen.width, h = Screen.height;
            if (!Active || w < 4 || h < 4) yield break;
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
                    name = "Character focus"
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

        void ClearImage()
        {
            if (pending != null) menu.StopCoroutine(pending);
            pending = null;
            opacity = 0f;
            if (!backdrop) return;
            backdrop.Release();
            Object.Destroy(backdrop);
            backdrop = null;
        }

        internal void Cancel()
        {
            End(false);
            ClearImage();
        }

        internal void Dispose()
        {
            Cancel();
            if (lens) Object.Destroy(lens);
        }
    }
}
