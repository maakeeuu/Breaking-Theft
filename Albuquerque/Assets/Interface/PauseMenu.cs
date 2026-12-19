using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    [DefaultExecutionOrder(-200)]
    public sealed class PauseMenu : MonoBehaviour
    {
        public Transform player;
        public bool rayTracingAvailable;
        public bool Paused { get; private set; }
        public int GraphicsLevel { get; private set; }
        internal void PreviewTrace(bool enabled) => rayTracing=enabled;
        public bool RayTracing => rayTracingAvailable && rayTracing;
        public float Sensitivity => sensitivity / 100f;
        public bool HudVisible { get; private set; }

        const string Prefix = "ABQ.Menu.";
        const float W = 812f, Step = 65f;
        static readonly string[] Quality = { "Среднее", "Высокое", "Ультра" };
        static readonly Color Ink = new Color32(14, 29, 26, 255);
        static readonly Color Ivory = new Color32(249, 246, 228, 255);
        static readonly Color Muted = new Color32(189, 202, 189, 255);
        static readonly Color Lime = new Color32(208, 231, 141, 255);
        static readonly Color Rule = new Color32(239, 248, 218, 48);
        enum Row { Sound, Look, Quality, Trace, VSync, Resolution, Full, Hud, Play, Quit }
        static readonly string[] Labels = {
            "Громкость звука", "Чувствительность мыши", "Качество графики",
            "Трассировка лучей", "Вертикальная синхронизация", "Разрешение",
            "Полный экран", "Мини-карта", "Продолжить", "Выйти из игры"
        };
        readonly List<Vector2Int> modes = new List<Vector2Int>();
        Font sans, display;
        Texture2D shade, pointer;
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
            shade = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 128; ++x)
                shade.SetPixel(x, 0, new Color(1, 1, 1, Mathf.SmoothStep(1f, 0f, x / 127f)));
            shade.Apply(false, true);
            pointer = MakePointer();
            volume = Get("volume", 80, 0, 100);
            sensitivity = Get("sensitivity", 100, 25, 200);
            GraphicsLevel = Get("quality", 2, 0, 2);
            vsync = Get("sync", 1, 0, 1) != 0;
            rayTracing = Get("rt", 0, 0, 1) != 0;
            HudVisible = Get("hud", 1, 0, 1) != 0;
            full = Get("full", Screen.fullScreen ? 1 : 0, 0, 1) != 0;
            BuildModes();
            AudioListener.volume = volume * .01f;
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            if (PlayerPrefs.HasKey(Prefix + "x")) ApplyDisplay();
            SetPaused(false);
        }

        static int Get(string key, int fallback, int min, int max)
            => Mathf.Clamp(PlayerPrefs.GetInt(Prefix + key, fallback), min, max);

        void BuildModes()
        {
            Vector2Int current = new Vector2Int(Screen.width, Screen.height);
            Vector2Int saved = new Vector2Int(PlayerPrefs.GetInt(Prefix + "x", current.x),
                                             PlayerPrefs.GetInt(Prefix + "y", current.y));
            Vector2Int native = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            void Add(Vector2Int p)
            {
                if (p.x >= 960 && p.y >= 540 && p.x <= native.x && p.y <= native.y && !modes.Contains(p))
                    modes.Add(p);
            }
            foreach (var m in Screen.resolutions) Add(new Vector2Int(m.width, m.height));
            foreach (int y in new [] { 540, 720, 900, 1080, 1440, 2160 }) Add(new Vector2Int(y * 16 / 9, y));
            Add(native);
            if (!modes.Contains(current)) modes.Add(current);
            modes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            resolution = Mathf.Max(0, modes.IndexOf(modes.Contains(saved) ? saved : current));
        }

        void ApplyDisplay()
        {
            if (Application.isEditor) return;
            var size = modes[resolution];
            Screen.SetResolution(size.x, size.y, full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        void Save()
        {
            if (!dirty) return;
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
            drag = -1;
            focus = Row.Play;
            Time.timeScale = value ? 0f : 1f;
            AudioListener.pause = value;
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
            previousMouse = Input.mousePosition;
            if (!value) Save();
        }

        void OnApplicationFocus(bool value)
        {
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
            Destroy(shade);
        }

        void Measure()
        {
            scale = Mathf.Max(.1f, Mathf.Min(Screen.width / 1050f, Screen.height / 1080f));
            sw = Screen.width / scale;
            sh = Screen.height / scale;
            left = Mathf.Min(158f, sw * .065f);
            top = (sh - 1080f) * .5f + 76f;
        }

        bool Visible(Row row) => row != Row.Trace || rayTracingAvailable;
        bool Disabled(Row row) => Application.isEditor && (row == Row.Full || row == Row.Resolution);
        Rect Slot(Row row)
        {
            if (row == Row.Play || row == Row.Quit)
                return new Rect(left + (row == Row.Play ? 0 : W / 2 + 8), top + 759f, W / 2 - 8, 76f);
            int position = (int)row - (!rayTracingAvailable && (int)row > (int)Row.Trace ? 1 : 0);
            float pitch = rayTracingAvailable ? Step : Step + 9f;
            return new Rect(left, top + 191f + position * pitch, W, pitch - 1f);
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

        void Update()
        {
            if (Hit(KeyCode.Escape) || Hit(KeyCode.JoystickButton7) || Paused && Hit(KeyCode.JoystickButton1))
            {
                if (exitPrompt) exitPrompt = false;
                else SetPaused(!Paused);
                return;
            }
            if (!Paused)
            {
                timeInRoom += Time.deltaTime;
                if (Hit(KeyCode.H)) { Adjust(Row.Hud, 1); Save(); }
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
            if (exitPrompt)
            {
                if (h != 0 || v != 0) confirm = !confirm;
                bool cancelHit = DialogButton(false).Contains(mouse), quitHit = DialogButton(true).Contains(mouse);
                if ((hover || click) && (cancelHit || quitHit)) confirm = quitHit;
                if (submit || click && (cancelHit || quitHit)) ConfirmExit();
                return;
            }
            if (v != 0) MoveFocus(v);
            if (h != 0)
            {
                if (focus == Row.Play || focus == Row.Quit) focus = focus == Row.Play ? Row.Quit : Row.Play;
                else Adjust(focus, h);
            }
            if (submit) { Adjust(focus, 1); return; }
            float wheel = Input.mouseScrollDelta.y;
            if (!click && !hover && Mathf.Abs(wheel) < .1f) return;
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

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || (!Paused && !HudVisible)) return;
            Measure();
            style ??= new GUIStyle { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            Color saved = GUI.color;
            if (Paused) DrawPause();
            else DrawHud();
            GUI.color = saved;
        }

        Rect Pixels(Rect r) => Rect.MinMaxRect(Mathf.Round(r.xMin * scale), Mathf.Round(r.yMin * scale),
                                              Mathf.Round(r.xMax * scale), Mathf.Round(r.yMax * scale));
        static Color Opacity(Color c, float a) { c.a *= a; return c; }

        void Box(Rect r, Color c, Texture2D t = null)
        {
            GUI.color = c;
            GUI.DrawTexture(Pixels(r), t ? t : Texture2D.whiteTexture);
        }
        void Box(float x, float y, float w, float h, Color c) => Box(new Rect(x, y, w, h), c);
        void Label(Rect rect, string text, float size, Color c, TextAnchor align = TextAnchor.MiddleLeft, bool title = false)
        {
            GUI.color = Color.white;
            style.normal.textColor = c;
            style.alignment = align;
            style.font = title ? display : sans;
            style.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * scale));
            GUI.Label(Pixels(rect), text, style);
        }

        void DrawPause()
        {
            Box(0, 0, sw, sh, Opacity(Ink, .30f));
            float edge = left + W + 22;
            var tint = Opacity(Ink, .89f);
            Box(0, 0, edge, sh, tint);
            Box(new Rect(edge, 0, Mathf.Max(400, sw * .35f), sh), tint, shade);
            if (exitPrompt) { DrawConfirm(); return; }

            Box(left, top, 102, 102, Lime);
            Label(new Rect(left + 8, top + 1, 44, 26), "74", 17, Ink);
            Label(new Rect(left, top + 5, 102, 76), "W", 54, Ink, TextAnchor.MiddleCenter);
            Label(new Rect(left, top + 75, 102, 22), "183.84", 15, Ink, TextAnchor.MiddleCenter);
            Label(new Rect(left + 126, top - 19, W - 132, 98), "АЛЬБУКЕРКЕ", 67, Ivory, TextAnchor.MiddleLeft, true);
            Label(new Rect(left + 130, top + 70, W - 136, 35), "Уолтер Уайт   /   308 Negra Arroyo Lane", 23, Muted);
            Label(new Rect(left, top + 126, W, 46), "Настройки", 31, Ivory);
            Label(new Rect(left, top + 129, W, 42), "ПАУЗА", 22, Lime, TextAnchor.MiddleRight, true);
            Box(left, top + 184, W, 2, Rule);
            for (int i = 0; i < (int)Row.Play; ++i)
            {
                var row = (Row)i;
                if (Visible(row)) DrawSetting(row);
            }
            ActionButton(Slot(Row.Play), Labels[(int)Row.Play], focus == Row.Play);
            ActionButton(Slot(Row.Quit), Labels[(int)Row.Quit], focus == Row.Quit);
            string note = Application.isEditor ? "Параметры экрана доступны в сборке для Windows."
                : "Изменения сохраняются при выходе из меню.";
            Label(new Rect(left, top + 845, W, 45), note, 21, Muted);
            Label(new Rect(left, top + 901, W, 42), "W S   выбор        A D   изменить        Enter   принять        Esc   назад", 21, Ivory);
        }

        void ActionButton(Rect r, string text, bool active)
        {
            Box(r, active ? Lime : Opacity(Ivory, .13f));
            Label(r, text, 28, active ? Ink : Ivory, TextAnchor.MiddleCenter);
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

        void DrawSetting(Row row)
        {
            var r = Slot(row);
            bool active = row == focus;
            var fg = active ? Ink : Disabled(row) ? Muted : Ivory;
            var key = active ? Ink : Muted;
            if (active) Box(r, Lime);
            else Box(r.x, r.yMax, r.width, Mathf.Max(1f, 1f / scale), Rule);
            Label(new Rect(r.x + 19, r.y, W - 412, r.height), Labels[(int)row], 25, fg);
            float end = r.xMax;
            if (!Disabled(row))
            {
                Label(new Rect(end - 385, r.y - 2, 48, r.height), "‹", 38, key, TextAnchor.MiddleCenter);
                Label(new Rect(end - 51, r.y - 2, 48, r.height), "›", 38, key, TextAnchor.MiddleCenter);
            }
            if (row == Row.Sound || row == Row.Look)
            {
                float t = row == Row.Sound ? volume / 100f : (sensitivity - 25) / 175f;
                float x = end - 326, y = r.center.y;
                Box(x, y - 3, 210, 6, Opacity(key, .29f));
                Box(x, y - 3, 210 * t, 6, active ? Ink : Lime);
                Box(x + 210 * t - 3, y - 10, 6, 20, fg);
                Label(new Rect(end - 108, r.y, 74, r.height), Value(row), 23, fg, TextAnchor.MiddleCenter);
            }
            else Label(new Rect(end - 336, r.y, 282, r.height), Value(row), 25, fg, TextAnchor.MiddleCenter);
        }

        Rect DialogButton(bool quit) => new Rect(left + (quit ? W / 2 + 8 : 0), sh / 2 + 33, W / 2 - 8, 76);
        void DrawConfirm()
        {
            Label(new Rect(left, sh / 2 - 105, W, 110), "ВЫЙТИ ИЗ ИГРЫ?", 67, Ivory, TextAnchor.MiddleLeft, true);
            ActionButton(DialogButton(false), "Отмена", !confirm);
            ActionButton(DialogButton(true), "Выйти", confirm);
        }

        void DrawHud()
        {
            if (player) DrawMap();
            float a = Mathf.Clamp01(timeInRoom * 3f) * Mathf.Clamp01((8f - timeInRoom) / 1.65f);
            if (a <= 0) return;
            float x = sw - 52f, y = sh - 55f;
            Box(x - 416, y - 100, 416, 100, Opacity(Ink, .85f * a));
            Box(x - 5, y - 100, 5, 100, Opacity(Lime, a));
            Label(new Rect(x - 408, y - 99, 378, 61), "ДОМ УАЙТОВ", 41, Opacity(Ivory, a), TextAnchor.MiddleRight, true);
            Label(new Rect(x - 408, y - 45, 378, 38), "308 Negra Arroyo Lane", 22, Opacity(Lime, a), TextAnchor.MiddleRight);
            Box(51, 49, 896, 54, Opacity(Ink, a * .88f));
            Tip(67, 80, "WASD", "Ходьба", a);
            Tip(254, 79, "Мышь", "Обзор", a);
            Tip(432, 99, "Колесо", "Дистанция", a);
            Tip(680, 42, "H", "Карта", a);
            Tip(809, 48, "Esc", "Пауза", a);
        }
        void Tip(float x, float keyWidth, string key, string help, float alpha)
        {
            Label(new Rect(x, 49, keyWidth, 54), key, 22, Opacity(Lime, alpha));
            Label(new Rect(x + keyWidth, 49, 142, 54), help, 21, Opacity(Ivory, alpha));
        }

        void DrawMap()
        {
            const float units = 23f;
            float cx = 50 + 3.2f * units, cy = sh - 50 - 5.15f * units;
            void Plan(float x, float z, float w, float d, Color c)
                => Box(cx + (x - w * .5f) * units, cy - (z + d * .5f) * units, w * units, d * units, c);
            var wall = new Color32(241, 238, 214, 225);
            var furniture = new Color32(186, 193, 176, 138);
            Plan(0, -1.15f, 6.65f, 8.25f, Opacity(Ink, .75f));
            Plan(0, -1.15f, 5.9f, 7.5f, Opacity(Muted, .18f));
            Plan(0, -4.9f, 6f, .12f, wall);
            Plan(-2.95f, -1.15f, .12f, 7.5f, wall);
            Plan(2.95f, -.1f, .12f, 5.5f, wall);
            Plan(2.95f, -4.31f, .12f, 1.18f, wall);
            Plan(1.95f, 2.6f, 2.1f, .12f, wall);
            Plan(-1.95f, 2.6f, 2.1f, .12f, wall);
            Plan(2.95f, -3.27f, .065f, .92f, furniture);
            Plan(0, 2.6f, 1.8f, .065f, furniture);
            Plan(-2.6f, 0, .68f, 2.6f, furniture);
            Plan(.78f, 0, 1, 2.4f, furniture);
            Plan(-.57f, 0, .68f, 1.42f, furniture);
            Plan(-.7f, 1.86f, .9f, .94f, furniture);
            Plan(-1.6f, -1.85f, .84f, .77f, furniture);
            Plan(2.65f, 0, .54f, 2f, furniture);
            Plan(0, -4.5f, 2.4f, .77f, furniture);
            Vector3 p = player.position;
            float px = cx + units * p.x, py = cy - units * p.z;
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(player.eulerAngles.y, new Vector2(px * scale, py * scale));
            Box(new Rect(px - 15, py - 15, 30, 30), Color.white, pointer);
            GUI.matrix = matrix;
        }

        static Texture2D MakePointer()
        {
            const int size = 96;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Abs(x - 47.5f);
                    float border = Mathf.Min(79 - d * 1.96f - y, y - 30 + d * .5f);
                    t.SetPixel(x, y, border >= 0 ? Lime : border >= -12 ? Ink : Color.clear);
                }
            t.Apply(true, true);
            return t;
        }
    }
}

