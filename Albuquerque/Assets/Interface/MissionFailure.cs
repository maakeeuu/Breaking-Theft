using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        static readonly string[] FailureOptions={
            "Продолжить с контрольной точки","Начать заново","Выйти из миссии"
        };
        internal bool MissionFailed=>failureDetail!=null;
        internal float FailureElapsed=>failureElapsed;
        string failureDetail;
        float failureElapsed,failureFade,failureFov;
        int failureChoice,failureAxis;
        bool failurePad;

        void FailMission(string reason)
        {
            if(MissionFailed || !OnJob && !SchoolActive)return;
            string title=SchoolActive?SchoolTitle:JobTitle;
            failureDetail=string.IsNullOrEmpty(reason)?title:title+"   /   "+reason;
            failureElapsed=failureFade=0;
            failureFov=walker.view.fieldOfView;
            failureChoice=failureAxis=0;
            failurePad=false;
            schoolWorking=false;
            Wheel.Cancel();
            Selector.Cancel();
            // The simulation must not take input or auto-respawn the player.
            // Let physics and particles coast to a stop on the unscaled clock.
            Paused=true;
            Time.timeScale=Health.Dead?.16f:.32f;
            Cursor.lockState=CursorLockMode.None;
            Cursor.visible=false;
            previousMouse=Input.mousePosition;
            if(!Health.Dead)cues.Back();
        }

        void FailureLoadError()
        {
            failureFade=0;
            failureDetail="Не удалось загрузить задание. Повторите попытку.";
        }

        Rect FailureButton(int index)
        {
            float x=sw*.5f-498,y=sh-158;
            return index switch
            {
                0=>new Rect(x,y,476,62),
                1=>new Rect(x+479,y,235,62),
                _=>new Rect(x+717,y,279,62)
            };
        }

        void AdvanceFailure(float dt,KeyCode probeKey)
        {
            failureElapsed+=dt;
            Time.timeScale=(Health.Dead?.16f:.32f)*(1-Mathf.SmoothStep(0,1,failureElapsed/.82f));
            Health.DefeatGrade(failureElapsed);
            if(failureElapsed-dt<.82f)
                walker.view.fieldOfView=failureFov*(1-.045f*Mathf.SmoothStep(0,1,failureElapsed/.82f));
            if(failureElapsed<.82f)return;
            AudioListener.pause=true;
            if(failureFade>0)
            {
                failureFade+=dt;
                if(failureFade>=.24f)ApplyMissionChoice(failureChoice);
                return;
            }
            Cursor.visible=true;
            Measure();
            bool Key(KeyCode key)=>Probe.Active?probeKey==key:Hit(key);
            int next=failureChoice;
            bool click=!Probe.Active && Input.GetMouseButtonDown(0);
            Vector2 raw=Input.mousePosition;
            bool hover=!Probe.Active && (click || (raw-previousMouse).sqrMagnitude>.5f);
            previousMouse=raw;
            bool picked=false;
            if(hover)
            {
                failurePad=false;
                mouse=new Vector2(raw.x,Screen.height-raw.y)/scale;
                for(int i=0;i<FailureOptions.Length;i++)
                {
                    if(!FailureButton(i).Contains(mouse))continue;
                    next=i;
                    picked=click;
                    break;
                }
            }

            float stick=Probe.Active?0:Input.GetAxisRaw("DriveSteer");
            int axis=Mathf.Abs(stick)>.56f?(int)Mathf.Sign(stick):0;
            int edge=axis==failureAxis?0:axis;
            failureAxis=axis;
            bool back=Key(KeyCode.Escape) || Key(KeyCode.JoystickButton1);
            bool left=Key(KeyCode.LeftArrow) || Key(KeyCode.A) || Key(KeyCode.UpArrow);
            bool right=Key(KeyCode.RightArrow) || Key(KeyCode.D) || Key(KeyCode.DownArrow);
            bool submit=Key(KeyCode.Return) || Key(KeyCode.KeypadEnter) || Key(KeyCode.Space);
            bool accept=Key(KeyCode.JoystickButton0);
            if(left || right || submit || Key(KeyCode.Escape))failurePad=false;
            if(edge!=0 || accept || Key(KeyCode.JoystickButton1))failurePad=true;
            // Back only highlights the exit. A stray Escape cannot discard progress.
            if(back)next=2;
            else if(left || edge<0)next=(failureChoice+2)%3;
            else if(right || edge>0)next=(failureChoice+1)%3;
            if(next!=failureChoice){failureChoice=next;cues.Tick();}
            if(!back && (submit || accept || picked))
            {
                cues.Accept();
                failureFade=.001f;
                Cursor.visible=false;
            }
        }

        void DrawMissionFailure()
        {
            DefeatBanner(failureElapsed,"МИССИЯ ПРОВАЛЕНА",failureDetail);
            float a=Mathf.SmoothStep(0,1,(failureElapsed-.62f)/.31f);
            if(a<=0)return;
            for(int i=0;i<FailureOptions.Length;i++)
            {
                bool selected=failureChoice==i;
                Rect r=FailureButton(i);
                r.y+=12*(1-a);
                Box(r,Opacity(selected?Ivory:Black,a));
                if(selected)Box(r.x,r.yMax-4,r.width,4,Opacity(Gold,a));
                Text(r.x,r.y-1,r.width,r.height,FailureOptions[i],24,Opacity(selected?Ink:Ivory,a),true,Centre);
            }
            Strong(0,sh-85,sw,36,failurePad?"Левый стик   Выбор         A   Подтвердить":
                "A / D   Выбор         Enter   Подтвердить",19,Opacity(Ivory,a),Centre);
            if(failureFade>0)Box(0,0,sw,sh,Opacity(Color.black,Mathf.SmoothStep(0,1,failureFade/.24f)));
        }
    }
}
