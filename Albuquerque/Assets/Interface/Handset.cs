using UnityEngine;

namespace ABQ
{
    internal sealed class Handset
    {
        // Each device owns its LCD mesh instance. Both displays sample the same
        // inset rectangle, even when the atlas tiles are not square.
        sealed class Device
        {
            public readonly GameObject Model;
            public readonly Texture2D Cover, Lcd;
            public readonly int Rows;
            readonly Mesh panel;
            readonly Vector2[] baseUV, mapped;

            public Device(Transform parent, string prefab, string cover, string lcd, int rows)
            {
                Rows = rows;
                Cover = Resources.Load<Texture2D>("NM/" + cover);
                Lcd = Resources.Load<Texture2D>("NM/" + lcd);
                Model = Object.Instantiate(Resources.Load<GameObject>("NM/" + prefab), parent, false);
                Model.SetActive(false);
                panel = Model.transform.Find(cover + "LCD").GetComponent<MeshFilter>().mesh;
                baseUV = panel.uv;
                mapped = new Vector2[baseUV.Length];
            }

            public Rect Show(int page)
            {
                float w = Lcd.width / 4f, h = Lcd.height / (float)Rows;
                var tile = new Rect((page % 4 * w + .5f) / Lcd.width,
                    ((Rows - 1 - page / 4) * h + .5f) / Lcd.height,
                    (w - 1f) / Lcd.width, (h - 1f) / Lcd.height);
                for (int i = 0; i < mapped.Length; i++)
                    mapped[i] = Rect.NormalizedToPoint(tile, baseUV[i]);
                panel.uv = mapped;
                return tile;
            }

            public void Dispose()
            {
                Object.Destroy(panel);
                Object.Destroy(Model);
            }
        }

        // Star's three home pages surround its main wallpaper at tile zero.
        static readonly int[] desktops = { 13, 0, 14 };
        readonly WalterMotion actor;
        readonly MenuAudio cues;
        readonly Device vela, star;
        Device active;
        Rect tile;
        public bool Open { get; private set; }
        public bool Visible => actor.PhonePose > 0;
        public int Page { get; private set; }
        public bool Raised => actor.PhonePose >= 1 && active.Model.activeSelf &&
                              vela.Model.activeSelf != star.Model.activeSelf;

        public Handset(WalterMotion actor, MenuAudio cues)
        {
            this.actor = actor;
            this.cues = cues;
            vela = new Device(actor.transform, "Handset", "Vela", "Lcd", 3);
            star = new Device(actor.transform, "StarHandset", "Star", "StarLcd", 4);
            active = vela;
            actor.Handset = active.Model.transform;
            Select(0);
        }

        public void Dispose()
        {
            vela.Dispose();
            star.Dispose();
        }

        void Select(int page)
        {
            Page = page;
            tile = active.Show(page);
        }

        internal void Toggle()
        {
            Open = !Open;
            if (!Open) { cues.Back(); return; }

            // Cast is added after the handset is constructed. Resolve the owner
            // on pickup and keep that device attached until the arm is lowered.
            var cast = actor.GetComponent<Cast>();
            var next = cast && cast.IsJesse ? star : vela;
            if (next != active)
            {
                active.Model.SetActive(false);
                active = next;
                actor.Handset = active.Model.transform;
            }
            Select(0);
            cues.Accept();
        }

        internal void Navigate(int dx, int dy)
        {
            if (Page == 0 || Page > 3 * active.Rows)
            {
                if (active == star && dx != 0)
                {
                    int i = System.Array.IndexOf(desktops, Page);
                    Select(desktops[(i + dx + desktops.Length) % desktops.Length]);
                    cues.Tick();
                }
                else { Select(1); cues.Accept(); }
                return;
            }
            if (dx == 0 && dy == 0) return; // Applications are visual placeholders.
            int col = ((Page - 1) % 3 + dx + 3) % 3;
            int row = ((Page - 1) / 3 + dy + active.Rows) % active.Rows;
            Select(1 + 3 * row + col);
            cues.Tick();
        }

        internal void Back()
        {
            if (Page == 0) { Toggle(); return; }
            Select(0);
            cues.Back();
        }

        public bool HandleKeys()
        {
            bool up = Input.GetKeyDown(KeyCode.UpArrow);
            if (Input.GetKeyDown(KeyCode.P) || (!Open && up) ||
                (Open && Input.GetKeyDown(KeyCode.Escape)))
            {
                Toggle();
                return true;
            }
            if (!Open) return false;
            if (Input.GetKeyDown(KeyCode.Backspace)) Back();
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Navigate(0,0);
            else if (up) Navigate(0,-1);
            else if (Input.GetKeyDown(KeyCode.DownArrow)) Navigate(0,1);
            else if (Input.GetKeyDown(KeyCode.LeftArrow)) Navigate(-1,0);
            else if (Input.GetKeyDown(KeyCode.RightArrow)) Navigate(1,0);
            else return false;
            return true;
        }

        public void Advance(float dt)
        {
            actor.PhonePose = Mathf.MoveTowards(actor.PhonePose, Open ? 1f : 0f, dt / (Open ? .58f : .45f));
            bool inHand = actor.PhonePose >= .22f;
            if (active.Model.activeSelf != inHand) active.Model.SetActive(inHand);
        }

        public void Draw()
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, .95f, actor.PhonePose));
            if (t <= 0f) return;
            float height = Mathf.Min(Mathf.Min(Screen.width * .79f, Screen.height * .73f),
                Mathf.Max(494f, Screen.height * .58f));

            // Match the orthographic plates exported by star.py and vela.py.
            bool touch = active == star;
            float unit = touch ? height / 1250f : Mathf.Round(height * .25f) / 300f;
            float w = (touch ? 650 : 480) * unit, h = (touch ? 1250 : 1200) * unit;
            float x = Mathf.Round(Screen.width - w - .029f * Screen.width);
            float y = Mathf.Round(Screen.height - t * (h + .037f * Screen.height));
            GUI.color = new Color(0,0,0,.37f);
            GUI.DrawTexture(new Rect(x + 6*unit, y + 13*unit, w, h), active.Cover);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x, y, w, h), active.Cover);
            var screen = touch
                ? new Rect(Mathf.Round(x + 91*unit), Mathf.Round(y + 238*unit), 468*unit, 780*unit)
                : new Rect(Mathf.Round(x + 90*unit), Mathf.Round(y + 225*unit), 300*unit, 300*unit);
            GUI.DrawTextureWithTexCoords(screen, active.Lcd, tile, false);
        }
    }
}
