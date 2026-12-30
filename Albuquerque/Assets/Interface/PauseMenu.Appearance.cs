using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        static readonly string[] appearanceNames={"Уолтер Уайт","Джесси Пинкман","Мужской NPC","Женский NPC"};
        static readonly string[] appearanceType={"СЮЖЕТНЫЙ ГЕРОЙ","СЮЖЕТНЫЙ ГЕРОЙ","ТЕСТОВАЯ МОДЕЛЬ","ТЕСТОВАЯ МОДЕЛЬ"};
        internal bool AppearanceMenuOpen {get;private set;}
        internal CharacterAppearance AppearanceMenuSelected {get;private set;}
        internal Vector2? TestAppearancePointer;
        internal Vector2 AppearanceProbeCardCenter(int index)
        {
            Measure();var centre=AppearanceCard(Mathf.Clamp(index,0,3)).center*scale;
            return new Vector2(centre.x,Screen.height-centre.y);
        }
        int appearanceConsumedFrame=-1;
        float appearanceDeniedUntil;
        CursorLockMode appearanceCursorLock;
        bool appearanceCursorVisible;
        bool AppearanceChoosing=>AppearanceMenuOpen || appearanceConsumedFrame==Time.frameCount;
        internal bool AppearanceControlLocked=>AppearanceChoosing || walker && walker.NpcSandbox;

        void CloseAppearanceMenu()
        {
            if(!AppearanceMenuOpen)return;
            AppearanceMenuOpen=false;appearanceConsumedFrame=Time.frameCount;
            Cursor.lockState=appearanceCursorLock;
            Cursor.visible=appearanceCursorVisible;
        }

        bool OpenAppearanceMenu()
        {
            if(!walker || Paused || CabinActive || OnJob || SchoolActive || BloodActive || FilmPlaying || HasCase || !walker.MayOpenAppearanceMenu)
            {
                if(!Paused)appearanceDeniedUntil=Time.unscaledTime+2f;
                return false;
            }
            Selector.Cancel();Wheel.Focus.ClearImage();
            appearanceCursorLock=Cursor.lockState;appearanceCursorVisible=Cursor.visible;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            AppearanceMenuSelected=cast.Appearance;AppearanceMenuOpen=true;appearanceDeniedUntil=0;
            cues.Open();return true;
        }

        void ConfirmAppearance(CharacterAppearance selected)
        {
            if(selected==CharacterAppearance.Jesse && !JesseUnlocked)
            {
                StoryNotice("Джесси станет доступен после школьной смены");cues.Back();return;
            }
            if(!cast.HasAppearance(selected))
            {
                appearanceDeniedUntil=Time.unscaledTime+2f;
                cues.Back();return;
            }
            CloseAppearanceMenu();
            if(walker.SelectAppearance(selected))cues.Close();
            else {appearanceDeniedUntil=Time.unscaledTime+2f;cues.Back();}
        }

        bool HandleAppearanceInput(KeyCode injected)
        {
            var testPointer=TestAppearancePointer;TestAppearancePointer=null;
            if(!walker || cast==null)return false;
            bool HitAppearance(KeyCode key)=>Probe.Active?injected==key:Hit(key);
            if(HitAppearance(KeyCode.F5))
            {
                if(AppearanceMenuOpen){CloseAppearanceMenu();cues.Back();}
                else OpenAppearanceMenu();
                return true;
            }
            if(AppearanceMenuOpen)
            {
                if(HitAppearance(KeyCode.Escape)){CloseAppearanceMenu();cues.Back();return true;}
                for(int i=0;i<4;i++)
                    if(HitAppearance((KeyCode)((int)KeyCode.Alpha1+i)))
                    {
                        AppearanceMenuSelected=(CharacterAppearance)i;
                        ConfirmAppearance(AppearanceMenuSelected);return true;
                    }
                int selection=(int)AppearanceMenuSelected;
                int next=selection;
                if(HitAppearance(KeyCode.LeftArrow)||HitAppearance(KeyCode.A))next=(selection+3)%4;
                else if(HitAppearance(KeyCode.RightArrow)||HitAppearance(KeyCode.D))next=(selection+1)%4;
                else if(HitAppearance(KeyCode.UpArrow)||HitAppearance(KeyCode.DownArrow)||
                        HitAppearance(KeyCode.W)||HitAppearance(KeyCode.S))next=(selection+2)%4;
                if(next!=selection){AppearanceMenuSelected=(CharacterAppearance)next;cues.Tick();}
                if(HitAppearance(KeyCode.Return)||HitAppearance(KeyCode.KeypadEnter))
                {ConfirmAppearance(AppearanceMenuSelected);return true;}
                if(Probe.Active?testPointer.HasValue:Input.GetMouseButtonDown(0))
                {
                    Measure();
                    Vector2 raw=Probe.Active?testPointer.Value:(Vector2)Input.mousePosition;
                    Vector2 position=new Vector2(raw.x,Screen.height-raw.y)/scale;
                    for(int i=0;i<4;i++)if(AppearanceCard(i).Contains(position))
                    {
                        AppearanceMenuSelected=(CharacterAppearance)i;
                        ConfirmAppearance(AppearanceMenuSelected);break;
                    }
                }
                return true;
            }
            if(walker.NpcSandbox)
            {
                // All normal owner actions, map/ledger/phone timers, inventory
                // and Left Alt stop here. Motion/look are handled by Walk.
                if(HitAppearance(KeyCode.Escape))
                {
                    walker.ExitNpcSandbox();appearanceConsumedFrame=Time.frameCount;cues.Close();
                }
                return true;
            }
            return false;
        }

        float AppearanceSpan=>Mathf.Min(1260f,sw*.84f);
        Rect AppearancePanel=>new Rect((sw-AppearanceSpan)*.5f,(sh-634)*.5f,AppearanceSpan,634);
        Rect AppearanceCard(int i)
        {
            var panel=AppearancePanel;
            const float gutter=15, margin=29;
            float width=(panel.width-2*margin-3*gutter)/4;
            return new Rect(panel.x+margin+i*(width+gutter),panel.y+146,width,356);
        }

        void DrawAppearanceMenu()
        {
            var panel=AppearancePanel;
            Box(0,0,sw,sh,new Color(.016f,.025f,.022f,.64f));
            Box(panel.x+4,panel.y+7,panel.width,panel.height,new Color(0,0,0,.33f));
            Box(panel,new Color(.037f,.053f,.047f,.98f));
            Box(panel.x,panel.y,panel.width,3,Lime);
            Text(panel.x+29,panel.y+15,panel.width-58,30,"BREAKING THEFT   |   ПРОСМОТР ПЕРСОНАЖЕЙ",19,Lime,true);
            Text(panel.x+29,panel.y+45,panel.width-58,67,"Выбор персонажа",48,Ivory,true);
            Text(panel.x+29,panel.y+112,panel.width-58,28,"Сюжетные герои и отдельные тестовые модели",23,Muted);
            for(int i=0;i<4;i++)
            {
                var id=(CharacterAppearance)i;var r=AppearanceCard(i);
                bool selected=AppearanceMenuSelected==id,active=cast.Appearance==id,ready=cast.HasAppearance(id);
                Color line=selected?Lime:new Color(.37f,.46f,.40f,.52f);
                Box(r,line);
                Box(r.x+2,r.y+2,r.width-4,r.height-4,new Color(.071f,.098f,.084f,1));
                var image=new Rect(r.x+10,r.y+10,r.width-20,235);
                Box(image,new Color(.025f,.036f,.031f,1));
                var texture=i<2?Selector.Portrait(i==1):cast.AppearancePortrait(id);
                if(texture)
                {
                    GUI.color=ready?Color.white:new Color(1,1,1,.4f);
                    GUI.DrawTexture(Pixels(image),texture,ScaleMode.ScaleToFit,true);
                }
                else
                {
                    Text(image.x+8,image.y+84,image.width-16,32,ready?"3D-МОДЕЛЬ":"НЕДОСТУПНА",21,ready?Muted:Gold,true,TextAnchor.MiddleCenter);
                    Text(image.x+8,image.y+117,image.width-16,32,ready?"Выберите для просмотра":"Нет готового ассета",17,Muted,false,TextAnchor.MiddleCenter);
                }
                Box(r.x+12,r.y+12,32,32,Black);
                Text(r.x+12,r.y+12,32,32,(i+1).ToString(),23,selected?Lime:Ivory,true,TextAnchor.MiddleCenter);
                Text(r.x+12,r.y+249,r.width-24,28,appearanceType[i],14,Muted,true);
                Text(r.x+12,r.y+277,r.width-24,38,appearanceNames[i],23,Ivory,true);
                Text(r.x+12,r.y+317,r.width-24,27,active?"ВЫБРАН":ready?"ДОСТУПЕН":"ОЖИДАЕТ ИМПОРТА",16,active?Lime:ready?Muted:Gold,true);
            }
            Box(panel.x+29,panel.y+516,panel.width-58,1,Rule);
            Text(panel.x+29,panel.y+521,panel.width-58,37,
                "NPC: ходьба, взгляд и анимации. Сюжет, время, деньги и позиции героев сохраняются.",22,Muted);
            Text(panel.x+29,panel.y+568,panel.width-58,42,"1–4 / ENTER — выбрать     F5 / ESC — закрыть",21,Ivory,true);
            if(appearanceDeniedUntil>Time.unscaledTime)
                Text(panel.x+29,panel.y+610,panel.width-58,21,"Выбор сейчас недоступен",17,Gold,true);
        }

        void DrawNpcSandboxHud()
        {
            const float width=390;
            float x=sw-width-36;
            Box(x,sh-119,width,83,new Color(.026f,.039f,.034f,.88f));
            Box(x,sh-119,3,83,Lime);
            Text(x+17,sh-115,width-34,32,appearanceNames[(int)cast.Appearance]+"  /  ТЕСТ",21,Lime,true);
            Text(x+17,sh-81,width-34,32,"F5 — персонажи   ESC — вернуться",19,Ivory);
        }

        void DrawAppearanceDenied()
        {
            if(appearanceDeniedUntil<=Time.unscaledTime)return;
            Box(sw*.5f-268,sh-111,536,46,Black);
            Text(sw*.5f-257,sh-111,514,46,"Выбор недоступен: завершите действие",20,Gold,true,TextAnchor.MiddleCenter);
        }
    }
}
