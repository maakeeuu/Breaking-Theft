using UnityEngine;

namespace ABQ
{
    // One LCD atlas supplies both the small mesh in the hand and the large HUD.
    // Tile 0 is standby, tiles 1..9 are the same menu with a different focus.
    internal sealed class Handset
    {
        readonly WalterMotion actor;
        readonly MenuAudio cues;
        readonly GameObject model;
        readonly Texture2D cover, lcd;
        readonly Mesh panel;
        readonly Vector2[] baseUV, mapped;
        Rect tile;
        public bool Open { get; private set; }
        public bool Visible => actor.PhonePose > 0;
        public int Page { get; private set; }
        public bool Raised => actor.PhonePose >= 1 && model.activeSelf;

        public Handset(WalterMotion actor, MenuAudio cues)
        {
            this.actor = actor;
            this.cues = cues;
            cover = Resources.Load<Texture2D>("NM/Vela");
            lcd = Resources.Load<Texture2D>("NM/Lcd");
            model = Object.Instantiate(Resources.Load<GameObject>("NM/Handset"), actor.transform, false);
            model.SetActive(false);
            actor.Handset = model.transform;
            // Instance just the four LCD vertices. No changes to the shared asset.
            panel = model.transform.Find("VelaLCD").GetComponent<MeshFilter>().mesh;
            baseUV = panel.uv;
            mapped = new Vector2[baseUV.Length];
            Select(0);
        }

        public void Dispose()
        {
            Object.Destroy(panel);
            Object.Destroy(model);
        }

        void Select(int page)
        {
            Page = page;
            float size = lcd.width / 4f;
            tile = new Rect((page % 4 * size + .5f) / lcd.width,
                ((2 - page / 4) * size + .5f) / lcd.height,
                (size - 1f) / lcd.width, (size - 1f) / lcd.height);
            for (int i = 0; i < mapped.Length; i++)
                mapped[i] = Rect.NormalizedToPoint(tile, baseUV[i]);
            panel.uv = mapped;
        }

        internal void Toggle()
        {
            Open = !Open;
            if (Open) { Select(0); cues.Accept(); }
            else cues.Back();
        }

        internal void Navigate(int dx, int dy)
        {
            if (Page == 0) { Select(1); cues.Accept(); return; }
            if (dx == 0 && dy == 0) return; // Applications are visual placeholders.
            int col = ((Page - 1) % 3 + dx + 3) % 3;
            int row = ((Page - 1) / 3 + dy + 3) % 3;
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
            if (model.activeSelf != inHand) model.SetActive(inHand);
        }

        public void Draw()
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, .95f, actor.PhonePose));
            if (t <= 0f) return;
            float height = Mathf.Min(Mathf.Min(Screen.width * .79f, Screen.height * .73f),
                Mathf.Max(494f, Screen.height * .58f));
            float unit = Mathf.Round(height * .25f) / 300f;
            // The camera in vela.py sees a 480 x 1200 plate, LCD from (90,225) to (390,525).
            float x = Mathf.Round(Screen.width - 480 * unit - .029f * Screen.width);
            float y = Mathf.Round(Screen.height - t * (1200 * unit + .037f * Screen.height));
            var body = new Rect(x, y, 480 * unit, 1200 * unit);
            GUI.color = new Color(0,0,0,.37f);
            GUI.DrawTexture(new Rect(x + 6*unit, y + 13*unit, body.width, body.height), cover);
            GUI.color = Color.white;
            GUI.DrawTexture(body, cover);
            var screen = new Rect(Mathf.Round(x + 90*unit), Mathf.Round(y + 225*unit),
                300*unit, 300*unit);
            GUI.DrawTextureWithTexCoords(screen, lcd, tile, false);
        }
    }
}
