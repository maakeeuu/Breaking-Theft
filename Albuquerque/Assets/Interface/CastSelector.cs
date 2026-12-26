using UnityEngine;

namespace ABQ
{

    internal sealed class CastSelector
    {
        const float TapTime = .22f;
        readonly PauseMenu menu;
        readonly Cast cast;
        readonly MenuAudio cues;
        readonly FocusBackdrop focus;
        readonly Texture2D walter, jesse;
        float started, previousSpeed;
        bool explicitChoice;
        int consumedFrame = -1;

        internal bool Active { get; private set; }
        internal bool Choosing => Active || consumedFrame == Time.frameCount;
        internal bool Visible => focus.Visible;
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
            focus = new FocusBackdrop(menu);
        }

        internal void Begin()
        {
            if (Active || !cast.CanSwitch || menu.Wheel.Active || menu.Paused || menu.Phone.Open || menu.Phone.Visible) return;
            menu.Wheel.Focus.ClearImage();
            focus.Begin();
            Active = true;
            explicitChoice = false;
            SelectedJesse = cast.IsJesse;
            previousSpeed = Time.timeScale;
            Time.timeScale = previousSpeed * .12f;
            started = Time.unscaledTime;
            cues.Open();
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
            focus.End();
            if (commit && SelectedJesse != cast.IsJesse)
            {
                commit=menu.BeginSwitchFlight(SelectedJesse);
                if(commit)focus.ClearImage();
            }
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

        internal void Advance() => focus.Advance();
        internal float DrawBackground() => focus.DrawBackground();

        internal void Cancel()
        {
            End(false);
            focus.ClearImage();
        }

        internal void Dispose()
        {
            End(false);
            focus.Dispose();
        }
    }
}
