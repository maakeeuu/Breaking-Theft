using UnityEngine;

namespace ABQ
{
    internal sealed partial class Handset
    {
        sealed class Device
        {
            public readonly GameObject Model;
            public readonly Texture2D Cover;
            public readonly PhoneDisplay Display;
            public readonly int Rows;

            public Device(Transform parent, string prefab, string cover, string lcd, int rows)
            {
                Rows = rows;
                Cover = Resources.Load<Texture2D>("NM/" + cover);
                Model = Object.Instantiate(Resources.Load<GameObject>("NM/" + prefab), parent, false);
                Model.SetActive(false);
                var panel = Model.transform.Find(cover + "LCD").GetComponent<Renderer>();
                Display = new PhoneDisplay(panel, lcd, cover == "Star");
            }

            public void Dispose()
            {
                Object.Destroy(Display.Image);
                Object.Destroy(Model);
            }
        }

        // Star's three home pages surround its main wallpaper at tile zero.
        static readonly int[] desktops = { 13, 0, 14 };
        readonly WalterMotion actor;
        readonly MenuAudio cues;
        readonly Device vela, star;
        Device active;
        readonly GameClock clock;
        readonly PhoneAudio calls;
        internal readonly Mobile Comms;
        internal bool AwaitJesseCall
        {
            get => Comms.AwaitJesseCall;
            set => Comms.AwaitJesseCall=value;
        }
        internal bool JesseCallConnected => Comms.JesseCall && Comms.State==Mobile.Line.Talking;
        internal void JesseMessage(string text) => Comms.JesseMessage(text);

        internal void DialJesse()
        {
            SyncOwner();
            if(Alarm.Editing || !Comms.DialJesse())return;
            if(!Open)Toggle();
            else Refresh();
        }

        internal void EndJesseCall()
        {
            if(Comms.JesseCall)
            {
                if(Open)Toggle();
                else Comms.HangUp();
            }
            AwaitJesseCall=false;
        }

        readonly PhoneAlarm[] alarms={new(),new()};
        internal PhoneAlarm Alarm => alarms[Comms.Star?1:0];
        internal string AlarmBanner { get; private set; }
        float alarmBannerTime;
        void Banner(string text)
        {
            AlarmBanner=text;
            alarmBannerTime=3;
        }

        internal bool CheckAlarm()
        {
            alarms[Comms.Star?0:1].Trigger(clock.Now);
            if(!Alarm.Trigger(clock.Now))return false;
            calls.Wake();
            Banner("Будильник   "+clock.Now.ToString("HH:mm"));
            return true;
        }

        internal void DisableAlarm()
        {
            Alarm.Disable();
            Banner("Будильник выключен");
            Refresh();
            cues.Back();
        }
        Cast owner;
        float reading, pressAge=1;
        internal PhoneDisplay Display => active.Display;
        public bool Open { get; private set; }
        public bool Visible => actor.PhonePose > 0;
        public int Page { get; private set; }
        public bool Raised => actor.PhonePose >= 1 && active.Model.activeSelf &&
                              vela.Model.activeSelf != star.Model.activeSelf;

        public Handset(WalterMotion actor, MenuAudio cues, GameClock clock)
        {
            this.clock = clock;
            this.actor = actor;
            this.cues = cues;
            calls = new PhoneAudio(actor.gameObject);
            Comms = new Mobile(clock,calls);
            vela = new Device(actor.transform, "Handset", "Vela", "Lcd", 3);
            star = new Device(actor.transform, "StarHandset", "Star", "StarLcd", 4);
            active = vela;
            actor.Handset = active.Model.transform;
            Select(0);
        }

        public void Dispose()
        {
            calls.Dispose();
            vela.Dispose();
            star.Dispose();
        }

        void Select(int page)
        {
            Page = page;
            Refresh();
        }

        void Refresh()
        {
            if (Comms.InApp) Display.ShowApp(Comms,clock.Now);
            else if(Alarm.Editing)Display.ShowAlarm(Alarm,clock.Now);
            else Display.Show(Page,clock.Now);
        }

        internal Texture2D Preview(bool isStar)
        {
            var device = isStar ? star : vela;
            device.Display.Show(0, clock.Now);
            return device.Display.Image;
        }

        internal void Toggle()
        {
            Open = !Open;
            if (!Open)
            {
                if (Comms.State!=Mobile.Line.Idle) Comms.HangUp();
                Alarm.Close();
                Comms.Reset();
                cues.Back();
                return;
            }

            // Cast is added after the handset is constructed. Resolve the owner
            // on pickup and keep that device attached until the arm is lowered.
            SyncOwner();
            var next = Comms.Star ? star : vela;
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
            pressAge=0;
            bool select=dx==0 && dy==0;
            if (Comms.InApp || (select && Page>=1 && Page<=3))
            {
                Comms.Navigate(Page,dy!=0?dy:dx);
                Refresh();
                if (select) cues.Accept(); else cues.Tick();
                return;
            }
            if(Alarm.Editing)
            {
                if(select)
                {
                    Alarm.Save(clock.Now);
                    Banner("Будильник на "+Alarm.Due.Value.ToString("HH:mm"));
                    cues.Accept();
                }
                else { Alarm.Change(dx,dy); cues.Tick(); }
                Refresh();
                return;
            }
            if(select && Page==(Comms.Star?11:7))
            {
                Alarm.Open();
                Refresh();
                cues.Accept();
                return;
            }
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
            if (select) return;
            int col = ((Page - 1) % 3 + dx + 3) % 3;
            int row = ((Page - 1) / 3 + dy + active.Rows) % active.Rows;
            Select(1 + 3 * row + col);
            cues.Tick();
        }

        internal void Back()
        {
            if (Comms.InApp)
            {
                Comms.Back();
                Refresh();
                cues.Back();
                return;
            }
            if(Alarm.Editing){ Alarm.Close(); Refresh(); cues.Back(); return; }
            if (Page == 0) { Toggle(); return; }
            Select(0);
            cues.Back();
        }

        public bool HandleKeys(KeyCode probeKey=KeyCode.None)
        {
            // The opt-in player probe enters a single key edge here; it cannot
            // call a separate, more permissive handset route in the car.
            bool Down(KeyCode key) => probeKey==KeyCode.None ? Input.GetKeyDown(key) : probeKey==key;
            bool up = Down(KeyCode.UpArrow);
            bool enter = Down(KeyCode.Return) || Down(KeyCode.KeypadEnter);
            bool back = Down(KeyCode.Backspace);
            if (!Open && Comms.State==Mobile.Line.Ringing && back)
            {
                Comms.HangUp();
                return true;
            }
            if (!Open && enter && Comms.Alert)
            {
                Toggle();
                if (Comms.State==Mobile.Line.Ringing) Navigate(0,0);
                else if (Comms.CanRead) { Comms.ReadNotice(); Refresh(); }
                else { Select(3); Navigate(0,0); }
                return true;
            }
            if (Down(KeyCode.P) || (!Open && up) ||
                (Open && Down(KeyCode.Escape)))
            {
                Toggle();
                return true;
            }
            if (!Open) return false;
            if(Alarm.Editing && !Comms.InApp && Down(KeyCode.Delete))DisableAlarm();
            else if (back) Back();
            else if (enter) Navigate(0,0);
            else if (up) Navigate(0,-1);
            else if (Down(KeyCode.DownArrow)) Navigate(0,1);
            else if (Down(KeyCode.LeftArrow)) Navigate(-1,0);
            else if (Down(KeyCode.RightArrow)) Navigate(1,0);
            else return false;
            return true;
        }

        internal void SyncOwner()
        {
            if (!owner) owner=actor.GetComponent<Cast>();
            if(owner && owner.IsJesse!=Comms.Star)
            {
                Alarm.Close();
                AlarmBanner=null;
            }
            Comms.SetOwner(owner && owner.IsJesse);
        }

        public void Advance(float dt)
        {
            SyncOwner();
            alarmBannerTime-=dt;
            if(alarmBannerTime<=0)AlarmBanner=null;
            CheckAlarm();
            // Most probes suppress unsolicited messages and calls. CharacterActing explicitly
            // exercises a real connected call, so its Mobile clock must advance normally too.
            if (!Probe.Active || Probe.Comms || Probe.CharacterActing || AwaitJesseCall || Comms.PeteCall) Comms.Advance();
            reading=Mathf.MoveTowards(reading,(Comms.InApp || Alarm.Editing) && Open?1:0,dt*6);
            actor.PhonePose = Mathf.MoveTowards(actor.PhonePose, Open ? 1f : 0f, dt / (Open ? .58f : .45f));
            bool call=Open && (Comms.State==Mobile.Line.Talking || Comms.State==Mobile.Line.Dialing);
            actor.CallToEar=Mathf.MoveTowards(actor.CallToEar,call?1:0,dt/(call?.39f:.43f));
            pressAge=Mathf.Min(1,pressAge+dt);
            actor.HandsetTap=Open && !call && pressAge<.16f?Mathf.Sin(Mathf.PI*pressAge/.16f):0;
            bool inHand = actor.PhonePose >= .22f;
            if (inHand && Open) Refresh();
            if (active.Model.activeSelf != inHand) active.Model.SetActive(inHand);
        }

        public void Draw()
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.32f, .95f, actor.PhonePose));
            if (t <= 0f) return;
            float height = Mathf.Min(Mathf.Min(Screen.width * .79f, Screen.height * .73f),
                Mathf.Max(494f, Screen.height * Mathf.Lerp(.58f,.72f,Mathf.SmoothStep(0,1,reading))));

            // Match the orthographic plates exported by star.py and vela.py.
            bool touch = active == star;
            float unit = touch ? height / 1250f : Mathf.Round(height * .25f) / 300f;
            float w = (touch ? 650 : 480) * unit, h = (touch ? 1250 : 1200) * unit;
            float x = Mathf.Round(Screen.width - w - .029f * Screen.width);
            float y = Mathf.Round(Screen.height - t * (h + .037f * Screen.height));
            if (Comms.State==Mobile.Line.Ringing) x+=Mathf.Round(2*unit*Mathf.Sin(Time.time*94));
            GUI.color = new Color(0,0,0,.37f);
            GUI.DrawTexture(new Rect(x + 6*unit, y + 13*unit, w, h), active.Cover);
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(x, y, w, h), active.Cover);
            var screen = touch
                ? new Rect(Mathf.Round(x + 91*unit), Mathf.Round(y + 238*unit), 468*unit, 780*unit)
                : new Rect(Mathf.Round(x + 90*unit), Mathf.Round(y + 225*unit), 300*unit, 300*unit);
            GUI.DrawTexture(screen, Display.Image, ScaleMode.StretchToFill, false);
        }
    }
}
