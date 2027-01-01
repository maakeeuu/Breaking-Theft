using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ABQ
{
    [DefaultExecutionOrder(-200)]
    public sealed partial class PauseMenu : MonoBehaviour
    {
        public Transform player;
        public bool rayTracingAvailable;
        internal string HatchHint;
        internal string MovementHint;
        internal bool HandsBusy;
        internal KeyCode TestPhoneKey; // Single frame of UI input in the optional playtest.
        bool CanUsePhone => !walker.DucatiOccupied && !AppearanceControlLocked && !CabinActive && !HasCase && !Paused && !UsingHatch && !Choosing && !Keys.Busy && !Cash.Busy &&
                            (car.Seated || (!car.Occupied && (!HandsBusy || FurniturePhoneAllowed)));
        internal bool Quiet;
        internal bool UsingHatch;
        public bool Paused { get; private set; }
        public int GraphicsLevel { get; private set; }
        internal bool HighFps => highFps;
        internal float DrawDistance => DistanceSteps[distanceStep].metres;
        bool lighterShadows = true, lighterLighting = true;
        internal RenderBudget Budget => new(GraphicsLevel,HighFps,lighterShadows,lighterLighting);
        internal GraphicsUpscaler Upscaler { get; } = new GraphicsUpscaler();
        internal void PreviewTrace(bool enabled) => rayTracing=enabled;
        internal void PreviewQuality(int level) => GraphicsLevel = level;
        internal bool ConfirmingExit => exitPrompt;
        public bool RayTracing => rayTracingAvailable && rayTracing;
        public float Sensitivity => sensitivity / 100f;
        public bool HudVisible { get; private set; }

        const string Prefix = "ABQ.Menu.";
        float W;
        float SettingsStep => Mathf.Min(61f, 716f / ((int)Row.Play - (rayTracingAvailable ? 0 : 1)));
        int tab;
        readonly string[] pages={"КАРТА","НАСТРОЙКИ","УПРАВЛЕНИЕ","ИГРА"};
        Font script;
        Texture2D map, wing;
        string room;
        float enteredAt;
        internal CastSelector Selector { get; private set; }
        internal HouseKeys Keys { get; private set; }
        internal InventoryWheel Wheel { get; private set; }
        internal bool Choosing => Dressing || AppearanceChoosing || Selector?.Choosing == true || Wheel?.Choosing == true || walker && walker.SwitchInputLocked;
        internal bool BeginSwitchFlight(bool jesse)
        {
            if(jesse&&!JesseUnlocked){StoryNotice("Джесси станет доступен после школьной смены");return false;}
            if(BloodActive&&cast.IsJesse&&!jesse){StoryNotice("Сначала завершите дело Джесси");return false;}
            return walker && walker.BeginSwitchFlight(jesse);
        }
        MenuAudio cues;
        internal GameClock Clock { get; } = new GameClock();
        internal Handset Phone { get; private set; }
        float zoom=1;
        // Full-map pan is expressed in world metres. Zero keeps the player
        // centred; dragging the map moves the viewport without changing the
        // world or spawning any marker objects.
        Vector2 mapPan;
        Vector2 mapDragLast;
        bool mapDragging;
        float lastMapSize;
        bool lastMapLarge;
        float span => Mathf.Min(1520,sw*.86f);
        float right => left+span;
        Rect TabRect(int i)=>new Rect(left+span*i/4,top+106,span/4-5,58);
        internal void Page(int i)
        {
            tab=(i+4)%4;
            focus=tab==1?Row.Sound:Row.Play;
            drag=-1;
            ResetMapViewport();
            cues.Tick();
        }
        bool Here(Row item)=>tab==1?(int)item<(int)Row.Play:tab==3&&(int)item>=(int)Row.Play;

        static readonly string[] Quality = { "Среднее", "Высокое", "Ультра" };
        static readonly Color Ink = new Color32(11, 17, 16, 255);
        static readonly Color Ivory = new Color32(249, 246, 228, 255);
        static readonly Color Muted = new Color32(189, 202, 189, 255);
        static readonly Color Lime = new Color32(176, 222, 130, 255);
        static readonly Color Rule = new Color32(239, 248, 218, 48);
        // The last step spans the diagonal of the 25 km world, including a camera boom.
        static readonly (float metres, string label)[] DistanceSteps = {
            (150, "150 м"), (400, "400 м"), (800, "800 м"),
            (1500, "1,5 км"), (2000, "2 км"), (3000, "3 км"),
            (5000, "5 км"), (10000, "10 км"), (36000, "Без ограничений")
        };
        enum Row { Sound, Look, Quality, DrawDistance, Upscaler, Trace, VSync, Resolution, Full, Hud, Fps, Traffic, HighFps, Shadows, Lighting, Antialias, Anisotropy, SpeedBlur, Play, WriteSave, LoadSave, MainMenu, Quit }
        static readonly string[] TrafficOptions={"Выкл.","Низкая","Обычная","Высокая"};
        internal int TrafficLevel { get; private set; }=2;
        static readonly string[] Labels = {
            "Громкость звука", "Чувствительность мыши", "Качество графики", "Дальность прорисовки", "Масштабирование",
            "Трассировка лучей", "Вертикальная синхронизация", "Разрешение",
            "Полный экран", "Мини-карта", "Счётчик FPS", "Плотность трафика", "Высокий ФПС", "Тени", "Отражения и свет", "Сглаживание", "Анизотропная фильтрация", "Размытие при движении", "Продолжить", "Сохранить игру", "Загрузить игру", "Главное меню", "Выйти из игры"
        };
        static readonly string[] SettingInfo = {
            "Общая громкость игры", "Скорость поворота камеры", "Тени, отражения и освещение", "Как далеко видны дороги и здания",
            "Исходное разрешение или доступное масштабирование FSR / DLSS", "Затенение контактов через DXR",
            "Синхронизация с монитором", "Размер изображения в пикселях", "Режим без рамки или окно",
            "Карта, подсказки, прицел и патроны", "Текущая частота кадров и время кадра", "Сколько машин на дорогах", "Меньше мелких деталей вдали",
            "Тени солнца и луны", "Отражения и непрямой свет",
            "Сглаживание краёв объектов", "Чёткость текстур под углом","\u041c\u044f\u0433\u043a\u043e\u0435 \u0440\u0430\u0437\u043c\u044b\u0442\u0438\u0435 \u043f\u043e \u043a\u0440\u0430\u044f\u043c \u043a\u0430\u0434\u0440\u0430 \u043d\u0430 \u0432\u044b\u0441\u043e\u043a\u043e\u0439 \u0441\u043a\u043e\u0440\u043e\u0441\u0442\u0438 \u0442\u0440\u0430\u043d\u0441\u043f\u043e\u0440\u0442\u0430"
        };
        static readonly Row[] ActionRows = { Row.Play, Row.WriteSave, Row.LoadSave, Row.MainMenu, Row.Quit };
        readonly List<Vector2Int> modes = new List<Vector2Int>();
        Font sans, display;
        Texture2D shade, pointer;
        GUIStyle style;
        bool vsync, full, rayTracing, exitPrompt, confirm, dirty, fpsVisible, highFps, upscalerUnavailable, upscalerRecovery;
        UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData samplingCamera;
        int volume, sensitivity, resolution, distanceStep;
        int speedBlurPercent;
        SpeedBlurController speedBlurController;
        internal int SpeedBlurPercent=>speedBlurPercent;
        internal float SpeedBlurStrength=>speedBlurController?speedBlurController.Strength:0;
        internal int SpeedBlurRenderedFrames=>speedBlurController?speedBlurController.RenderedFrames:0;
        internal bool SpeedBlurReady=>speedBlurController&&speedBlurController.Ready;
        internal void ProbeSetSpeedBlur(int value){if(Probe.Active)speedBlurPercent=Mathf.Clamp(value,0,100);}
        UpscalerBackend upscalerPreference;
        const string UpscalerBootAttemptKey = "upscalerBootAttempt";
        float scale, left, top, sw, sh, timeInRoom, nextRepeat;
        float fpsSampleTime;
        int fpsSampleCount;
        string fpsText="60 FPS   16.7 ms";
        Vector2 mouse, previousMouse, heldAxis;
        Row focus = Row.Play;
        int drag = -1;

        void Awake()
        {
            // All controls use fixed Rects and only draw on Repaint.
            useGUILayout = false;
            sans = Resources.Load<Font>("NM/Sans");
            display = Resources.Load<Font>("NM/Display");
            shade = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 128; ++x)
                shade.SetPixel(x, 0, new Color(1, 1, 1, Mathf.SmoothStep(1f, 0f, x / 127f)));
            shade.Apply(false, true);
            pointer = MakePointer();
            map=Resources.Load<Texture2D>("NM/Plan");
            PrepareAtlas();
            wing=HousePlan.Build();
            script=Resources.Load<Font>("NM/MarckScript");
            cues=new MenuAudio(gameObject);
            string gpu = SystemInfo.graphicsDeviceName;
            bool useHigh = gpu.Contains("RX 580") || gpu.Contains("RTX 2060");
            Ledger = new Finances(Clock);
            Phone = new Handset(player.GetComponent<WalterMotion>(), cues, Clock);
            volume = Get("volume", 80, 0, 100);
            sensitivity = Get("sensitivity", 100, 25, 200);
            speedBlurPercent = Get("speedBlur",45,0,100);
            TrafficLevel = Get("traffic",2,0,3);
            GraphicsLevel = Get("quality", useHigh ? 1 : 2, 0, 2);
            distanceStep = Get("drawDistance", 3, 0, DistanceSteps.Length - 1);
            vsync = Get("sync", Probe.Active ? 0 : 1, 0, 1) != 0;
            rayTracing = Get("rt", 0, 0, 1) != 0;
            HudVisible = Get("hud", 1, 0, 1) != 0;
            fpsVisible = Get("fps", 0, 0, 1) != 0;
            highFps = Get("highfps", 0, 0, 1) != 0;
            lighterShadows = Get("fastShadows", 1, 0, 1) != 0;
            lighterLighting = Get("fastLighting", 1, 0, 1) != 0;
            GraphicsSampling.Load(Prefix, !Probe.Active, GraphicsLevel);
            upscalerPreference = (UpscalerBackend)Get("upscaler", (int)UpscalerBackend.NativeFullResolution, 0, (int)UpscalerBackend.FSR1);
            if (TryProbeStartupUpscaler(out var probeUpscaler)) upscalerPreference = probeUpscaler;
            full = Get("full", Screen.fullScreen ? 1 : 0, 0, 1) != 0;
            BuildModes();
            AudioListener.volume = volume * .01f;
            QualitySettings.vSyncCount = vsync ? 1 : 0;
            // Let explicit playtest dimensions win without touching the saved display mode.
            bool testSize = Probe.Active && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-screen-width") >= 0;
            if (!testSize && (PlayerPrefs.HasKey(Prefix + "x") || modes[resolution].x != Screen.width || modes[resolution].y != Screen.height)) ApplyDisplay();
            SetPaused(false);
        }

        void Start()
        {
            cast = player.GetComponent<Cast>();
            Selector = new CastSelector(this, cast, cues);
            walker = player.GetComponent<Walk>();
            if(walker&&walker.view)
            {
                speedBlurController=walker.view.gameObject.AddComponent<SpeedBlurController>();
                speedBlurController.Initialize(walker,this);
            }
            Health = walker.Health;
            Keys = walker.Keys;
            Cash = walker.Cash;
            Ledger.Changed += Transaction;
            Wheel = new InventoryWheel(this, cast, cues, walker.Weapon);
            gun = walker.Weapon;
            wheelSkin = new MenuTexture("WheelSkin");
            StartStory();
            StartFrontEnd();
        }

        static int Get(string key, int fallback, int min, int max)
            => Probe.Active ? fallback : Mathf.Clamp(PlayerPrefs.GetInt(Prefix + key, fallback), min, max);

        void BuildModes()
        {
            Vector2Int current = new Vector2Int(Screen.width, Screen.height);
            Vector2Int native = new Vector2Int(Screen.currentResolution.width, Screen.currentResolution.height);
            Vector2Int start = !Probe.Active && !Application.isEditor && full ? native : current;
            Vector2Int saved = new Vector2Int(Get("x", start.x, 1, 16384), Get("y", start.y, 1, 16384));
            void Add(Vector2Int p)
            {
                if (p.x >= 960 && p.y >= 540 && p.x <= native.x && p.y <= native.y && !modes.Contains(p))
                    modes.Add(p);
            }
            foreach (var m in Screen.resolutions) Add(new Vector2Int(m.width, m.height));
            foreach (int y in new [] { 540, 720, 900, 1080, 1440, 2160 }) Add(new Vector2Int(y * 16 / 9, y));
            Add(native);
            Add(start);
            Add(saved);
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

        // Keep the requested preference even when the current device falls back to Native.
        internal void ApplyUpscalerPreference()
        {
            var requested = upscalerPreference;
            bool guarded = !Probe.Active && UpscalerPolicy.NeedsBootGuard(Upscaler.ProtectedTransitions, requested);
            if (guarded && UpscalerPolicy.RecoverFromBootAttempt(Upscaler.ProtectedTransitions, requested,
                PlayerPrefs.GetInt(Prefix + UpscalerBootAttemptKey, -1)))
            {
                upscalerRecovery = true;
                Debug.LogWarning("ABQ upscaler startup recovery: retaining desired " + requested + ", using Native.");
                return;
            }
            if (guarded)
            {
                PlayerPrefs.SetInt(Prefix + UpscalerBootAttemptKey, (int)requested);
                PlayerPrefs.Save();
            }
            if (Upscaler.TrySelect(requested, startup: true))
            {
                upscalerUnavailable = false;
                if (guarded) StartCoroutine(ConfirmUpscalerBoot(requested));
                return;
            }
            if (guarded) ClearUpscalerBootAttempt();
            upscalerUnavailable = requested != UpscalerBackend.NativeFullResolution;
        }

        // A boot interrupted before sustained rendering must not cause another unsafe automatic attempt.
        IEnumerator ConfirmUpscalerBoot(UpscalerBackend requested)
        {
            yield return new WaitForSecondsRealtime(1f);
            int stable = 0;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (stable < 8 && Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForEndOfFrame();
                if (Upscaler.ActiveBackend != requested) yield break;
                stable = Upscaler.HasReducedInput ? stable + 1 : 0;
            }
            if (stable >= 8 && !Probe.Active &&
                PlayerPrefs.GetInt(Prefix + UpscalerBootAttemptKey, -1) == (int)requested)
                ClearUpscalerBootAttempt();
        }

        void ClearUpscalerBootAttempt()
        {
            if (Probe.Active || !PlayerPrefs.HasKey(Prefix + UpscalerBootAttemptKey)) return;
            PlayerPrefs.DeleteKey(Prefix + UpscalerBootAttemptKey);
            PlayerPrefs.Save();
        }

        void Save()
        {
            if (!dirty || Probe.Active) return;
            GraphicsSampling.Save(Prefix);
            PlayerPrefs.SetInt(Prefix + "volume", volume);
            PlayerPrefs.SetInt(Prefix + "sensitivity", sensitivity);
            PlayerPrefs.SetInt(Prefix + "speedBlur", speedBlurPercent);
            PlayerPrefs.SetInt(Prefix + "traffic", TrafficLevel);
            PlayerPrefs.SetInt(Prefix + "quality", GraphicsLevel);
            PlayerPrefs.SetInt(Prefix + "drawDistance", distanceStep);
            PlayerPrefs.SetInt(Prefix + "sync", vsync ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "rt", rayTracing ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "hud", HudVisible ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "fps", fpsVisible ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "highfps", highFps ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "fastShadows", lighterShadows ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "fastLighting", lighterLighting ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "upscaler", (int)upscalerPreference);
            PlayerPrefs.SetInt(Prefix + "full", full ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "x", modes[resolution].x);
            PlayerPrefs.SetInt(Prefix + "y", modes[resolution].y);
            PlayerPrefs.Save();
            dirty = false;
        }

        public void SetPaused(bool value)
        {
            if(!value){workshopOpen=false;workshopVehicle=null;workshopBike=null;EndBatch();}
            if (value) { EndFitting(); CloseAppearanceMenu(); if(walker)walker.ExitNpcSandbox(); Wheel?.Cancel(); Selector?.Cancel(); if(walker)walker.SkipSwitchFlight(); }
            if(value!=Paused){ if(value)cues.Open();else cues.Close(); }
            if(value&&!Paused){ tab=0;ResetMapViewport(); }
            // Keep an active road route when the pause map closes. The route
            // belongs to gameplay HUD guidance; only the full-map viewport
            // state is reset here. Backspace/Delete on the map cancels it.
            if(!value && Paused)ResetMapViewport();
            if (!value) EndDevelopmentTeleport();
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
            if (Probe.Active) return;
            if (batch != null && !value) SuspendBatch();
            if (!value) { CloseAppearanceMenu(); if(walker)walker.ExitNpcSandbox(); Wheel?.Cancel(); Selector?.Cancel(); if(walker)walker.SkipSwitchFlight(); }
            if (!value && !Paused && !Application.isEditor && timeInRoom > .5f) SetPaused(true);
            if (value && !Paused) SetPaused(false);
        }

        void OnDisable()
        {
            if(batch!=null)SetPaused(false);
            EndFitting(false);
            CloseAppearanceMenu();
            if(walker){walker.ExitNpcSandbox();walker.AbortSwitchFlight();}
            Wheel?.Cancel();
            Selector?.Cancel();
            Save();
            Time.timeScale = 1;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void OnDestroy()
        {
            DisposeTitle();
            DisposeStory();
            mixingAudio?.Dispose();
            bench?.Dispose();
            if (Ledger!=null) Ledger.Changed -= Transaction;
            Wheel?.Dispose();
            Selector?.Dispose();
            Phone?.Dispose();
            Destroy(contactIcon);
            cues?.Dispose(); Destroy(pointer);
            Destroy(wing);
            HousePlan.Release();
            ReleaseAtlas();
            Destroy(shade);
            if (navigationLineMaterial) Destroy(navigationLineMaterial);
            if(speedBlurController)Destroy(speedBlurController);
            Upscaler.Dispose();
        }

        void Measure()
        {
            scale=Mathf.Max(.1f,Mathf.Min(Screen.width/1420f,Screen.height/1080f));
            sw=Screen.width/scale;sh=Screen.height/scale;
            left=(sw-span)*.5f;
            top=(sh-1080)*.5f+74;
            W=span*.66f;
        }

        bool Visible(Row row) => row != Row.Trace || rayTracingAvailable;
        bool Disabled(Row row) => (!highFps && (row == Row.Shadows || row == Row.Lighting)) || (Application.isEditor && (row == Row.Full || row == Row.Resolution))
            || (row == Row.Antialias && Upscaler.OwnsAntialiasing)
            || (row == Row.Anisotropy && GraphicsSampling.MaxAfChoice < 2);

        internal void ApplySamplingQuality(UnityEngine.Rendering.HighDefinition.HDAdditionalCameraData camera)
        {
            samplingCamera = camera;
            GraphicsSampling.ApplyQuality(GraphicsLevel);
            GraphicsSampling.ApplyCamera(camera, Upscaler.OwnsAntialiasing);
        }
        Rect Slot(Row row)
        {
            int index=(int)row;
            if(index>=(int)Row.Play)return new Rect(left,top+182+(index-(int)Row.Play)*80,W,75);
            if(!rayTracingAvailable&&index>(int)Row.Trace)index--;
            float step=SettingsStep;
            return new Rect(left,top+182+index*step,W,step-2);
        }

        void MoveFocus(int by)
        {
            do focus = (Row)(((int)focus + by + Labels.Length) % Labels.Length);
            while (!Here(focus)|| !Visible(focus) || Disabled(focus)); cues.Tick();
        }

        void Adjust(Row row, int dir)
        {
            if (!Visible(row) || Disabled(row)) return;
            if(Paused)cues.Accept();
            switch (row)
            {
                case Row.Play: SetPaused(false); return;
                case Row.WriteSave: OpenSlots(true); return;
                case Row.LoadSave: OpenSlots(false); return;
                case Row.MainMenu: Ask(Decision.Home); return;
                case Row.Quit: Ask(Decision.Exit); return;
                case Row.Look: sensitivity = Mathf.Clamp(sensitivity + dir * 5, 25, 200); break;
                case Row.SpeedBlur: speedBlurPercent=Mathf.Clamp(speedBlurPercent+dir*5,0,100); break;
                case Row.Sound:
                    volume = Mathf.Clamp(volume + dir * 5, 0, 100);
                    AudioListener.volume = volume * .01f; break;
                case Row.Quality: GraphicsLevel = (GraphicsLevel + 3 + dir) % 3; break;
                case Row.DrawDistance: distanceStep = (distanceStep + DistanceSteps.Length + dir) % DistanceSteps.Length; break;
                case Row.Upscaler:
                {
                    var requested = Upscaler.NextSupported(upscalerPreference, dir);
                    bool pending = Upscaler.RequiresRestart(requested);
                    if (!pending && requested != Upscaler.ActiveBackend && !Upscaler.CanSwitchNow) break;
                    if (upscalerRecovery) ClearUpscalerBootAttempt();
                    upscalerRecovery = false;
                    upscalerPreference = requested;
                    upscalerUnavailable = !pending && !Upscaler.TrySelect(requested);
                    break;
                }
                case Row.Antialias:
                    GraphicsSampling.StepAa(dir);
                    GraphicsSampling.ApplyCamera(samplingCamera, Upscaler.OwnsAntialiasing); break;
                case Row.Anisotropy:
                    GraphicsSampling.StepAf(dir); GraphicsSampling.ApplyQuality(GraphicsLevel); break;
                case Row.Trace: rayTracing = !rayTracing; break;
                case Row.VSync:
                    vsync = !vsync;
                    QualitySettings.vSyncCount = vsync ? 1 : 0; break;
                case Row.Hud: HudVisible = !HudVisible; break;
                case Row.Fps: fpsVisible = !fpsVisible; break;
                case Row.HighFps: highFps = !highFps; break;
                case Row.Traffic: TrafficLevel=(TrafficLevel+dir+4)%4;break;
                case Row.Shadows: lighterShadows = !lighterShadows; break;
                case Row.Lighting: lighterLighting = !lighterLighting; break;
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

        static Vector2 MenuKeys()
        {
            bool left=Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
            bool right=Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
            bool up=Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
            bool down=Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow);
            return new Vector2((right?1:0)-(left?1:0),(down?1:0)-(up?1:0));
        }

        void AdvanceFps(float dt)
        {
            if (!fpsVisible) { fpsSampleTime = 0f; fpsSampleCount = 0; return; }
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            fpsSampleTime += dt;
            fpsSampleCount++;
            if (fpsSampleTime < .2f) return;
            float fps = fpsSampleCount / fpsSampleTime;
            float ms = 1000f * fpsSampleTime / fpsSampleCount;
            fpsText = Mathf.RoundToInt(fps) + " FPS   " + ms.ToString("0.0", CultureInfo.InvariantCulture) + " ms";
            fpsSampleTime = 0f;
            fpsSampleCount = 0;
        }

        internal void Navigate(int h, int v)
        {
            if (v != 0) MoveFocus(v);
            if (h != 0)
            {
                if (Here(focus) && tab==3) MoveFocus(h);
                else Adjust(focus, h);
            }
        }

        internal void Submit() => Adjust(focus, 1);
        internal void Back()
        {
            if (batch!=null) BackFromBatch();
            else if (exitPrompt) { CancelDecision(); }
            else if(workshopOpen)CloseWorkshop();
            else SetPaused(!Paused);
        }

        bool HandleSwitchInput(KeyCode probeKey)
        {
            if(!walker || !walker.SwitchInputLocked)return false;
            if(Health.Dead)walker.AbortSwitchFlight();
            else if(!Paused && (probeKey==KeyCode.Escape || !Probe.Active && Hit(KeyCode.Escape)))SetPaused(true);
            else if(!Paused && (probeKey==KeyCode.Space || !Probe.Active && Hit(KeyCode.Space)))walker.SkipSwitchFlight();
            return true;
        }

        void Update()
        {
            AdvanceFps(Time.unscaledDeltaTime);
            // Both actors use this overlay, including frames consumed by phone or mission input.
            if(!Paused && sceneReturn>0)sceneReturn=Mathf.Max(0,sceneReturn-Time.unscaledDeltaTime);
            if(UpdateFrontEnd())return;
            var probeKey=TestPhoneKey;
            TestPhoneKey=KeyCode.None;
            if(MissionFailed){AdvanceFailure(Time.unscaledDeltaTime,probeKey);return;}
            if(Health.Dead && !Paused)
            {
                if(walker.SwitchInputLocked)walker.AbortSwitchFlight();
                if(ActiveMissionHero)FailMission(null);
                else Phone.Advance(Time.unscaledDeltaTime);
                return;
            }
            if(batch!=null){UpdateBatch();return;}
            if(FittingOpen){FittingInput(probeKey);return;}
            if(HandleSwitchInput(probeKey))return;
            if(HandleAppearanceInput(probeKey))return;
            if(AdvanceDevelopmentTeleport(probeKey))return;
            if(FittingInput(probeKey))return;
            if(!Paused&&player)
            {
                string next=Location;
                if(next!=room){enteredAt=timeInRoom;room=next;}
            }
            if(!Paused && SleepBusy)
            {
                AdvanceSleep(Time.unscaledDeltaTime);
                return;
            }
            bool FrameKey(KeyCode key)=>Probe.Active ? probeKey==key : Hit(key);
            if(!Paused && BloodFilm)
            {
                if(FrameKey(KeyCode.Escape))SetPaused(true);
                else AdvanceBloodFilm(Time.deltaTime,FrameKey(KeyCode.Space));
                return;
            }
            if(!Paused && FilmPlaying && AdvanceScene(Time.deltaTime,FrameKey(KeyCode.Space),FrameKey(KeyCode.Escape)))return;
            Wheel.Focus.Advance();
            Selector.Advance();
            if (!Paused && !Choosing)
            {
                AdvanceMapNavigation();
                wakeTime=Mathf.Max(0,wakeTime-Time.unscaledDeltaTime);
                if(!mapPerfFreezeClock)Clock.Advance(Time.unscaledDeltaTime);
                Ledger.Advance();
                int owner=cast.IsJesse?1:0;
                noticeTime[owner]=Mathf.Max(0,noticeTime[owner]-Time.unscaledDeltaTime);
                Phone.Advance(Time.deltaTime);
                bool useSchool=Probe.Active ? probeKey==KeyCode.F : Hit(KeyCode.F);
                if(AdvanceSchool(Time.deltaTime,useSchool))
                {
                    storyActionFrame=Time.frameCount;
                    return;
                }
                bool useBlood=Probe.Active ? probeKey==KeyCode.F : Hit(KeyCode.F);
                if(AdvanceBlood(Time.deltaTime,useBlood,probeKey))
                {
                    if(useBlood)storyActionFrame=Time.frameCount;
                    return;
                }
                bool useStory=!Probe.Active && (Hit(KeyCode.F) || Hit(KeyCode.K) && CanStartBatch);
                if(AdvanceStory(Time.deltaTime,useStory,!Probe.Active && Input.GetKey(KeyCode.Backspace)))
                {
                    if(useStory)storyActionFrame=Time.frameCount;
                    return;
                }
            }
            // Capture runs ignore hardware input. An explicitly queued edge uses
            // the same handset permission and action as regular keyboard input.
            bool probe=Probe.Active;
            if (probe)
            {
                if (!Paused) timeInRoom += Time.deltaTime;
                if (probeKey==KeyCode.None) return;
            }
            if (!probe && !Paused && !CabinActive && !UsingHatch && !car.Occupied && !HandsBusy && !Keys.Busy && !Cash.Busy)
            {
                if ((!HasCase && Wheel.HandleKeys()) || (!OnJob && !BloodActive && (!SchoolActive || cast.IsJesse) && Selector.HandleKeys())) return;
            }
            if (CanUsePhone && Phone.HandleKeys(probe ? probeKey : KeyCode.None)) return;
            if (!Paused && !probe && !CabinActive && Hit(KeyCode.F1)) { OpenWorkshop(); return; }
            if (FrameKey(KeyCode.Escape))
            {
                Back();
                return;
            }
            if (probe) return;
            if (Hit(KeyCode.F3)) { Adjust(Row.Fps, 1); Save(); if (!Paused) return; }
            if (!Paused)
            {
                timeInRoom += Time.deltaTime;
                if(Hit(KeyCode.M)){ SetPaused(true);return; }
                if (Hit(KeyCode.H)) { Adjust(Row.Hud, 1); Save(); }
                return;
            }

            if(workshopOpen){UpdateWorkshopInput();return;}

            Measure();
            Vector2 raw = Input.mousePosition;
            mouse = new Vector2(raw.x, Screen.height - raw.y) / scale;
            bool click = Input.GetMouseButtonDown(0);
            bool hover = (raw - previousMouse).sqrMagnitude > .5f;
            previousMouse = raw;
            if (!Input.GetMouseButton(0)) drag = -1;
            if (!Input.GetMouseButton(0)) mapDragging=false;
            if (!exitPrompt && drag >= 0)
            {
                DragSlider((Row)drag);
                return;
            }
            var mapAxis=MenuKeys();
            var axis=mapAxis;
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
            bool submit = Hit(KeyCode.Return) || Hit(KeyCode.KeypadEnter) || Hit(KeyCode.Space);
            int change=Hit(KeyCode.Q)?-1:Hit(KeyCode.E)?1:0;
            if(Hit(KeyCode.Tab))change=v;
            if(change!=0){Page(tab+change);return;}
            if(click)for(int i=0;i<4;i++)if(TabRect(i).Contains(mouse)){Page(i);return;}
            if(tab==0)
            {
                Rect mapRect=MapViewportRect();
                if(ChoosePlace(mapRect,mouse,click,Input.GetMouseButtonDown(1),Hit(KeyCode.G)))return;
                if(placeIndex)
                {
                    int page=Hit(KeyCode.PageDown)?1:Hit(KeyCode.PageUp)?-1:0;
                    if(page!=0 && ScrollPlaces(mapRect,page*VisiblePlaces(mapRect)))return;
                    float wheel=Input.mouseScrollDelta.y;
                    if(wheel!=0 && new Rect(mapRect.x+22,mapRect.y+117,325,mapRect.height-117).Contains(mouse) &&
                       ScrollPlaces(mapRect,wheel<0?2:-2))return;
                }
                if(Hit(KeyCode.R) && SelectMissionPin(mapRect,mouse,true))return;
                float zoomDelta=mapRect.Contains(mouse)?Input.mouseScrollDelta.y:0f;
                if(Hit(KeyCode.Equals)||Hit(KeyCode.KeypadPlus)||Hit(KeyCode.PageUp))zoomDelta+=1f;
                if(Hit(KeyCode.Minus)||Hit(KeyCode.KeypadMinus)||Hit(KeyCode.PageDown))zoomDelta-=1f;
                ApplyMapInput(mapRect,new MapInput(mapAxis,mouse,zoomDelta,Time.unscaledDeltaTime,submit,
                    Hit(KeyCode.Backspace)||Hit(KeyCode.Delete),Hit(KeyCode.C),
                    Hit(KeyCode.F),click,Input.GetMouseButton(0)));
                return;
            }
            if(tab==2)
            {
                if(h!=0){Page(tab+h);return;}
                if(submit)SetPaused(false);
                return;
            }
            Navigate(h,v);
            if (submit) { Submit(); return; }
            SettingPointer(click,hover);
        }

        void SettingPointer(bool click,bool hover)
        {
            float wheel = Input.mouseScrollDelta.y;
            if (!click && !hover && Mathf.Abs(wheel) < .1f) return;
            for (int i = 0; i < Labels.Length; ++i)
            {
                Row item = (Row)i;
                if (!Here(item) || !Visible(item) || Disabled(item)) continue;
                Rect r = Slot(item);
                if (!r.Contains(mouse)) continue;
                if(focus!=item)cues.Tick();focus = item;
                if (click)
                {
                    if ((item == Row.Sound || item == Row.Look || item == Row.SpeedBlur) && mouse.x >= r.xMax - 335 && mouse.x < r.xMax - 107)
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
            else if(row==Row.SpeedBlur)speedBlurPercent=Mathf.RoundToInt(t*100);
            else sensitivity = 25 + Mathf.RoundToInt(175f * t);
            dirty = true;
        }

        void OnGUI()
        {
            if (Probe.CapturingHead) return;
            if(FittingOpen && Event.current.type==EventType.Repaint)
            {
                Measure();style??=new GUIStyle {alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip};
                var previous=GUI.color;
                DrawFitting();GUI.color=previous;return;
            }
            if(!Paused && walker && walker.SwitchFlightRunning){walker.DrawSwitchFlight();return;}
            if(!Paused && walker && Event.current.type==EventType.Repaint && (AppearanceMenuOpen || walker.NpcSandbox))
            {
                Measure();
                style??=new GUIStyle {alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip};
                Color prior=GUI.color;
                if(AppearanceMenuOpen)DrawAppearanceMenu();else {DrawNpcSandboxHud();if(fpsVisible)DrawFps();}
                GUI.color=prior;return;
            }
            bool filling=walker && walker.Fuel?.ShowQuote==true;
            bool hose=walker && walker.Fuel?.Active==true;
            bool showFuelPayment=filling || (!HudVisible && car!=null && car.Seated && car.FuelProgress>0);
            if (Event.current.type != EventType.Repaint || (!Paused && !SleepBusy && !Health.Dead && !HudVisible && !fpsVisible && !Phone.Visible && !Selector.Visible && !Wheel.Focus.Visible && !showFuelPayment && !hose && !StoryVisible)) return;
            Measure();
            style ??= new GUIStyle { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip };
            Color saved = GUI.color;
            if (front!=Front.Hidden) DrawFrontEnd();
            else if (MissionFailed) DrawMissionFailure();
            else if (DevelopmentTeleportOpen) DrawDevelopmentTeleport();
            else if (batch!=null) DrawBatch();
            else if (Paused && workshopOpen) DrawWorkshop();
            else if (Paused) DrawPause();
            else if (Health.Dead) DrawDeath();
            else if (BloodFilm) DrawBloodFilm();
            else if (FilmPlaying) DrawScene();
            else if (SleepBusy) DrawSleep();
            else if (WalletOpen) DrawWallet();
            else if (Wheel.Focus.Visible) DrawWheel();
            else if (Selector.Visible) DrawSelector();
            else
            {
                if (HudVisible && walker?.Televisions?.Watching!=true) { DrawHud(); DrawWeapon(); DrawKeys(); DrawBalance(); DrawPhoneAlert(); DrawWakeNote(); }
                if(!HudVisible && hose && MovementHint!=null)
                {
                    Box(sw*.5f-175,sh-121,350,55,Opacity(Color.black,.76f));
                    Text(sw*.5f-175,sh-121,350,55,MovementHint,22,Ivory,true,Centre);
                }
                if(showFuelPayment)FuelPrompt(sw-354,sh-157,filling?walker.Fuel.Offer:car.FuelOffer);
                if(StoryVisible && !Phone.Visible && !BloodPhone)DrawStory();
                if(atWardrobe && HudVisible && !Phone.Visible && !FilmPlaying)
                    FieldHint(atHome?"Чтобы открыть гардероб,":"Чтобы примерить одежду,","F");
                if(!Phone.Visible && HudVisible)DrawRvHud();
                if (Phone.Visible) Phone.Draw();
                if(BloodPhone)DrawPete();
                if(sceneReturn>0)Box(0,0,sw,sh,Opacity(Color.black,sceneReturn/ReturnDuration));
            }
            if(front==Front.Hidden && !MissionFailed && !Health.Dead)
            {
                if(exitPrompt)DrawDecision();
                DrawSaveNotice();
                if(!Paused)DrawAppearanceDenied();
                if(fpsVisible)DrawFps();
            }
            GUI.color = saved;
        }

        // HUD and inventory share the same small integers. Keep the cache bounded
        // and preserve the original display for unusually large counts or speeds.
        static readonly string[] HudNumbers = new string[256];
        static string HudNumber(int value)
        {
            if ((uint)value >= HudNumbers.Length) return value.ToString();
            return HudNumbers[value] ??= value.ToString();
        }

        void DrawFps()
        {
            const float x=63, y=15, width=220, height=37;
            Box(x,y,width,height,Opacity(Color.black,.76f));
            Box(x,y,4,height,Lime);
            Text(x+15,y,width-22,height,fpsText,18,Ivory,true);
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

        void Text(float x,float y,float w,float h,string s,int size,Color c,bool bold=false,TextAnchor align=TextAnchor.MiddleLeft)
            =>Label(new Rect(x,y,w,h),s,size,c,align,bold);
        static Color Gold => new Color32(246,199,99,255);
        static Color Black => new Color(0,0,0,.81f);
        Texture2D contactIcon;

        void DrawPhoneAlert()
        {
            var mobile=Phone.Comms;
            if(!mobile.Alert)return;
            bool call=mobile.State==Mobile.Line.Ringing;
            if(call && Phone.Visible)return;
            if(!contactIcon)
            {
                contactIcon=new Texture2D(96,96,TextureFormat.RGBA32,false);
                contactIcon.SetPixels32(PhoneCanvas.Silhouette(96));
                contactIcon.Apply(false,true);
            }
            const float x=63,y=62;
            bool ready=CanUsePhone && !Phone.Open;
            string action=mobile.PeteCall?"Enter   Ответить":call?"Enter   Ответить      Backspace   Отклонить":
                mobile.CanRead?"Enter   Прочитать":"Enter   Вызовы";
            Box(x,y,446,ready?141:96,Black);
            float vibration=call?Mathf.Round(1.7f*Mathf.Sin(Time.time*92)):0;
            Box(new Rect(x+16+vibration,y+15,66,66),Color.white,contactIcon);
            Text(x+100,y+9,316,32,call?"Входящий вызов":mobile.Notice,21,Lime);
            Text(x+100,y+35,331,51,call?mobile.Caller.Name:mobile.NoticeName,31,Ivory,true);
            if(ready)
            {
                Box(x+18,y+96,410,1,Rule);
                Text(x+19,y+98,415,39,action,19,Ivory);
            }
        }

        void DrawSelector()
        {
            float a = Selector.DrawBackground();
            if (a <= 0f) return;
            const float size = 104;
            float x = sw - 2*size - 48;
            float y = sh - size - 48 + 12*(1-a);
            bool jesse = Selector.SelectedJesse;
            string name = Selector.Title(jesse);
            Text(x-69,y-46,280,46,name,32,Opacity(Color.black,.92f*a),true,TextAnchor.MiddleRight);
            Text(x-72,y-49,280,46,name,32,Opacity(Color.white,a),true,TextAnchor.MiddleRight);

            // Two touching portraits. The selection frame stays above their common edge.
            Box(x-4,y-3,2*size+8,size+9,Opacity(Color.black,.48f*a));
            for(int i=0;i<2;++i)
            {
                bool selected = (i == 1) == jesse;
                var r = new Rect(x + i*size,y,size,size);
                Box(r,Opacity(i==0?Lime:Gold,.68f*a));
                Box(r,Opacity(Color.white,a),Selector.Portrait(i==1));
                if (!selected) Box(r,Opacity(Ink,.49f*a));
            }
            float start = x + (jesse ? size : 0);
            Color edge = Opacity(Color.white,a);
            Box(start-3,y-3,size+6,3,edge);
            Box(start-3,y+size,size+6,3,edge);
            Box(start-3,y,3,size,edge);
            Box(start+size,y,3,size,edge);
            float key = y+size*.5f-14;
            Box(x-70,key+3,51,30,Opacity(Color.black,.65f*a));
            Box(x-71,key,51,30,edge);
            Text(x-71,key,51,30,"ALT",21,Opacity(Ink,a),true,TextAnchor.MiddleCenter);
        }

        static readonly (string action, string key)[] Controls =
        {
            ("Ходьба и плавание", "W A S D"),
            ("Тихий шаг или нырок в бассейне", "Левый Ctrl"),
            ("Прыжок на улице или с доски", "Пробел"),
            ("Лечь спать или выйти по лестнице бассейна", "E"),
            ("Пройти через люк в подсобке без телефона", "E"),
            ("Кошелёк и лечение в ITEMS", "Tab   +   E"),
            ("Дверь автодома и водительское кресло", "E"),
            ("Предметы и перенос кейса", "F"),
            ("Рабочий стол в автодоме за Уолтера", "F   /   K"),
            ("Вращать камеру", "Мышь"),
            ("Дистанция камеры", "Колесо мыши"),
            ("Скрыть или показать интерфейс", "H"),
            ("Пауза и возврат в игру", "Esc"),
            ("Сменить вкладку", "Q   /   E"),
            ("Выбрать", "Enter"),
            ("Достать телефон", "P   /   ↑"),
            ("Телефон, SMS, звонки и будильник", "Enter   /   стрелки"),
            ("Назад в телефоне или отбой", "Backspace"),
            ("Сменить персонажа", "Левый Alt + A / D")
        };

        void DrawPause()
        {
            Box(0,0,sw,sh,new Color(.016f,.047f,.039f,.61f));
            Box(new Rect(0,0,sw,sh),new Color(.01f,.08f,.055f,.38f),shade);
            float x=left,y=top;
            Box(x,y,82,82,Ivory);
            Box(x+2,y+2,78,78,new Color32(27,101,64,255));
            Text(x+5,y+5,73,71,"Br",53,Ivory,true,TextAnchor.MiddleCenter);
            Text(x+47,y+1,28,21,"35",14,Ivory,false,TextAnchor.MiddleRight);
            Text(x+86,y-12,720,98,"eaking Theft",71,Ivory,true);
            Text(right-588,y-4,478,50,Selector.CurrentTitle,35,Ivory,true,TextAnchor.MiddleRight);
            Text(right-588,y+43,478,35,"Альбукерке, Нью-Мексико",22,Gold,false,TextAnchor.MiddleRight);
            Box(right-90,y,85,85,Lime);
            Box(new Rect(right-88,y+2,81,81),Color.white,Selector.CurrentPortrait);
            for(int i=0;i<pages.Length;i++)
            {
                Rect r=TabRect(i);
                bool selected=tab==i;
                Box(r,selected?Ivory:r.Contains(mouse)?new Color(.23f,.32f,.25f,.93f):Black);
                if(selected)Box(r.x,r.y-6,r.width,6,Lime);
                Label(r,pages[i],29,selected?Ink:Ivory,TextAnchor.MiddleCenter,true);
            }
            y+=182;
            if(tab==0)
            {
                Rect region=new Rect(x,y,span-5,651);
                Box(region,new Color(.042f,.067f,.061f,.93f));
                for(int i=1;i<23;i++)Box(x+region.width*i/23,y,1.3f,651,Opacity(Muted,.125f));
                for(int i=1;i<10;i++)Box(x,y+i*65,region.width,1.3f,Opacity(Muted,.125f));
                DrawPlan(region,true);
                Box(x,y+651,span-5,66,Black);
                DrawAtlasLegend(region);
            }
            else
            {
                if(tab==1)
                {
                    for(int i=0;i<(int)Row.Play;i++)if(Visible((Row)i))DrawSetting((Row)i);
                }
                if(tab==2)
                {
                    float rowHeight = 656f / Controls.Length;
                    for (int i = 0; i < Controls.Length; i++)
                    {
                        float py = y + i * rowHeight;
                        Box(x,py,W,rowHeight-2,Black);
                        Text(x+20,py,W-285,rowHeight,Controls[i].action,23,Ivory);
                        Text(x+W-260,py,235,rowHeight,Controls[i].key,22,Gold,false,TextAnchor.MiddleRight);
                    }
                }
                if(tab==3)
                    foreach(Row row in ActionRows)ActionButton(Slot(row),Labels[(int)row],focus==row);
                float rx=x+W+16,rw=span-W-21;
                Car helpVehicle=tab==2?(car.Occupied?car:walker.NearbyVehicle(5f)):null;
                if(tab==2 && (walker.DucatiOccupied || walker.Ducati && Vector3.Distance(walker.Ducati.transform.position,player.position)<3.5f))DrawDucatiControls(rx,y,rw);
                else if(helpVehicle!=null)DrawCarControls(rx,y,rw,helpVehicle);
                else
                {
                    Box(rx,y,rw,151,Black);Box(rx,y,rw,5,Lime);
                    Text(rx+20,y+11,rw-36,53,tab==1?Labels[(int)focus]:tab==2?"Телефон":SaveObjective,28,Ivory,true);
                    Text(rx+20,y+65,rw-30,42,tab==1?SettingInfo[(int)focus]:tab==2?"P или Esc — убрать телефон":cast.IsJesse?"Джесси Пинкман":"Уолтер Уайт",20,Muted);
                    Text(rx+20,y+106,rw-30,33,tab==1?"Сохранение при закрытии меню":tab==2?"Контакты, сообщения и вызовы":SaveBlockedReason??"Можно сохранить игру",19,Gold);
                }
                if (tab == 1 && (focus == Row.HighFps || focus == Row.Lighting || focus == Row.Shadows))
                {
                    Box(rx,y+163,rw,143,Black);
                    Text(rx+20,y+171,rw-36,40,"Высокий ФПС",23,Lime,true);
                    Text(rx+20,y+215,rw-32,32,"Тени и свет можно настроить",19,Ivory);
                    Text(rx+20,y+248,rw-32,32,"отдельно. Профиль сохранится.",19,Ivory);
                }
                if (tab == 2 && helpVehicle==null)
                {
                    Box(rx,y+163,rw,151,Black);
                    Text(rx+20,y+171,rw-36,53,"Смена персонажа",28,Ivory,true);
                    Text(rx+20,y+224,rw-32,40,"Выберите героя и отпустите Alt",20,Muted);
                    Text(rx+20,y+269,rw-32,33,"Alt — быстрая смена, Esc — отмена",19,Gold);
                    Box(rx,y+326,rw,332,Black);
                    Text(rx+20,y+334,rw-36,53,"Инвентарь",28,Ivory,true);
                    Text(rx+20,y+389,rw-35,40,"Зажмите Tab и выберите мышью",20,Muted);
                    Text(rx+20,y+429,rw-35,40,"Q / E   Оружие и предметы",20,Muted);
                    Text(rx+20,y+469,rw-35,40,"Tab   Достать или убрать оружие",20,Muted);
                    Text(rx+20,y+509,rw-35,40,"ПКМ   Прицелиться",20,Muted);
                    Text(rx+20,y+549,rw-35,40,"ЛКМ   Выстрел или бросок ключей",20,Muted);
                    Text(rx+20,y+589,rw-35,36,"R   Перезарядка или убрать предмет",19,Gold);
                    Text(rx+20,y+623,rw-35,31,"F   Взять / положить     G   Уронить",19,Ivory);
                }
            }
            float by=top+918;
            if(tab==0)
            {
                Box(left,by,span-5,48,Black);
                Text(left+14,by,span-210,24,"WASD / ЛКМ   Сдвиг      Колесо   Масштаб      ПКМ   Метка под курсором      Enter   В центре      Del   Убрать",17,Ivory);
                Text(left+14,by+24,span-210,24,"G   Места      ЛКМ по названию   Проложить путь      F   Весь город / план дома      C   К игроку      Q / E   Вкладки",16,Muted);
                Text(right-185,by,170,48,"Esc   В игру",20,Lime,false,TextAnchor.MiddleRight);
            }
            else
            {
                string help=tab==1?"W S   Выбор     A D   Изменить":tab==2?"Enter   В игру":"Enter   Выбрать";
                Box(right-1075,by,1070,48,Black);
                Text(right-1057,by,440,48,help,20,Ivory);
                Text(right-587,by,264,48,"Q   /   E     Вкладки",20,Ivory);
                Text(right-319,by,290,48,"Esc     Продолжить",21,Lime,false,TextAnchor.MiddleRight);
            }
        }

        void ActionButton(Rect r, string text, bool active)
        {
            Box(r, active ? Lime : Opacity(Ivory, .13f));
            Label(r, text, 28, active ? Ink : Ivory, TextAnchor.MiddleCenter);
        }

        static string OnOff(bool value) => value ? "Вкл." : "Выкл.";
        string volumeLabel, lookLabel, resolutionLabel;
        int shownVolume=-1, shownLook=-1, shownMode=-1;
        string Value(Row row)
        {
            switch (row)
            {
                case Row.Sound:
                    if (shownVolume != volume) { shownVolume=volume; volumeLabel=volume+"%"; }
                    return volumeLabel;
                case Row.Look:
                    if (shownLook != sensitivity) { shownLook=sensitivity; lookLabel=sensitivity+"%"; }
                    return lookLabel;
                case Row.Quality: return Quality[GraphicsLevel];
                case Row.DrawDistance: return DistanceSteps[distanceStep].label;
                case Row.SpeedBlur: return speedBlurPercent+"%";
                case Row.Upscaler:
                {
                    string active = Upscaler.StatusText;
                    string desired = GraphicsUpscaler.Name(upscalerPreference);
                    if (upscalerRecovery) return active + "\n" + desired + ": сбой запуска";
                    if (upscalerUnavailable) return active + "\n" + desired + " недоступен";
                    if (Upscaler.RequiresRestart(upscalerPreference)) return active + "\n" + desired + " после перезапуска";
                    return active;
                }
                case Row.Fps: return OnOff(fpsVisible);
                case Row.HighFps: return OnOff(highFps);
                case Row.Traffic: return TrafficOptions[TrafficLevel];
                case Row.Shadows: return Budget.CheapShadows ? "Упрощённые" : "По профилю";
                case Row.Lighting: return Budget.CheapLighting ? "Упрощённые" : "По профилю";
                case Row.Antialias: return Upscaler.OwnsAntialiasing ? "В масштабировании" : GraphicsSampling.AaLabel;
                case Row.Anisotropy: return GraphicsSampling.AfLabel;
                case Row.Trace: return OnOff(RayTracing);
                case Row.VSync: return OnOff(vsync);
                case Row.Full: return OnOff(full);
                case Row.Hud: return OnOff(HudVisible);
                case Row.Resolution:
                    if (shownMode != resolution)
                    {
                        shownMode=resolution;
                        resolutionLabel=modes[resolution].x + " × " + modes[resolution].y;
                    }
                    return resolutionLabel;
                default: return "";
            }
        }

        void DrawSetting(Row row)
        {
            var r = Slot(row);
            bool active = row == focus;
            var fg = active ? Ink : Disabled(row) ? Muted : Ivory;
            var key = active ? Ink : Muted;
            if (active) Box(r, Ivory);
            else Box(r,Opacity(Ink,.8f));
            bool sub = row == Row.Shadows || row == Row.Lighting;
            if (sub) Box(r.x + 19, r.center.y - 1, 12, 2, active ? Ink : highFps ? Lime : Rule);
            Label(new Rect(r.x + (sub ? 43 : 19), r.y, W - 438, r.height), Labels[(int)row], sub ? 23 : 25, fg);
            float end = r.xMax;
            if (!Disabled(row))
            {
                Label(new Rect(end - 385, r.y - 2, 48, r.height), "‹", 38, key, TextAnchor.MiddleCenter);
                Label(new Rect(end - 51, r.y - 2, 48, r.height), "›", 38, key, TextAnchor.MiddleCenter);
            }
            if (row == Row.Sound || row == Row.Look || row == Row.SpeedBlur)
            {
                float t = row == Row.Sound ? volume / 100f : row==Row.SpeedBlur ? speedBlurPercent*.01f : (sensitivity - 25) / 175f;
                float x = end - 326, y = r.center.y;
                Box(x, y - 3, 210, 6, Opacity(key, .29f));
                Box(x, y - 3, 210 * t, 6, active ? Ink : Lime);
                Box(x + 210 * t - 3, y - 10, 6, 20, fg);
                Label(new Rect(end - 108, r.y, 74, r.height), Value(row), 23, fg, TextAnchor.MiddleCenter);
            }
            else
            {
                string value = Value(row);
                Label(new Rect(end - 336, r.y, 282, r.height), value,
                    row == Row.Upscaler && value.Contains("\n") ? 19 : 25, fg, TextAnchor.MiddleCenter);
            }
        }

        void DrawPlan(Rect r,bool large)
        {
            if(!map||!player)return;
            bool street=StreetMapFor(large);
            float size=large?MapViewSize(r,street):r.height/6.8f*.55f;
            GUI.color=large?Color.white:Opacity(Color.white,.89f);
            Vector2 point=street?DrawStreet(r,large,out size):HousePlan.Draw(r,player.position,size,scale,map,wing,large?mapPan:Vector2.zero);
            lastMapSize=size;
            lastMapLarge=large;
            DrawNavigationOverlay(r,large,size);
            DrawMissionPin(r,large,size);
            float s=large?57:37;
            float heading=MapHeading;
            if(TryMapMarkerAnchor(r,point,s,heading,scale,out Vector2 anchor))
            {
                // Rotate only after bounding the marker in unrotated screen
                // space. The former inner GUI group clipped the wrong axes.
                var old=GUI.matrix;
                GUIUtility.RotateAroundPivot(heading,anchor*scale);
                Box(new Rect(anchor.x-s/2,anchor.y-s/2,s,s),Color.white,pointer);
                GUI.matrix=old;
            }
            if(large)
            {
                float lx=r.x+22,ly=r.y+21;
                Box(lx,ly,255,47,Black);Box(lx,ly,6,47,Lime);
                Text(lx+18,ly,225,47,Selector.CurrentName,23,Ivory);
                string zoomText=mapOverview?"Весь город":(100f*zoom).ToString(zoom<.1f?"0.##":"0",CultureInfo.InvariantCulture)+" %";
                Text(right-201,r.y+21,164,42,zoomText,23,Ivory,true,TextAnchor.MiddleRight);
                float metres=MapScaleBarMeters(size);
                if(placeIndex)lx=PlaceRow(r,0).xMax+18;
                Box(lx,r.yMax-34,size*metres,3,Ivory);
                string distance=metres>=1000f?(metres/1000f).ToString("0.##",CultureInfo.InvariantCulture)+" км":metres.ToString("0.##",CultureInfo.InvariantCulture)+" м";
                Text(lx,r.yMax-76,128,40,distance,20,Ivory);
                DrawPlaceIndex(r);
            }
        }
        void DrawHud()
        {
            float x=sw-65,y=sh-66;
            Rect mini=new Rect(63,sh-264,291,168);
            Box(mini,new Color(.015f,.033f,.027f,.59f));
            DrawPlan(mini,false);
            if(!Quiet && !Phone.Visible)DrawTurnCue(mini);
            DrawVitals(mini);
            // Keep the progress strip inside the minimap card; never spill into HUD.
            Box(mini.x+1,mini.yMax-5,mini.width-2,4,Black);
            float marker=(mini.width-2)*(StreetMap?Mathf.InverseLerp(-Street.Limit,Street.Limit,player.position.x):HousePlan.Across(player.position));
            Box(mini.x+1,mini.yMax-5,marker,4,Lime);
            Box(mini.x+1+marker,mini.yMax-5,mini.width-2-marker,4,Gold);
            Box(mini.x+Mathf.Clamp(marker-1f,0f,mini.width-4f),mini.yMax-6,4,6,Ivory);
            if(Quiet && !Phone.Visible)
            {
                Box(mini.x,mini.y-39,180,36,Opacity(Color.black,.76f));
                Text(mini.x+13,mini.y-39,164,36,"Тихий шаг",20,Lime,true);
            }
            if(Time.unscaledTime<noticeUntil)
                Strong(sw*.5f-365,y-63,730,56,tableNotice,23,Gold,Centre);
            string prompt=Time.unscaledTime<noticeUntil ? null : MovementHint??HatchHint;
            if(prompt!=null && !Phone.Visible && !CabinActive && Rv?.ByDoor!=true)
            {
                float middle=sw*.5f;
                Box(middle-175,y-61,350,55,Opacity(Color.black,.76f));
                Box(middle-175,y-61,4,55,Lime);
                Text(middle-175,y-61,350,55,prompt,22,Ivory,true,TextAnchor.MiddleCenter);
            }
            if(walker.DucatiOccupied)
            {
                if(walker.DucatiRiding)DrawDucatiDashboard();
                return;
            }
            if(car.Occupied)
            {
                if(car.Seated)DrawDashboard();
                return;
            }
            DrawCargo();
            if(CabinActive || Rv?.ByDoor==true || StoryVisible)return;
            bool arrival=enteredAt<=0;
            float a=Mathf.Clamp01((1-(timeInRoom-enteredAt)/(arrival?8:3))*3);
            if(a<=0 || Phone.Visible)return;
            var (title,subtitle)=MapLocationSplash(player.position,arrival);
            Rect place=new Rect(x-675,y-101,675,79);
            style.alignment=TextAnchor.MiddleRight;style.font=script;
            style.fontSize=Mathf.RoundToInt(63*scale);GUI.color=Color.white;
            style.normal.textColor=Opacity(Color.black,.92f*a);
            var shadeRect=place;shadeRect.position+=new Vector2(3,3);
            GUI.Label(Pixels(shadeRect),title,style);
            style.normal.textColor=Opacity(Ivory,a);
            GUI.Label(Pixels(place),title,style);
            Text(x-494,y-23,497,38,subtitle,24,Opacity(Color.black,a),true,TextAnchor.MiddleRight);
            Text(x-496,y-26,496,38,subtitle,24,Opacity(Gold,a),true,TextAnchor.MiddleRight);
            a=Mathf.Clamp01((1-timeInRoom/8)*3);
            if(a<=0 || CargoVehicle?.CargoControls==true || Phone.Comms.Alert || UsingHatch || HandsBusy || Keys.InHand || Keys.Busy || Cash.InHand || Cash.Busy)return;
            if (gun.Drawn)
            {
                if (gun.Raised > 0) return;
                Box(64,57,446,90,Opacity(Color.black,.72f*a));
                Box(64,57,4,90,Opacity(Lime,a));
                Text(84,62,416,35,"ПКМ   Прицел       ЛКМ   Выстрел",22,Opacity(Ivory,a));
                Text(84,100,416,35,"R   Перезарядка      Tab   Убрать",22,Opacity(Ivory,a));
                return;
            }
            Box(64,57,466,164,Opacity(Color.black,.72f*a));
            Box(64,57,4,164,Opacity(Lime,a));
            Text(84,62,426,35,"WASD   Ходьба      Мышь   Обзор",22,Opacity(Ivory,a));
            Text(84,100,431,35,"P   Телефон          Esc   Пауза",22,Opacity(Ivory,a));
            Text(84,138,431,35,"Левый Alt   Смена персонажа",22,Opacity(Ivory,a));
            Text(84,176,431,35,"Tab   Удерживать для инвентаря",22,Opacity(Ivory,a));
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





