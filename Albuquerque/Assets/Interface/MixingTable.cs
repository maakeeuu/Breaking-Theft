using UnityEngine;
using Stage = ABQ.MixingSession.Stage;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        MixingSession batch;
        MixingAudio mixingAudio;
        MixingTable bench;
        RenderTexture tableImage;
        bool batchSuspended;
        int batchClosed=-1;
        internal bool BatchClosedThisFrame => batchClosed==Time.frameCount;
        string tableNotice;
        float noticeUntil;

        internal bool TryBeginBatch()
        {
            if(batch!=null || !walker || Choosing || WalletOpen || UsingHatch || Phone.Comms.State!=Mobile.Line.Idle)
                return false;
            if(cast.IsJesse || !walker.CanSwitchHero || walker.Fuel.Active ||
               gun.Drawn || gun.Reloading || Keys.InHand || Cash.InHand)
            {
                tableNotice=cast.IsJesse?"За столом работает Уолтер":"Встаньте на ноги и освободите руки";
                noticeUntil=Time.unscaledTime+2.5f;
                return false;
            }
            bench??=new MixingTable();
            if(!bench.Ready)
            {
                bench.Dispose();
                bench=null;
                Debug.LogError("ABQ: missing table assets or unsupported mixing shader");
                return false;
            }
            mixingAudio??=new MixingAudio(gameObject);
            tableImage=new RenderTexture(1920,1080,0,RenderTextureFormat.ARGB32) { name="Mixing table" };
            SetPaused(true);
            NewBatch();
            return true;
        }

        void NewBatch()
        {
            batch=new MixingSession(Wheel.SampleCount+1,System.Environment.TickCount);
            batchSuspended=false;
            noticeUntil=0;
            bench.Draw(tableImage,batch);
        }

        void SuspendBatch()
        {
            if(batch.Scored)return;
            batch.Release();
            batchSuspended=true;
            mixingAudio.Quiet();
        }

        void BackFromBatch()
        {
            if(batch.Scored){SetPaused(false);return;}
            if(batchSuspended)batchSuspended=false;
            else SuspendBatch();
            cues.Back();
        }

        void EndBatch()
        {
            if(batch==null)return;
            batchClosed=Time.frameCount;
            batch=null;
            mixingAudio.Quiet();
            tableImage.Release();
            Destroy(tableImage);
            tableImage=null;
            bench?.Dispose();
            bench=null;
        }

        static float TableScale => Mathf.Min(Screen.width/1920f,Screen.height/1080f);
        void UpdateBatch()
        {
            if(Probe.Active || !Application.isFocused)return;
            if(Hit(KeyCode.Escape)){ BackFromBatch(); return; }
            bool enter=Hit(KeyCode.Return) || Hit(KeyCode.KeypadEnter);
            if(batchSuspended)
            {
                if(Hit(KeyCode.Backspace))SetPaused(false);
                else if(enter)BackFromBatch();
                return;
            }
            if(batch.Scored)
            {
                if(enter)SetPaused(false);
                else if(Hit(KeyCode.R))NewBatch();
                return;
            }
            Vector3 raw=Input.mousePosition;
            var input=new MixingSession.InputFrame {
                Pointer=bench.Pointer(batch,new Vector2(960,540)+
                    new Vector2(raw.x-Screen.width*.5f,Screen.height*.5f-raw.y)/TableScale),
                Edge=(Hit(KeyCode.D)||Hit(KeyCode.RightArrow)?1:0)-(Hit(KeyCode.A)||Hit(KeyCode.LeftArrow)?1:0),
                Nudge=Input.mouseScrollDelta.y*.021f,
                Press=Input.GetMouseButtonDown(0), Held=Input.GetMouseButton(0),
                Assist=Input.GetKey(KeyCode.Space), AssistPressed=Hit(KeyCode.Space),
                Turn=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)
                    -(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0)
            };
            var cue=batch.Step(Time.unscaledDeltaTime,input);
            switch(cue)
            {
                case MixingSession.Cue.Glass: mixingAudio.Glass();break;
                case MixingSession.Cue.Fault:
                case MixingSession.Cue.Switch: mixingAudio.Click();break;
                case MixingSession.Cue.Strike: mixingAudio.Strike(batch.Sheet.Count);break;
                case MixingSession.Cue.Pickup:
                    bench.PickCrystal(batch.LastPickupPointer,batch.Elapsed);
                    mixingAudio.Click();break;
                case MixingSession.Cue.Seal:
                    Wheel.RecordSample(batch.Number,batch.Quality);
                    mixingAudio.Quiet();mixingAudio.Seal();break;
            }
            switch(batch.Phase)
            {
                case Stage.Powder:
                case Stage.Pour: mixingAudio.Run(batch.Bottle?2:1,batch.Stream);break;
                case Stage.Stir: mixingAudio.Run(3,Mathf.Abs(batch.Spin)/6);break;
                case Stage.Warm: mixingAudio.Run(4,batch.Repair?0:batch.Bubbling?1:batch.Heat*.55f);break;
                case Stage.Rest: mixingAudio.Run(4,1-batch.Rested);break;
                case Stage.Freeze: mixingAudio.Run(5,1-batch.Frozen*.54f);break;
                default: mixingAudio.Run(0,0);break;
            }
            bench.Draw(tableImage,batch);
        }

        string TableTip()
        {
            if(batchSuspended)return "Enter   Продолжить                       Backspace   Выйти без образца";
            if(batch.Repair)return "Пропал контакт!   Верни стрелку к зелёной метке";
            switch(batch.Phase)
            {
                case Stage.Inspect:return batch.Warning>0?"На дне остались пятна. Выбери другой стакан":"Выбери чистый стакан";
                case Stage.Zero:return "Совмести стрелку с зелёной меткой и удержи её";
                case Stage.Powder:
                case Stage.Pour:
                    if(batch.Returning)return "";
                    if(batch.Gripped)return batch.Fill>=.9935f?"Отпусти!":batch.Stream>0?"Отпусти на зелёной метке":"Поднеси к центру";
                    return batch.Bottle?"Зажми ЛКМ на бутылке справа и поднеси к центру":"Зажми ЛКМ на стакане слева и поднеси к центру";
                case Stage.Stir:
                    string direction=batch.Direction>0?"по часовой стрелке":"против часовой стрелки";
                    return batch.Reverse?"Смени направление. Веди "+direction :
                        batch.Warning>0?"Веди ровнее, держи темп в зелёной зоне":"Зажми ЛКМ в чаше и веди "+direction;
                case Stage.SwitchOn:return "Нажми красный выключатель справа";
                case Stage.Warm:return batch.Bubbling?"Выключай!":batch.Warning>0?"Рано. Дождись сигнала":"Нажми выключатель, когда загорится зелёная лампа";
                case Stage.Rest:return "Дай смеси осесть";
                case Stage.Freeze:return "Пласт застывает";
                case Stage.Crack:return batch.Sheet.Complete?"":batch.Warning>0?"Выбери целый участок":
                    batch.Charging?"Отпусти в зелёной зоне":"Наведи на целый участок. Удерживай ЛКМ для замаха";
                case Stage.Assay:return "Проверка образца";
                case Stage.Wrap:return batch.Closure>0?"Удерживай, пока пакет не закроется":"Зажми ЛКМ над лотком, чтобы собрать осколки";
                default:return "Enter   Закончить                       R   Новая партия";
            }
        }

        string TableKeys()
        {
            if(batch.Repair || batch.Phase==Stage.Zero)return "Колесо мыши  /  A и D   Повернуть регулятор";
            return batch.Phase switch {
                Stage.Inspect=>"ЛКМ   Выбрать        A / D   Переключить        Пробел   Взять",
                Stage.Stir=>batch.Direction>0?"Или нажимай D в ритм":"Или нажимай A в ритм",
                Stage.Crack=>"Пробел   Замах с автоприцелом",
                Stage.SwitchOn or Stage.Warm=>"Пробел   Выключатель",
                Stage.Powder or Stage.Pour or Stage.Wrap=>"Пробел   Удерживать",
                _=>""
            };
        }

        // A single short gauge, shared only by actions that need timing or feedback.
        void TableGauge()
        {
            float value=0,target=-1,margin=0;
            string label="";
            if(batch.Repair || batch.Phase==Stage.Zero)
            {
                value=batch.Lock/(batch.Repair?.85f:1.55f);
                label=batch.Repair?"КОНТАКТ":"ВЕСЫ    "+(batch.Pass+1)+" / 3";
            }
            else switch(batch.Phase)
            {
                case Stage.Inspect:
                    var spot=bench.PickSpot(batch.Pick);
                    Box(spot.x-28,spot.y-3,56,7,Black);
                    Box(spot.x-26,spot.y-2,52,4,Gold);
                    return;
                case Stage.Stir:
                    value=batch.Spin*batch.Direction/7;
                    target=batch.Speed/7; margin=.98f/7;
                    label="ТЕМП    "+(batch.Pass+1)+" / 3";
                    break;
                case Stage.Warm:value=batch.Heat;label="ЦИКЛ";break;
                case Stage.Freeze:value=batch.Frozen;break;
                case Stage.Collect:
                    value=(batch.Picked+(batch.Collecting?.45f:0))/MixingSession.RequiredPickups;
                    if(batch.AutoCollect>0)value=1;
                    label="СБОР";
                    break;
                case Stage.Crack:
                    if(batch.Charging){value=batch.Force;target=.775f;margin=.091f;label="СИЛА";}
                    else
                    {
                        value=batch.Sheet.Coverage;
                        if(!batch.Sheet.Complete)
                        {
                            var p=bench.PatchSpot(batch.Sheet.NextSpot);
                            for(int i=-1;i<=1;i+=2)
                            {
                                Box(p.x+11*i-6,p.y-2,12,4,Black);
                                Box(p.x+11*i-5,p.y-1,10,2,Ivory);
                            }
                        }
                    }
                    break;
                case Stage.Assay:value=batch.Age/3; break;
                case Stage.Done:
                    if(batch.Worst!=null)Strong(80,793,1760,46,"Больше всего очков потеряно  /  "+batch.Worst,23,Gold,Centre);
                    return;
                default:return;
            }
            const float x=792,w=336;
            float y=batch.Phase==Stage.Zero || batch.Phase==Stage.Warm ? 126:921;
            value=Mathf.Clamp01(value);
            if(label.Length>0)Strong(600,y-43,720,36,label,20,Ivory,Centre);
            Box(x-2,y-2,w+4,11,Black);
            Box(x,y,w,7,Opacity(Ivory,.35f));
            if(target<0)Box(x,y,value*w,7,Gold);
            else
            {
                Box(x+(target-margin)*w,y-1,w*margin*2,9,Lime);
                Box(x+target*w-1,y-2,2,11,Ivory);
                Box(x+value*w-4,y-8,8,23,Black);
                Box(x+value*w-2,y-6,4,19,Ivory);
                if(batch.Phase==Stage.Stir)Box(x,y+15,batch.Blend*w,3,Gold);
            }
        }

        string TableSubtitle()
        {
            if(batchSuspended)return "Работа приостановлена";
            if(batch.Repair || batch.Enough && (batch.Phase is Stage.Powder or Stage.Pour) || batch.Phase==Stage.Warm && batch.Bubbling)return null;
            return batch.Phase switch {
                Stage.Powder when batch.Age<4 => "Джесси    Мистер Уайт, может, я подержу?",
                Stage.Pour when batch.Age<3 => "Уолтер    Лучше убери локоть со стола.",
                Stage.Stir when batch.Age<3.6f => "Джесси    Я вообще-то его и держал. Он шатается.",
                Stage.Warm when batch.Age<3 => "Уолтер    Тогда держи.",
                Stage.Freeze when batch.Age<3.6f => "Джесси    Молоток я, кстати, сам принёс.",
                Stage.Done => batch.Quality==MixingSession.Ceiling ? "Джесси    Да ладно… Мы это сделали?" :
                    batch.Quality>=900?"Уолтер    Запиши результат, Джесси.":"Уолтер    Видишь этот оттенок? Есть над чем работать.",
                _ => null
            };
        }

        void InputKey(float x,float y,float w,string glyph,bool active=true)
        {
            var edge=active?new Color32(228,220,192,220):new Color32(92,99,94,170);
            var face=active?new Color32(38,51,48,210):new Color32(18,28,28,180);
            Box(x+2,y+3,w,34,Opacity(Color.black,.48f));
            Box(x,y,w,31,face);
            Box(x,y,w,2,edge);
            Text(x,y-1,w,32,glyph,17,active?Ivory:Muted,true,Centre);
        }

        void MouseGlyph(float x,float y,bool active=true)
        {
            var edge=active?new Color32(228,220,192,220):new Color32(92,99,94,170);
            Box(x+2,y+3,31,40,Opacity(Color.black,.48f));
            Box(x,y,31,37,new Color32(18,28,28,205));
            Box(x,y,15,18,active?new Color32(226,198,116,230):new Color32(83,89,82,160));
            Box(x+14,y+3,2,30,edge);
            Box(x+13,y+6,5,8,edge);
            Box(x,y,31,2,edge);
        }

        void DrawInputIcons()
        {
            if(batch==null)return;
            float x=1488,y=1002;
            bool active=!batchSuspended;
            if(batchSuspended)
            {
                InputKey(x,y,58,"↵",true);x+=66;
                InputKey(x,y,58,"←",true);x+=66;
            }
            else if(batch.Scored)
            {
                InputKey(x,y,58,"↵",true);x+=66;
                InputKey(x,y,42,"R",true);x+=50;
            }
            else switch(batch.Phase)
            {
                case Stage.Inspect:
                    MouseGlyph(x,y-3);x+=42;InputKey(x,y,42,"A");x+=50;InputKey(x,y,42,"D");x+=50;
                    InputKey(x,y,62,"␣");x+=70;break;
                case Stage.Zero:
                case Stage.Collect when batch.Repair:
                    InputKey(x,y,48,"↕");x+=56;InputKey(x,y,42,"A");x+=50;InputKey(x,y,42,"D");x+=50;break;
                case Stage.Powder:
                case Stage.Pour:
                case Stage.Wrap:
                    MouseGlyph(x,y-3);x+=42;InputKey(x,y,62,"␣");x+=70;break;
                case Stage.Stir:
                    MouseGlyph(x,y-3);x+=42;InputKey(x,y,48,"↻");x+=56;InputKey(x,y,42,"A");x+=50;InputKey(x,y,42,"D");x+=50;break;
                case Stage.SwitchOn:
                case Stage.Warm:
                case Stage.Crack:
                    InputKey(x,y,62,"␣");x+=70;break;
                case Stage.Collect:
                    MouseGlyph(x,y-3);x+=42;InputKey(x,y,48,"⌁");x+=56;
                    for(int i=0;i<MixingSession.RequiredPickups;i++)
                    {
                        Color dot=i<batch.Picked?Gold:Opacity(Ivory,.35f);
                        Box(x+i*15,y+12,9,9,dot);
                    }
                    x+=62;break;
            }
            if(batch.Warning>0 || batch.Repair)
            {
                Box(x+4,y+4,26,26,Gold);
                Text(x+4,y+1,26,31,"!",18,Ink,true,Centre);
                x+=40;
            }
            InputKey(1810,y,64,"Esc",active);
        }

        void DrawBatch()
        {
            float before=scale;
            var saved=GUI.matrix;
            try
            {
                scale=TableScale;
                Box(0,0,Screen.width/scale,Screen.height/scale,Color.black);
                GUI.matrix=Matrix4x4.Translate(new Vector3((Screen.width-1920*scale)*.5f,(Screen.height-1080*scale)*.5f,0));
                GUI.color=Color.white;
                GUI.DrawTexture(Pixels(new Rect(0,0,1920,1080)),tableImage);
                if(batch.Phase>=Stage.Wrap)
                {
                    var prior=GUI.matrix;
                    Vector3 pin=new Vector3(1600*scale,704*scale,0);
                    GUI.matrix=prior*Matrix4x4.Translate(pin)*Matrix4x4.Rotate(Quaternion.Euler(0,0,-9))*Matrix4x4.Translate(-pin);
                    Box(1426,637,355,142,Opacity(Color.black,.48f));
                    Box(1422,630,355,142,new Color32(239,224,190,255));
                    Text(1441,639,310,37,"ПАРТИЯ  № "+batch.Number.ToString("000"),22,Ink,true);
                    style.font=script;
                    style.normal.textColor=new Color32(34,53,70,255);
                    style.fontSize=Mathf.RoundToInt(50*scale);
                    style.alignment=Centre;
                    GUI.color=Color.white;
                    GUI.Label(Pixels(new Rect(1428,667,342,80)),
                        "Чистота  "+new MixingSample(batch.Number,batch.Quality).Purity,style);
                    Box(1434,757,330*batch.Closure,6,new Color32(113,44,21,255));
                    GUI.matrix=prior;
                }
                if(batchSuspended)Box(0,0,1920,1080,Opacity(Color.black,.54f));
                else TableGauge();
                string line=TableSubtitle();
                if(line!=null)Strong(40,828,1840,53,line,31,Ivory,Centre);
                DrawInputIcons();
            }
            finally { scale=before; GUI.matrix=saved; }
        }
    }
}
