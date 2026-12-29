using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        float pageTime,dialogTime,markerRow;
        float TitleLeft=>Mathf.Max(sw*.082f,sw*.5f-900);
        Rect TitleRow(float n)=>new Rect(TitleLeft,sh*.5f-182+n*73,532,70);
        Rect BackRow=>new Rect(left,top+916,250,59);
        int FirstSlot=>front==Front.Write?SaveBook.Automatic:0;
        Rect FileRow(int i)=>new Rect(left,top+164+(i-FirstSlot)*103,Mathf.Min(span,1170),97);

        bool UpdateFrontEnd()
        {
            if(front==Front.Hidden && !exitPrompt)return false;
            Measure();
            Vector2 raw=Input.mousePosition;
            mouse=new Vector2(raw.x,Screen.height-raw.y)/scale;
            bool hover=(raw-previousMouse).sqrMagnitude>.5f;
            previousMouse=raw;
            float dt=Mathf.Min(Time.unscaledDeltaTime,.1f);
            var target=new Vector2(Mathf.Clamp(2*mouse.x/sw-1,-1,1),Mathf.Clamp(2*mouse.y/sh-1,-1,1));
            drift=Vector2.Lerp(drift,target,1-Mathf.Exp(-dt*5));
            markerRow=Mathf.Lerp(markerRow,titleIndex,1-Mathf.Exp(-dt*20));
            introTime+=dt; smokeTime+=dt; pageTime+=dt; dialogTime+=dt;
            if(front==Front.Loading)
            {
                if(entering && (Probe.Active || !Input.GetMouseButton(0) && !Input.GetKey(KeyCode.Space)))EnterWorld();
                return true;
            }
            if(Probe.Active)return true;

            bool click=Input.GetMouseButtonDown(0);
            bool back=Hit(KeyCode.Escape)||Hit(KeyCode.JoystickButton1)||Input.GetMouseButtonDown(1);
            bool submit=Hit(KeyCode.Return)||Hit(KeyCode.KeypadEnter)||Hit(KeyCode.Space)||Hit(KeyCode.JoystickButton0);
            if(front==Front.Main && introTime<2.64f)
            {
                if(click || back || submit)introTime=3.5f;
                return true;
            }
            var axis=new Vector2(Input.GetAxisRaw("Horizontal"),-Input.GetAxisRaw("Vertical"));
            if(axis.sqrMagnitude<.35f)axis=Vector2.zero;
            else if(Mathf.Abs(axis.x)>Mathf.Abs(axis.y))axis=new Vector2(Mathf.Sign(axis.x),0);
            else axis=new Vector2(0,Mathf.Sign(axis.y));
            int h=0,v=0;
            if(axis!=Vector2.zero && (axis!=heldAxis || Time.unscaledTime>=nextRepeat))
            {
                nextRepeat=Time.unscaledTime+(axis==heldAxis?.135f:.39f);
                h=(int)axis.x; v=(int)axis.y;
            }
            heldAxis=axis;
            if(Hit(KeyCode.Tab))v=Input.GetKey(KeyCode.LeftShift)?-1:1;
            if(exitPrompt)
            {
                if(back){CancelDecision();return true;}
                bool yes=DialogButton(true).Contains(mouse),no=DialogButton(false).Contains(mouse);
                if(h!=0 || v!=0){confirm=!confirm;cues.Tick();}
                if((hover || click) && (yes || no))confirm=yes;
                if(submit || click && (yes || no))AcceptDecision();
                return true;
            }
            if(back || front!=Front.Main && click && BackRow.Contains(mouse))
            {
                if(front==Front.Main)Ask(Decision.Exit);
                else ClosePage();
                return true;
            }
            if(front==Front.Settings)
            {
                if(!Input.GetMouseButton(0))drag=-1;
                if(drag>=0)DragSlider((Row)drag);
                else
                {
                    Navigate(h,v);
                    if(submit)Submit();
                    else SettingPointer(click,hover);
                }
                return true;
            }
            if(Input.mouseScrollDelta.y!=0)v=Input.mouseScrollDelta.y<0?1:-1;
            bool main=front==Front.Main;
            int first=main?(book.Latest<0?1:0):FirstSlot;
            int end=main?titleNames.Length:SaveBook.Count;
            int last=main?titleIndex:slotIndex;
            int selected=first+(last-first+v+end-first)%(end-first);
            bool inside=false;
            if(hover || click)
                for(int n=first;n<end;n++)
                    if((main?TitleRow(n):FileRow(n)).Contains(mouse)){selected=n;inside=true;break;}
            if(selected!=last)cues.Tick();
            if(main)titleIndex=selected;
            else slotIndex=selected;
            if(submit || click && inside)
            {
                if(main)PickTitle();
                else PickSlot();
            }
            return true;
        }

        void DrawFrontEnd()
        {
            DrawFilm();
            if(front==Front.Main)
            {
                float dim=exitPrompt?1-Reveal(dialogTime,0,.14f):1;
                float a=Reveal(introTime,2.1f,.75f)*Reveal(pageTime,0,.26f)*dim;
                var line=TitleRow(markerRow);
                float lx=line.x-25;
                Box(lx,line.y+15,4,40,Opacity(Gold,a));
                Box(lx+4,line.y+33,11,4,Opacity(Gold,a));
                for(int i=0;i<titleNames.Length;i++)
                {
                    bool selected=i==titleIndex;
                    float progress=Reveal(introTime,2.14f+i*.064f,.58f)*Reveal(pageTime,0,.21f)*dim;
                    Rect r=TitleRow(i);
                    r.x+=Mathf.Max(0,1-Mathf.Abs(i-markerRow))*9-(1-progress)*31;
                    Color c=i==0 && book.Latest<0?Opacity(Muted,.62f):selected?Gold:Ivory;
                    Label(r,titleNames[i],43,Opacity(c,progress),TextAnchor.MiddleLeft,true);
                }
                if(titleIndex==0 && book.Latest>=0)
                {
                    var item=book.entries[book.Latest];
                    Text(TitleLeft,line.y-77,600,35,item.caption,21,Opacity(Muted,a));
                }
            }
            else if(front==Front.Loading)
                Text(left,sh-174,640,80,"Загрузка…",38,Ivory,true);
            else
            {
                float a=Reveal(pageTime,0,.27f);
                string heading=front==Front.Settings?"Настройки":front==Front.Write?"Сохранить игру":"Выбрать сохранение";
                Text(left-5,top+8+(1-a)*22,span,94,heading,68,Opacity(Ivory,a),true);
                if(front==Front.Settings)
                {
                    Text(left,top+104,W,54,SettingInfo[(int)focus],23,Gold);
                    for(int i=0;i<(int)Row.Play;i++)if(Visible((Row)i))DrawSetting((Row)i);
                }
                else DrawSlots();
                Label(BackRow,"‹   Назад",31,BackRow.Contains(mouse)?Gold:Ivory,TextAnchor.MiddleLeft,true);
            }
            DrawSaveNotice();
            if(exitPrompt)DrawDecision();
        }

        void DrawSlots()
        {
            for(int i=FirstSlot;i<SaveBook.Count;i++)
            {
                Rect r=FileRow(i);
                bool selected=i==slotIndex;
                var entry=book.entries[i];
                Color main=selected?Ink:Ivory,secondary=selected?Ink:Muted;
                Box(r,selected?Ivory:Opacity(Ink,.83f));
                if(entry.Available && i==book.Latest)Box(r.x,r.y,5,r.height,selected?Gold:Lime);
                Label(new Rect(r.x+24,r.y+4,348,49),slotNames[i],28,main,TextAnchor.MiddleLeft,true);
                Text(r.x+25,r.y+49,330,37,entry.When,21,secondary);
                if(!entry.Available)continue;
                Text(r.x+378,r.y+6,480,48,entry.data.objective,27,main,true);
                Text(r.x+379,r.y+49,400,37,entry.hero,21,secondary);
                Text(r.xMax-312,r.y,287,r.height,entry.summary,24,main,false,TextAnchor.MiddleRight);
            }
        }

        static readonly (string prompt,string note,string action)[] questions={
            ("Выйти из игры?","Несохранённый прогресс будет потерян.","Выйти"),
            ("Вернуться в главное меню?","Несохранённый прогресс будет потерян.","В меню"),
            ("Начать новую игру?","Автосохранения будут заменяться. Ручные сохранения останутся.","Начать"),
            ("Загрузить сохранение?","Несохранённый прогресс будет потерян.","Загрузить"),
            ("Заменить сохранение?","Предыдущую запись в этом слоте вернуть не получится.","Заменить")
        };
        Rect DialogButton(bool yes)=>new Rect(left+(yes?314:0),sh*.5f+74,302,63);
        void DrawDecision()
        {
            var q=questions[(int)decision];
            float a=Reveal(dialogTime,0,.24f);
            float y=sh*.5f;
            float lift=26*(1-a);
            Box(0,0,sw,sh,Opacity(Color.black,.8f*a));
            Box(new Rect(0,0,left+span*.85f,sh),Opacity(Color.black,.92f*a),shade);
            Box(left,y-38+lift,Mathf.Min(span,950)*a,2,Opacity(Gold,a));
            Text(left-3,y-146+lift,span,103,q.prompt,66,Opacity(Ivory,a),true);
            if(playing || decision!=Decision.Exit)
                Text(left,y-27+lift,span,74,q.note,25,Opacity(Muted,a));
            for(int i=0;i<2;i++)
            {
                Rect r=DialogButton(i==1);
                r.y+=lift;
                bool active=confirm==(i==1);
                Box(r,Opacity(active?Gold:Opacity(Ivory,.12f),a));
                Label(r,i==1?q.action:"Отмена",28,Opacity(active?Ink:Ivory,a),Centre,true);
            }
        }

        void DrawSaveNotice()
        {
            if(saveNoticeUntil<=Time.unscaledTime || exitPrompt)return;
            float a=Reveal(saveNoticeUntil-Time.unscaledTime,0,.36f);
            bool inGame=front==Front.Hidden;
            float bottom=car!=null && car.Occupied?303:226;
            var r=new Rect(sw-766,inGame?sh-bottom:sh-104,690,49);
            style.font=sans;
            style.fontSize=Mathf.RoundToInt(21*scale);
            float width=Mathf.Min(r.width,style.CalcSize(saveNotice).x/scale+48);
            if(inGame && Paused)
            {
                r.y=top+18;
                r.x=sw*.5f+width*.5f-r.width;
            }
            Box(r.xMax-width,r.y,width,r.height,Opacity(Black,a));
            Box(r.xMax-4,r.y,4,r.height,Opacity(Lime,a));
            r.x-=22;
            Label(r,saveNotice.text,21,Opacity(Ivory,a),TextAnchor.MiddleRight);
        }
    }
}
