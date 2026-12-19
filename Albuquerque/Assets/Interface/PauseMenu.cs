using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    [DefaultExecutionOrder(-200)]
    public sealed partial class PauseMenu : MonoBehaviour
    {
        public Transform player;
        public bool rayTracingAvailable;
        public bool Paused { get; private set; }
        public int GraphicsLevel { get; private set; }
        internal void PreviewTrace(bool enabled) => rayTracing=enabled;
        internal void PreviewQuality(int level) => GraphicsLevel = level;
        public bool RayTracing => rayTracingAvailable && rayTracing;
        public float Sensitivity => sensitivity / 100f;
        public bool HudVisible { get; private set; }

        const string Prefix = "ABQ.Menu.";
        internal enum Page { Map, Settings, Controls }
        Page page;
        internal bool ConfirmingExit => exitPrompt;
        static readonly string[] Quality = { "Среднее", "Высокое", "Ультра" };
        enum Row { Sound, Look, Quality, Trace, VSync, Resolution, Full, Hud, Play, Quit }
        static readonly string[] Labels = {
            "Громкость звука", "Чувствительность мыши", "Качество графики",
            "Трассировка лучей", "Вертикальная синхронизация", "Разрешение",
            "Полный экран", "Мини-карта", "Продолжить", "Выйти из игры"
        };
        readonly List<Vector2Int> modes = new List<Vector2Int>();
        Font sans, display;
        Texture2D pointer;
        ResidenceMap map;
        GUIStyle style;
        bool vsync, full, rayTracing, exitPrompt, confirm, dirty;
        int volume, sensitivity, resolution;
        float scale, left, top, sw, sh, timeInRoom, nextRepeat;
        Vector2 mouse, previousMouse, heldAxis;
        Row focus = Row.Play;
        int drag = -1;

        void Awake()
        {
            sans = Resources.Load<Font>("NM/Sans");
            display = Resources.Load<Font>("NM/Display");
            pointer = MakePointer();
            map = new ResidenceMap();
            string gpu = SystemInfo.graphicsDeviceName;
            bool useHigh = gpu.Contains("RX 580") || gpu.Contains("RTX 2060");
            volume = Get("volume", 80, 0, 100);
            sensitivity = Get("sensitivity", 100, 25, 200);
            GraphicsLevel = Get("quality", useHigh ? 1 : 2, 0, 2);
            vsync = Get("sync", Probe.Active ? 0 : 1, 0, 1) != 0;
            rayTracing = Get("rt", 0, 0, 1) != 0;
            HudVisible = Get("hud", 1, 0, 1) != 0;
            full = Get("full", Screen.fullScreen ? 1 : 0, 0, 1) != 0;
            BuildModes(useHigh ? 1080 : 0);
            AudioListener.volume = volume * .01f;
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            if (PlayerPrefs.HasKey(Prefix + "x") || modes[resolution].y != Screen.height) ApplyDisplay();
            SetPaused(false);
        }

        static int Get(string key, int fallback, int min, int max)
            => Probe.Active ? fallback : Mathf.Clamp(PlayerPrefs.GetInt(Prefix + key, fallback), min, max);

        void BuildModes(int preferredHeight)
        {
            Vector2Int current = new Vector2Int(Screen.width, Screen.height);
            Vector2Int start = current;
            if (!Probe.Active && !Application.isEditor && full && preferredHeight > 0 && current.y > preferredHeight)
                start = new Vector2Int(Mathf.RoundToInt(current.x * (float)preferredHeight / current.y), preferredHeight);
            Vector2Int saved = new Vector2Int(Get("x", start.x, 1, 16384), Get("y", start.y, 1, 16384));
            Vector2Int native = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            void Add(Vector2Int p)
            {
                if (p.x >= 960 && p.y >= 540 && p.x <= native.x && p.y <= native.y && !modes.Contains(p))
                    modes.Add(p);
            }
            foreach (var m in Screen.resolutions) Add(new Vector2Int(m.width, m.height));
            foreach (int y in new [] { 540, 720, 900, 1080, 1440, 2160 }) Add(new Vector2Int(y * 16 / 9, y));
            Add(native);
            Add(start);
            if (!modes.Contains(current)) modes.Add(current);
            modes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            resolution = Mathf.Max(0, modes.IndexOf(modes.Contains(saved) ? saved : current));
        }

        void ApplyDisplay()
        {
            if (Application.isEditor || Probe.Active) return;
            var size = modes[resolution];
            Screen.SetResolution(size.x, size.y, full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        void Save()
        {
            if (!dirty || Probe.Active) return;
            PlayerPrefs.SetInt(Prefix + "volume", volume);
            PlayerPrefs.SetInt(Prefix + "sensitivity", sensitivity);
            PlayerPrefs.SetInt(Prefix + "quality", GraphicsLevel);
            PlayerPrefs.SetInt(Prefix + "sync", vsync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "rt", rayTracing ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "hud", HudVisible ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "full", full ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "x", modes[resolution].x);
            PlayerPrefs.SetInt(Prefix + "y", modes[resolution].y);
            PlayerPrefs.Save();
            dirty = false;
        }

        public void SetPaused(bool value)
        {
            Paused = value;
            exitPrompt = confirm = false;
            SelectPage(Page.Map);
            heldAxis = Vector2.zero;
            Time.timeScale = value ? 0f : 1f;
            AudioListener.pause = value;
            Cursor.lockState = value || Probe.Active ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value || Probe.Active;
            previousMouse = Input.mousePosition;
            if (!value) Save();
        }

        void OnApplicationFocus(bool value)
        {
            if (Probe.Active) return;
            if (!value && !Application.isEditor && timeInRoom > .5f) SetPaused(true);
            if (value && !Paused) SetPaused(false);
        }

        void OnDisable()
        {
            Save();
            Time.timeScale = 1;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void OnDestroy()
        {
            Destroy(pointer);
            if (map != null) Destroy(map.Plan);
        }

        void Measure()
        {
            scale = Mathf.Max(.1f, Mathf.Min(Screen.width / 1440f, Screen.height / 900f));
            sw = Screen.width / scale;
            sh = Screen.height / scale;
            left = (sw - Width) * .5f;
            top = (sh - 900f) * .5f;
        }

        bool Visible(Row row) => row >= Row.Play || page == Page.Settings && (row != Row.Trace || rayTracingAvailable);
        bool Disabled(Row row) => Application.isEditor && (row == Row.Full || row == Row.Resolution);
        internal void SelectPage(Page value)
        {
            page = value;
            focus = page == Page.Settings ? Row.Sound : Row.Play;
            drag = -1;
        }

        void MoveFocus(int by)
        {
            do focus = (Row)(((int)focus + by + Labels.Length) % Labels.Length);
            while (!Visible(focus) || Disabled(focus));
        }

        void Adjust(Row row, int dir)
        {
            if (!Visible(row) || Disabled(row)) return;
            switch (row)
            {
                case Row.Play: SetPaused(false); return;
                case Row.Quit: exitPrompt = true; confirm = false; return;
                case Row.Look: sensitivity = Mathf.Clamp(sensitivity + dir * 5, 25, 200); break;
                case Row.Sound:
                    volume = Mathf.Clamp(volume + dir * 5, 0, 100);
                    AudioListener.volume = volume * .01f; break;
                case Row.Quality: GraphicsLevel = (GraphicsLevel + 3 + dir) % 3; break;
                case Row.Trace: rayTracing = !rayTracing; break;
                case Row.VSync:
                    vsync = !vsync;
                    QualitySettings.vSyncCount = vsync ? 1 : 0; break;
                case Row.Hud: HudVisible = !HudVisible; break;
                case Row.Resolution:
                    resolution = (resolution + modes.Count + dir) % modes.Count;
                    ApplyDisplay(); break;
                case Row.Full: full = !full; ApplyDisplay(); break;
            }
            dirty = true;
        }

        void ConfirmExit()
        {
            if (confirm)
            {
                Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            exitPrompt = false;
        }

        static bool Hit(KeyCode key) => Input.GetKeyDown(key);

        internal void Back()
        {
            if (exitPrompt) exitPrompt = false;
            else SetPaused(!Paused);
        }

        internal void Submit()
        {
            if (exitPrompt) ConfirmExit();
            else Adjust(focus, 1);
        }

        void ChangePage(int by) => SelectPage((Page)(((int)page + by + Tabs.Length) % Tabs.Length));

        internal void Navigate(int horizontal, int vertical)
        {
            if (exitPrompt)
            {
                if (horizontal != 0 || vertical != 0) confirm = !confirm;
                return;
            }
            if (vertical != 0) MoveFocus(vertical);
            if (horizontal == 0) return;
            if (focus >= Row.Play) ChangePage(horizontal);
            else Adjust(focus, horizontal);
        }

        void Update()
        {
            if (!Paused) timeInRoom += Time.deltaTime;
            if (Probe.Active) return;
            if (Hit(KeyCode.Escape) || Hit(KeyCode.JoystickButton7) || Paused && Hit(KeyCode.JoystickButton1))
            {
                Back();
                return;
            }
            if (!Paused)
            {
                if (Hit(KeyCode.H))
                {
                    HudVisible = !HudVisible;
                    dirty = true;
                    Save();
                }
                return;
            }

            Measure();
            Vector2 raw = Input.mousePosition;
            mouse = new Vector2(raw.x, Screen.height - raw.y) / scale;
            bool click = Input.GetMouseButtonDown(0);
            bool hover = (raw - previousMouse).sqrMagnitude > .5f;
            previousMouse = raw;
            if (!Input.GetMouseButton(0)) drag = -1;
            if (!exitPrompt && drag >= 0)
            {
                DragSlider((Row)drag);
                return;
            }
            var axis = new Vector2(Input.GetAxisRaw("Horizontal"), -Input.GetAxisRaw("Vertical"));
            if (Mathf.Abs(axis.x) > Mathf.Abs(axis.y)) axis.y = 0;
            else axis.x = 0;
            if (axis.sqrMagnitude < .35f) axis = Vector2.zero;
            else axis.Normalize();
            int h = 0, v = 0;
            if (axis != Vector2.zero && (axis != heldAxis || Time.unscaledTime >= nextRepeat))
            {
                nextRepeat = Time.unscaledTime + (axis == heldAxis ? .125f : .38f);
                h = Mathf.RoundToInt(axis.x);
                v = Mathf.RoundToInt(axis.y);
            }
            heldAxis = axis;
            if (Hit(KeyCode.Tab)) v = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? -1 : 1;
            bool submit = Hit(KeyCode.Return) || Hit(KeyCode.KeypadEnter) || Hit(KeyCode.Space) || Hit(KeyCode.JoystickButton0);
            if (!exitPrompt)
            {
                if (Hit(KeyCode.Q) || Hit(KeyCode.JoystickButton4)) { ChangePage(-1); return; }
                if (Hit(KeyCode.E) || Hit(KeyCode.JoystickButton5)) { ChangePage(1); return; }
            }
            Navigate(h, v);
            if (submit) { Submit(); return; }
            if (exitPrompt)
            {
                bool cancelHit = DialogButton(false).Contains(mouse), quitHit = DialogButton(true).Contains(mouse);
                if ((hover || click) && (cancelHit || quitHit)) confirm = quitHit;
                if (click && (cancelHit || quitHit)) ConfirmExit();
                return;
            }
            float wheel = Input.mouseScrollDelta.y;
            if (!click && !hover && Mathf.Abs(wheel) < .1f) return;
            for (int i = 0; i < Tabs.Length; ++i)
            {
                if (!TabSlot(i).Contains(mouse)) continue;
                if (click) SelectPage((Page)i);
                else if (Mathf.Abs(wheel) >= .1f) ChangePage(wheel > 0 ? -1 : 1);
                return;
            }
            for (int i = 0; i < Labels.Length; ++i)
            {
                Row item = (Row)i;
                if (!Visible(item) || Disabled(item)) continue;
                Rect r = Slot(item);
                if (!r.Contains(mouse)) continue;
                focus = item;
                if (click)
                {
                    if ((item == Row.Sound || item == Row.Look) && mouse.x >= r.xMax - 335 && mouse.x < r.xMax - 107)
                    {
                        drag = i;
                        DragSlider(item);
                    }
                    else Adjust(item, mouse.x >= r.xMax - 388 && mouse.x < r.xMax - 188 ? -1 : 1);
                }
                else if (Mathf.Abs(wheel) >= .1f && i < (int)Row.Play) Adjust(item, wheel > 0 ? 1 : -1);
                break;
            }
        }

        void DragSlider(Row row)
        {
            float t = Mathf.Clamp01((mouse.x - (Slot(row).xMax - 326)) / 210f);
            if (row == Row.Sound)
            {
                volume = Mathf.RoundToInt(t * 100);
                AudioListener.volume = volume * .01f;
            }
            else sensitivity = 25 + Mathf.RoundToInt(175f * t);
            dirty = true;
        }

        static string OnOff(bool value) => value ? "Вкл." : "Выкл.";

        string Value(Row row)
        {
            switch (row)
            {
                case Row.Sound: return volume + "%";
                case Row.Look: return sensitivity + "%";
                case Row.Quality: return Quality[GraphicsLevel];
                case Row.Trace: return OnOff(RayTracing);
                case Row.VSync: return OnOff(vsync);
                case Row.Full: return OnOff(full);
                case Row.Hud: return OnOff(HudVisible);
                case Row.Resolution: return modes[resolution].x + " × " + modes[resolution].y;
                default: return "";
            }
        }
    }
}

