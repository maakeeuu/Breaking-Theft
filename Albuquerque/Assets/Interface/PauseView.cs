using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        const float Width = 1296, Panel = 808, Gap = 12;
        const TextAnchor Left = TextAnchor.MiddleLeft, Centre = TextAnchor.MiddleCenter, Right = TextAnchor.MiddleRight;
        static readonly string[] Tabs = { "КАРТА", "НАСТРОЙКИ", "УПРАВЛЕНИЕ" };
        static readonly Color Ink = new Color32(9, 20, 17, 255);
        static readonly Color Black = new Color32(5, 12, 10, 230);
        static readonly Color Ivory = new Color32(249, 246, 228, 255);
        static readonly Color Muted = new Color32(192, 203, 188, 255);
        static readonly Color Lime = new Color32(208, 231, 141, 255);
        static readonly Color Rule = new Color32(239, 248, 218, 55);
        static readonly string[] Notes = {
            "Общая громкость шагов и звуков в комнате.",
            "Скорость поворота камеры при движении мыши.",
            "", "Трассировка лучей для затенения углов и стыков. Увеличивает нагрузку на видеокарту.",
            "Синхронизирует вывод кадров с монитором, чтобы избежать разрывов изображения.",
            "Снижение разрешения уменьшает нагрузку на видеокарту.",
            "Переключает игру между окном и полным экраном без рамки.",
            "Показывает план комнаты и направление движения. В игре нажмите H."
        };
        static readonly string[] Presets = {
            "Более лёгкие тени и сглаживание FXAA. Экранные отражения отключены.",
            "Сглаживание TAA, отражения и контактные тени.",
            "Детальные тени, отражения и глобальное освещение в экранном пространстве."
        };
        static readonly string[] Actions = { "Ходьба", "Обзор", "Дистанция камеры", "Показать или скрыть карту", "Пауза и продолжение", "Переключение разделов", "Выбор и изменение", "Принять" };
        static readonly string[] Keys = { "W  A  S  D", "Мышь", "Колесо мыши", "H", "Esc", "Q  E", "W  S    /    A  D", "Enter" };

        Rect TabSlot(int i) => new Rect(left + i * 434, top + 148, 428, 62);

        Rect Slot(Row row)
        {
            if (row >= Row.Play)
                return new Rect(left + Width - (row == Row.Play ? 456 : 212), top + 788, row == Row.Play ? 236 : 212, 60);
            int position = (int)row - (!rayTracingAvailable && row > Row.Trace ? 1 : 0);
            float pitch = rayTracingAvailable ? 68 : 78;
            return new Rect(left, top + 226 + position * pitch, Panel, pitch - 2);
        }

        Rect DialogButton(bool quit) => new Rect(sw / 2 + (quit ? 5 : -330), sh / 2 + 44, 325, 68);

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            Measure();
            style ??= new GUIStyle { clipping = TextClipping.Clip };
            Color saved = GUI.color;
            if (Paused) DrawPause();
            else DrawHud();
            GUI.color = saved;
        }

        Rect Pixels(Rect r) => Rect.MinMaxRect(Mathf.Round(r.xMin * scale), Mathf.Round(r.yMin * scale),
                                              Mathf.Round(r.xMax * scale), Mathf.Round(r.yMax * scale));
        static Color Opacity(Color c, float a) { c.a *= a; return c; }

        void Box(Rect r, Color c, Texture2D texture = null)
        {
            GUI.color = c;
            GUI.DrawTexture(Pixels(r), texture ? texture : Texture2D.whiteTexture);
        }

        void Box(float x, float y, float w, float h, Color c) => Box(new Rect(x, y, w, h), c);

        void Label(Rect rect, string text, float size, Color colour, TextAnchor align = Left, bool heading = false)
        {
            GUI.color = Color.white;
            style.normal.textColor = colour;
            style.alignment = align;
            style.font = heading ? display : sans;
            style.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * scale));
            GUI.Label(Pixels(rect), text, style);
        }

        void Title(Rect area, string text, float size, TextAnchor align = Left)
        {
            Label(new Rect(area.x + 2, area.y + 3, area.width, area.height), text, size, Ink, align, true);
            Label(area, text, size, Ivory, align, true);
        }

        void Button(Rect r, string text, bool active)
        {
            Box(r, active ? Lime : Black);
            Label(r, text, 24, active ? Ink : Ivory, Centre);
        }

        void DrawPause()
        {
            Box(0, 0, sw, sh, Opacity(Ink, exitPrompt ? .83f : .57f));
            if (exitPrompt)
            {
                Title(new Rect(sw / 2 - 390, sh / 2 - 122, 780, 119), "ВЫЙТИ ИЗ ИГРЫ?", 70, Centre);
                Button(DialogButton(false), "Отмена", !confirm);
                Button(DialogButton(true), "Выйти", confirm);
                return;
            }
            Title(new Rect(left, top + 30, 675, 104), "BREAKING THEFT", 72);
            float end = left + Width;
            Title(new Rect(end - 570, top + 45, 474, 47), "УОЛТЕР УАЙТ", 30, Right);
            Label(new Rect(end - 570, top + 90, 474, 34), "Альбукерке, Нью-Мексико", 21, Ivory, Right);
            Box(end - 74, top + 49, 74, 74, Lime);
            Label(new Rect(end - 68, top + 51, 36, 17), "74", 13, Ink);
            Label(new Rect(end - 74, top + 55, 74, 54), "W", 42, Ink, Centre);
            Label(new Rect(end - 74, top + 102, 74, 19), "183.84", 12, Ink, Centre);

            for (int i = 0; i < Tabs.Length; i++)
            {
                var r = TabSlot(i);
                bool selected = i == (int)page, hover = r.Contains(mouse);
                Box(r, selected ? Ivory : hover ? new Color32(56, 79, 65, 248) : Black);
                if (selected) Box(r.x, r.y - 6, r.width, 6, Lime);
                Label(r, Tabs[i], 29, selected ? Ink : Ivory, Centre, true);
            }

            switch (page)
            {
                case Page.Map: DrawPlan(); break;
                case Page.Settings: DrawSettings(); break;
                case Page.Controls: DrawControls(); break;
            }
            Box(left, top + 788, Panel, 60, Black);
            Key(left + 17, top + 801, 65, "Q E");
            Label(new Rect(left + 94, top + 788, 135, 60), "Разделы", 21, Ivory);
            Key(left + 226, top + 801, 66, "W S");
            Label(new Rect(left + 304, top + 788, 105, 60), "Выбор", 21, Ivory);
            if (page == Page.Settings)
            {
                Key(left + 404, top + 801, 63, "A D");
                Label(new Rect(left + 479, top + 788, 142, 60), "Изменить", 21, Ivory);
            }
            Key(left + 607, top + 801, 74, "Enter");
            Label(new Rect(left + 693, top + 788, 113, 60), "Принять", 21, Ivory);
            Button(Slot(Row.Play), "Esc   Продолжить", focus == Row.Play);
            Button(Slot(Row.Quit), Labels[(int)Row.Quit], focus == Row.Quit);
        }

        void Key(float x, float y, float width, string key)
        {
            Box(x, y, width, 34, Ivory);
            Label(new Rect(x, y, width, 34), key, 20, Ink, Centre);
        }

        void DrawPlan()
        {
            Box(left, top + 226, Panel, 544, Black);
            if (map.Plan && player)
                DrawMap(new Rect(left + (Panel - 640) / 2, top + 248, 640, 500), 56);
            else Label(new Rect(left, top + 226, Panel, 544), "План недоступен", 26, Muted, Centre);
            float x = left + Panel + Gap, y = top + 226;
            Box(x, y, Width - Panel - Gap, 221, Black);
            Label(new Rect(x + 26, y + 12, 420, 72), "ДОМ УАЙТОВ", 46, Ivory, Left, true);
            Label(new Rect(x + 28, y + 83, 420, 40), "308 Negra Arroyo Lane", 24, Muted);
            Box(x + 28, y + 141, 420, 2, Rule);
            Box(new Rect(x + 21, y + 152, 54, 54), Color.white, pointer);
            Label(new Rect(x + 85, y + 151, 350, 57), "Гостиная", 25, Lime);
        }

        void DrawSettings()
        {
            for (int i = 0; i < (int)Row.Play; ++i)
                if (Visible((Row)i)) DrawSetting((Row)i);
            float x = left + Panel + Gap, y = top + 226;
            Box(x, y, Width - Panel - Gap, 239, Black);
            Label(new Rect(x + 26, y + 12, 425, 57), "НАСТРОЙКИ", 32, Ivory, Left, true);
            string note = focus == Row.Quality ? Presets[GraphicsLevel] :
                focus < Row.Play ? Notes[(int)focus] : "Выберите параметр, чтобы изменить его значение.";
            style.wordWrap = true;
            Label(new Rect(x + 26, y + 77, 424, 100), note, 22, Ivory, TextAnchor.UpperLeft);
            style.wordWrap = false;
            Box(x + 26, y + 179, 424, 2, Rule);
            string save = Application.isEditor ? "Экран меняется в сборке для Windows." : "Сохранение при выходе из меню";
            Label(new Rect(x + 26, y + 183, 424, 52), save, 20, Muted);
        }

        void DrawSetting(Row row)
        {
            var r = Slot(row);
            bool active = row == focus;
            Color tone = active ? Ink : Disabled(row) ? Muted : Ivory;
            Color key = active ? Ink : Muted;
            Box(r, active ? Lime : Black);
            Label(new Rect(r.x + 22, r.y, 396, r.height), Labels[(int)row], 24, tone);
            float end = r.xMax;
            if (!Disabled(row))
            {
                Label(new Rect(end - 385, r.y - 2, 48, r.height), "‹", 38, key, Centre);
                Label(new Rect(end - 51, r.y - 2, 48, r.height), "›", 38, key, Centre);
            }
            if (row == Row.Sound || row == Row.Look)
            {
                float t = row == Row.Sound ? volume / 100f : (sensitivity - 25) / 175f;
                float x = end - 326, y = r.center.y;
                Box(x, y - 4, 210, 8, Opacity(key, .32f));
                Box(x, y - 4, 210 * t, 8, active ? Ink : Lime);
                Box(x + 210 * t - 3, y - 11, 6, 22, tone);
                Label(new Rect(end - 108, r.y, 74, r.height), Value(row), 22, tone, Centre);
            }
            else Label(new Rect(end - 336, r.y, 282, r.height), Value(row), 24, tone, Centre);
        }

        void DrawControls()
        {
            for (int i = 0; i < Actions.Length; i++)
            {
                float y = top + 226 + i * 68;
                Box(left, y, Panel, 66, Black);
                Label(new Rect(left + 24, y, 485, 66), Actions[i], 24, Ivory);
                Label(new Rect(left + 510, y, Panel - 535, 66), Keys[i], 24, Lime, Right);
            }
        }

        void DrawHud()
        {
            if (HudVisible && player && map.Plan)
            {
                const float w = 206;
                float h = w / ResidenceMap.Aspect;
                var area = new Rect(43, sh - 40 - h, w, h);
                Box(area, Opacity(Ink, .74f));
                DrawMap(area, 33);
            }
            float a = Mathf.Clamp01(timeInRoom * 4f) * Mathf.Clamp01((7f - timeInRoom) / 1.25f);
            if (a <= 0) return;
            Box(43, 40, 547, 56, Opacity(Black, a));
            Tip(57, 105, "W A S D", "Ходьба", a);
            Tip(267, 42, "H", "Карта", a);
            Tip(411, 56, "Esc", "Пауза", a);

            Rect title = new Rect(sw - 538, sh - 142, 493, 76);
            Label(new Rect(title.x + 2, title.y + 3, 493, 76), "ДОМ УАЙТОВ", 48, Opacity(Ink, a), Right, true);
            Label(title, "ДОМ УАЙТОВ", 48, Opacity(Ivory, a), Right, true);
            var address = new Rect(sw - 542, sh - 73, 498, 37);
            Label(new Rect(address.x + 2, address.y + 2, 498, 37), "308 Negra Arroyo Lane", 21, Opacity(Ink, a), Right);
            Label(address, "308 Negra Arroyo Lane", 21, Opacity(Lime, a), Right);
        }

        void Tip(float x, float keyWidth, string key, string action, float alpha)
        {
            Box(x, 52, keyWidth, 32, Opacity(Ivory, alpha));
            Label(new Rect(x, 52, keyWidth, 32), key, 18, Opacity(Ink, alpha), Centre);
            Label(new Rect(x + keyWidth + 10, 40, 95, 56), action, 20, Opacity(Ivory, alpha));
        }

        void DrawMap(Rect area, float size)
        {
            Box(area, Color.white, map.Plan);
            Vector2 at = map.Position(area, player.position);
            var matrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(90 + player.eulerAngles.y, at * scale);
            Box(new Rect(at.x - size / 2, at.y - size / 2, size, size), Color.white, pointer);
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
