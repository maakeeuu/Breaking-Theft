using UnityEngine;
using Stage = ABQ.MixingSession.Stage;

namespace ABQ
{
    // One static Blender plate and a pose atlas. Only the live table owns a render target.
    internal static class MixingTable
    {
        internal static Material Create()
        {
            var shader=Resources.Load<Shader>("NM/Mixing");
            var plate=Resources.Load<Texture2D>("NM/MixingTable");
            var glass=Resources.Load<Texture2D>("NM/MixingProps");
            var tray=Resources.Load<Texture2D>("NM/FreezingTray");
            var hammer=Resources.Load<Texture2D>("NM/Mallet");
            var chips=Resources.Load<Texture2D>("NM/Shards");
            var pouch=Resources.Load<Texture2D>("NM/SamplePouch");
            if(!shader || !shader.isSupported || !plate || !glass || !tray || !hammer || !chips || !pouch)return null;
            var result=new Material(shader) { mainTexture=plate };
            result.SetTexture("_Props",glass);
            result.SetTexture("_Tray",tray);
            result.SetTexture("_Mallet",hammer);
            result.SetTexture("_Shards",chips);
            result.SetTexture("_Pouch",pouch);
            return result;
        }

        internal static void Draw(Material mat,RenderTexture output,MixingSession s)
        {
            var pose=s.Prop(s.Bottle);
            mat.SetVector("_Pose",new Vector4(pose.x,pose.y,s.Lift,Mathf.Round(7*s.Tilt)));
            mat.SetVector("_Flow",new Vector4(s.Powder,s.Liquid,s.Blend,s.Heat));
            mat.SetVector("_TimeMix",new Vector4(s.Elapsed,(int)s.Phase,s.Stream,s.Rested));
            float decay=s.Phase==Stage.SwitchOn ? 1-Mathf.Exp(-3*s.Age) : s.Phase>Stage.SwitchOn ? 1 : 0;
            mat.SetVector("_Spoon",new Vector4(s.Tip.x,s.Tip.y,s.Swirl+s.Spin*decay/3,s.Spin*(1-decay)));
            // Preview the final shade during the settling animation, while the result is still hidden.
            float clarity=Mathf.InverseLerp(MixingSession.Floor,MixingSession.Ceiling,s.PreviewQuality);
            mat.SetVector("_Finish",new Vector4(clarity,s.Age,s.Closure,s.Number%4));
            if(s.Phase>=Stage.Freeze)
            {
                var sheet=s.Sheet;
                mat.SetVectorArray("_Marks",sheet.Marks);
                mat.SetVector("_Frost",new Vector4(s.Frozen,sheet.Count,sheet.Complete?1:0,s.Elapsed-sheet.LastStrike));
                mat.SetVector("_Hammer",new Vector4(sheet.Hammer.x,sheet.Hammer.y,sheet.NextSpot.x,sheet.NextSpot.y));
            }
            var previous=RenderTexture.active;
            try { Graphics.Blit(mat.mainTexture,output,mat); }
            finally { RenderTexture.active=previous; }
        }
    }

    public sealed partial class PauseMenu
    {
        MixingSession batch;
        MixingAudio mixingAudio;
        Material mixingMaterial;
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
            if(!mixingMaterial)mixingMaterial=MixingTable.Create();
            if(!mixingMaterial)
            {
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
            MixingTable.Draw(mixingMaterial,tableImage,batch);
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
                Pointer=new Vector2(960,540)+new Vector2(raw.x-Screen.width*.5f,Screen.height*.5f-raw.y)/TableScale,
                Press=Input.GetMouseButtonDown(0), Held=Input.GetMouseButton(0),
                Assist=Input.GetKey(KeyCode.Space), AssistPressed=Hit(KeyCode.Space),
                Turn=(Input.GetKey(KeyCode.D)||Input.GetKey(KeyCode.RightArrow)?1:0)
                    -(Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.LeftArrow)?1:0)
            };
            var cue=batch.Step(Time.unscaledDeltaTime,input);
            switch(cue)
            {
                case MixingSession.Cue.Glass: mixingAudio.Glass();break;
                case MixingSession.Cue.Switch: mixingAudio.Click();break;
                case MixingSession.Cue.Strike: mixingAudio.Strike(batch.Sheet.Count);break;
                case MixingSession.Cue.Seal:
                    Wheel.RecordSample(batch.Number,batch.Quality);
                    mixingAudio.Quiet();mixingAudio.Seal();break;
            }
            switch(batch.Phase)
            {
                case Stage.Powder:
                case Stage.Pour: mixingAudio.Run(batch.Bottle?2:1,batch.Stream);break;
                case Stage.Stir: mixingAudio.Run(3,Mathf.Abs(batch.Spin)/6);break;
                case Stage.Warm: mixingAudio.Run(4,batch.Bubbling?1:batch.Heat*.55f);break;
                case Stage.Rest: mixingAudio.Run(4,1-batch.Rested);break;
                case Stage.Freeze: mixingAudio.Run(5,1-batch.Frozen*.54f);break;
                default: mixingAudio.Run(0,0);break;
            }
            MixingTable.Draw(mixingMaterial,tableImage,batch);
        }

        string TableTip()
        {
            if(batchSuspended)return "Enter   Продолжить                       Backspace   Выйти без образца";
            if(batch.Phase<=Stage.Pour)
            {
                if(batch.Returning)return "";
                if(batch.Gripped)return batch.Enough?"Отпусти!":batch.Stream>0?"На звон стекла отпусти кнопку":"Поднеси к центру";
                if(batch.Amount>0)return "Ещё немного. Возьми ёмкость снова";
                return batch.Bottle ? "Зажми ЛКМ на бутылке справа и поднеси к центру" :
                    "Зажми ЛКМ на стакане слева и поднеси к центру";
            }
            return batch.Phase switch {
                Stage.Stir => batch.Warning>0 ? "Ровнее. Держи круг между центром и краем" :
                    "Зажми ЛКМ в чаше и плавно води мышью по кругу",
                Stage.SwitchOn => "Нажми на выключатель справа внизу",
                Stage.Warm => batch.Bubbling ? "Выключай!" : batch.Warning>0 ? "Ещё рано" : "Выключи плитку, как появятся крупные пузыри",
                Stage.Rest => "Подожди, пока смесь осядет",
                Stage.Freeze => "Дождись, пока пласт полностью застынет",
                Stage.Crack => batch.Sheet.Complete?"":batch.Warning>0?"Ударь по целому участку":"Разбей пласт молотком   /   ЛКМ по целым участкам",
                Stage.Wrap => batch.Closure>0 ? "Удерживай, пока пакет не закроется" : "Зажми ЛКМ над лотком, чтобы собрать осколки",
                _ => "Enter   Закончить                       R   Новая партия"
            };
        }

        string TableSubtitle()
        {
            if(batchSuspended)return "Работа приостановлена";
            if(batch.Phase<=Stage.Pour && batch.Enough || batch.Phase==Stage.Warm && batch.Bubbling)return null;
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
                string line=TableSubtitle();
                if(line!=null)Strong(40,863,1840,62,line,32,Ivory,Centre);
                bool urgent=batch.Phase<=Stage.Pour && batch.Enough || batch.Phase==Stage.Warm && batch.Bubbling;
                Strong(180,933,1560,65,TableTip(),urgent?39:28,urgent?Gold:Ivory,Centre);
                if(!batch.Scored && !batchSuspended)
                {
                    string alt=batch.Phase==Stage.Stir?"A / D   Крутить с перерывами":batch.Phase is Stage.Rest or Stage.Freeze?"":
                        batch.Phase==Stage.Crack?"Пробел   Удар":
                        batch.Phase is Stage.SwitchOn or Stage.Warm?"Пробел   Выключатель":"Пробел   Удерживать";
                    Strong(550,1004,820,38,alt+"       Esc   Пауза",19,Muted,Centre);
                }
            }
            finally { scale=before; GUI.matrix=saved; }
        }
    }
}
