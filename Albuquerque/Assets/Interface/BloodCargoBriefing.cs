using UnityEngine;
using Site=ABQ.BloodCargoProps;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        readonly struct PeteLine
        {
            internal readonly bool Jesse;
            internal readonly string Words;
            internal readonly float Duration;
            internal PeteLine(bool jesse,string words)
            {
                Jesse=jesse;
                Words=words;
                Duration=Mathf.Clamp(words.Length*.054f+1.00f,1.96f,4.75f);
            }
        }

        readonly PeteLine[] IncomingPete={
            new(false,"Джесси?.. Мужик, только не ори."),
            new(true,"Пит? Что с голосом?"),
            new(false,"Губу разбили. И рёбра, по ходу. Он всю коробку забрал."),
            new(true,"Какую ещё… Погоди. Ту, что я тебе оставил? Кто?"),
            new(false,"Здоровый такой. Сказал, от Туко."),
            new(true,"А кто, чёрт возьми, этот Туко?"),
            new(false,"Откуда я знаю? Я заикнулся, так он мне ещё раз врезал."),
            new(true,"Как он вообще на тебя вышел?"),
            new(false,"Я всего два пакета толкнул. А он уже знал, что там за товар."),
            new(false,"Говорит, слишком хорош. Туко велел передать, чтоб мы завязывали."),
            new(true,"Ладно. Куда он поехал?"),
            new(false,"Ему кто-то звонил. Я слышал, он сказал — на свалку."),
            new(false,"В Саут-Вэлли. Там и отдаст коробку этому Туко."),
            new(true,"Пит, лёд на губу. И запри дверь, понял? Я перезвоню.")
        };
        readonly PeteLine[] HomeQuiet={
            new(false,"Скажи, что ты не ездил туда."),
            new(true,"Коробка у меня, Пит. Всё на месте."),
            new(false,"А тот тип?"),
            new(true,"До сих пор, наверное, её охраняет."),
            new(false,"Чувак… Ты хоть представляешь, что будет, когда он заметит?"),
            new(true,"Вот и давай пока дома посидим. Как там губа?")
        };
        readonly PeteLine[] HomeSeen={
            new(false,"Джесси! Ты цел?"),
            new(true,"Ага. И коробку вернул."),
            new(false,"Он тебя видел?"),
            new(true,"Да. Слушай, не выходи пока из дома. Я серьёзно.")
        };
        readonly PeteLine[] HomeViolent={
            new(false,"Джесси? Что случилось?"),
            new(true,"Я забрал коробку. Пит… я его убил."),
            new(false,"Чего?.. Ты сейчас шутишь?"),
            new(true,"Нет. Я хотел только забрать своё."),
            new(false,"Господи, Джесси. Что мы теперь скажем Туко?"),
            new(true,"Ничего. И если тебе позвонят, трубку не бери.")
        };

        bool BloodPhone=>bloodPhase is BloodPhase.FirstCall or BloodPhase.FinalCall;
        bool BloodBanner=>bloodBannerTime>0;
        float bloodBannerTime,bloodCallTime;
        int bloodCallLine;
        bool bloodNoticed,bloodConnected;
        PeteLine[] PeteScript=>bloodPhase==BloodPhase.FirstCall?IncomingPete:
            bloodGuardKilled?HomeViolent:bloodNoticed?HomeSeen:HomeQuiet;

        void BeginBloodCall(bool final)
        {
            FreeHands();
            Phone.SyncOwner();
            if(Phone.Open)Phone.Toggle();
            if(Phone.Comms.State!=Mobile.Line.Idle)Phone.Comms.HangUp(true);
            bloodProps.HideTools();
            bloodPhase=final?BloodPhase.FinalCall:BloodPhase.FirstCall;
            if(final)PlaceRecovery();
            bloodConnected=false;
            bloodCallLine=0;
            bloodCallTime=bloodAbandon=bloodBannerTime=0;
            Phone.Comms.BeginPeteCall(!final);
            if(final)Phone.Toggle();
        }

        bool AdvanceBloodCall(float dt,KeyCode probeKey)
        {
            if(BloodKey(KeyCode.Escape,probeKey)){SetPaused(true);return true;}
            var mobile=Phone.Comms;
            bool final=bloodPhase==BloodPhase.FinalCall;
            if(!mobile.PeteCall)
            {
                // A device can be reset by an alarm or another phone event.
                // Resume the interrupted line instead of silently ending a chapter.
                if(mobile.State!=Mobile.Line.Idle)return false;
                mobile.BeginPeteCall(!final);
                bloodConnected=false;
                bloodCallTime=0;
            }
            bloodCallTime+=dt;
            if(mobile.State!=Mobile.Line.Talking)
            {
                if(bloodCallTime>2.1f || BloodKey(KeyCode.Return,probeKey) || BloodKey(KeyCode.KeypadEnter,probeKey))
                {
                    if(!Phone.Open)Phone.Toggle();
                    mobile.AnswerPete();
                    bloodCallTime=-.26f;
                }
                return true;
            }
            if(!Phone.Open)Phone.Toggle();
            if(!bloodConnected)
            {
                bloodConnected=true;
                bloodCallTime=-.26f;
            }
            var lines=PeteScript;
            bool skip=(bloodCallLine>0 || bloodCallTime>.45f) && BloodKey(KeyCode.Space,probeKey);
            if(!skip && bloodCallTime<lines[bloodCallLine].Duration)return true;
            if(!skip && ++bloodCallLine<lines.Length)
            {
                bloodCallTime=-.08f;
                return true;
            }
            Phone.Toggle(); // also closes the real call and records it in the calls page
            if(final)
            {
                bloodPride=Mathf.Clamp(bloodPride+(bloodGuardKilled?1:-1),-1,1);
                SetBloodStep(BloodPhase.Done,false);
                ClearMissionHistory();
                RequestAutosave();
                cues.Accept();
            }
            else SetBloodStep(BloodPhase.NeedBat);
            bloodBannerTime=4.2f;
            return true;
        }

        void DrawPete()
        {
            if(!bloodConnected || !Phone.Comms.PeteCall || Phone.Comms.State!=Mobile.Line.Talking)return;
            var speech=PeteScript[bloodCallLine];
            float a=Mathf.Clamp01(Mathf.Min(bloodCallTime/.11f,(speech.Duration-bloodCallTime)/.13f));
            float y=sh-116;
            if(a>0)
            {
                Strong(sw*.5f-210,y-54,420,32,speech.Jesse?"ДЖЕССИ":"ТОЩИЙ ПИТ",19,
                    Opacity(speech.Jesse?Gold:Lime,a),Centre);
                OutlinedLine(speech.Words,null,null,y,sw-738,a);
            }
            if(bloodCallLine==0 && bloodCallTime>.38f)
                Text(sw*.5f-165,sh-66,330,42,"Пробел    Пропустить",18,Opacity(Ivory,.72f),true,Centre);
        }

        Vector3 BloodDestination=>bloodPhase switch
        {
            BloodPhase.RingPending=>JesseHouseSite.Centre,
            BloodPhase.NeedBat=>Site.ShopStand,
            BloodPhase.Checkout=>Site.Till,
            BloodPhase.Yard=>Site.YardCover,
            BloodPhase.Observe=>Site.ProductPoint,
            BloodPhase.Dropped=>bloodDropped,
            BloodPhase.ReturnHome when !Near(Site.GarageBench,65) && Near(Camino.TrunkStand,180)=>Camino.TrunkStand,
            BloodPhase.InTrunk when !car.Occupied && Near(Site.GarageBench,65)=>RecoveryCar.TrunkStand,
            _=>Site.GarageBench
        };

        string BloodDestinationLabel=>bloodPhase switch
        {
            BloodPhase.RingPending=>"Дом Джесси   /   Выйти во двор",
            BloodPhase.NeedBat=>"Good Sport Dick   /   Бейсбольный отдел",
            BloodPhase.Checkout=>"Good Sport Dick   /   Касса",
            BloodPhase.NeedModify=>"Гараж Джесси   /   Верстак",
            BloodPhase.Yard=>"Свалка Саут-Вэлли   /   Укрытие",
            BloodPhase.Observe=>"Свалка Саут-Вэлли   /   Коробка",
            BloodPhase.Dropped=>"Забрать оставленную коробку",
            BloodPhase.ReturnHome when !Near(Site.GarageBench,65) && Near(Camino.TrunkStand,180)=>"El Camino   /   Погрузить коробку",
            BloodPhase.InTrunk when !car.Occupied && Near(Site.GarageBench,65)=>"Забрать коробку из машины",
            _=>"Гараж Джесси   /   Оставить коробку"
        };

        void GuideBlood()
        {
            // Preserve a custom waypoint from the completed leg as the
            // free-roam destination to return to when the chapter ends.
            if(jobRoute.HasValue && (navigationHasTarget || navigationNoPath) &&
                navigationRawTarget!=jobRoute.Value)
            {
                priorRoute=navigationRawTarget;
                ClearMapNavigation();
            }
            manualRoute=false;
            RouteTo(BloodActive?BloodDestination:null);
        }

        void DrawBloodBanner()
        {
            float a=Mathf.Clamp01(Mathf.Min((4.2f-bloodBannerTime)/.45f,bloodBannerTime/.45f));
            Strong(0,sh*.16f,sw,39,bloodPhase==BloodPhase.Done?"ЗАДАНИЕ ВЫПОЛНЕНО":"ГЛАВА  03",
                24,Opacity(Ivory,a),Centre);
            style.font=script;
            style.fontSize=Mathf.RoundToInt(70*scale);
            style.alignment=Centre;
            GUI.color=Color.white;
            style.normal.textColor=Opacity(Color.black,.82f*a);
            GUI.Label(Pixels(new Rect(3,sh*.16f+35,sw,92)),"Кровный товар",style);
            style.normal.textColor=Opacity(Gold,a);
            GUI.Label(Pixels(new Rect(0,sh*.16f+32,sw,92)),"Кровный товар",style);
        }

        internal bool DrawBloodObjective()
        {
            if(!HudVisible || !cast || !cast.IsJesse || !JesseUnlocked)return false;
            if(BloodBanner)DrawBloodBanner();
            if(!BloodActive || BloodPhone)return BloodBanner;
            if(bloodAbandon>0)
            {
                Objective("Оставить задание","задание",Coral);
                Box(sw*.5f-128,sh-55,256,5,Black);
                Box(sw*.5f-128,sh-55,256*Mathf.Clamp01(bloodAbandon/1.5f),5,Gold);
                return true;
            }
            switch(bloodPhase)
            {
                case BloodPhase.NeedBat:
                    if(SportsDoors.Inside(player.position))
                        Objective("Найдите биту в бейсбольном отделе.","биту");
                    else Objective("Доберитесь до Good Sport Dick.","Good Sport Dick");
                    if(Standing && AtRack)FieldHint("Чтобы взять биту с витрины,","F");
                    break;
                case BloodPhase.Checkout:
                    Objective("Оплатите биту на кассе у выхода.","кассе");
                    if(AtCounter)FieldHint("Чтобы купить биту за $25,","F");
                    else if(AtRack)FieldHint("Чтобы вернуть биту на витрину,","F");
                    break;
                case BloodPhase.NeedModify:
                    if(Near(Site.GarageBench,24))Objective("Подойдите к верстаку в гараже.","верстаку");
                    else Objective("Вернитесь в свой гараж.","гараж");
                    if(Standing && AtGarageBench)FieldHint("Чтобы подготовить биту,","F");
                    break;
                case BloodPhase.Yard:
                    if(!Near(Site.YardCover,95))Objective("Доберитесь до свалки Саут-Вэлли.","свалки Саут-Вэлли");
                    else if(!Standing && (car.Occupied || walker.DucatiOccupied))
                        Objective("Оставьте транспорт у въезда.","въезда");
                    else Objective("Осмотритесь из укрытия у кустов.","укрытия");
                    break;
                case BloodPhase.Observe:
                    Objective("Заберите коробку со стола.","коробку");
                    if(Standing && BesideCase)FieldHint("Чтобы забрать коробку,","F");
                    else if(bloodCombat.Alert && !bloodCombat.Dead)
                        FieldHint("ЛКМ   Удар       ПКМ   Блок\nУдерживайте TAB для выбора оружия.");
                    else if(!bloodCombat.Dead && Time.time<caseHelpUntil)
                        FieldHint("Ctrl   Тихий шаг        TAB   Оружие");
                    break;
                case BloodPhase.Dropped:
                    Objective("Заберите оставленную коробку.","коробку");
                    if(Standing && BesideDrop)FieldHint("Чтобы поднять коробку,","F");
                    break;
                case BloodPhase.ReturnHome:
                    if(AtGarageBench)FieldHint("Чтобы оставить коробку на верстаке,","F");
                    else if(CargoVehicle is Car target)TrunkHint(target,true);
                    else if(Time.time<caseHelpUntil)FieldHint("F   Поставить коробку на землю");
                    if(Near(Site.GarageBench,65))Objective("Оставьте коробку на верстаке в гараже.","верстаке");
                    else if(Near(Camino.TrunkStand,180))Objective("Погрузите коробку в El Camino.","El Camino");
                    else Objective("Верните коробку в гараж.","гараж");
                    break;
                case BloodPhase.InTrunk:
                    if(RecoveryCar.AtTrunk)TrunkHint(RecoveryCar,false);
                    if(!car.Occupied && Near(Site.GarageBench,65))Objective("Заберите коробку из машины.","коробку");
                    else Objective("Отвезите коробку домой.","домой");
                    break;
            }
            return true;
        }

        void TrunkHint(Car vehicle,bool loading)
        {
            if(vehicle.TrunkMoving)return;
            if(vehicle.TrunkOpen)
            {
                if(loading)FieldHint("Чтобы погрузить коробку,","F");
                else if(!Near(Site.GarageBench,65))
                    FieldHint(vehicle==Camino?"Чтобы поднять борт,":"Чтобы закрыть багажник,","E");
                else FieldHint("Чтобы забрать коробку,","F");
            }
            else FieldHint(vehicle==Camino?"Чтобы откинуть борт,":"Чтобы открыть багажник,","E");
        }
    }
}
