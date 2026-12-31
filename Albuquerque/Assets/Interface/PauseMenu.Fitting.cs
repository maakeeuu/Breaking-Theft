using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        static readonly string[] outfitCategories={"Верх","Брюки","Обувь","Головной убор","Жилет"};
        static readonly string[] setNames={"Комплект 1","Комплект 2","Комплект 3"};
        const int FittingSlot=Wardrobe.Count;
        enum FittingAction { Browse, Purchase, Replace }
        FittingAction fittingAction;
        bool atWardrobe,atHome,dragOutfit,detailOutfit;
        float dragDegrees;
        internal bool FittingOpen {get;private set;}
        internal int FittingChoice {get;private set;}
        internal bool FittingPending=>fittingAction==FittingAction.Purchase;
        int fittingRow,setRow,fitFrame=-1;
        string fittingNote;
        float noteEnd;
        CursorLockMode fitLock;
        bool fitCursor;
        Vector2 fitMouse;
        int Cost=>cast.ClosetNow.Quote(cast.IsJesse,FittingChoice);
        bool Dressing=>FittingOpen || fitFrame==Time.frameCount;

        void NoteFit(string text)
        {
            fittingNote=text;
            noteEnd=Time.unscaledTime+2.6f;
        }

        bool CanTryOn()=>walker && cast && !Paused && !CabinActive && !SleepBusy && !FilmPlaying &&
            !MissionFailed && !walker.NpcSandbox && !OnJob && !SchoolActive && !BloodActive &&
            !HasCase && !AppearanceChoosing && !Choosing && !Phone.Visible && Phone.Comms.State==Mobile.Line.Idle &&
            !DevelopmentTeleportOpen && walker.MayOpenAppearanceMenu;

        void StartFitting(FittingSpot room)
        {
            if(!walker.BeginFitting(room)){cues.Back();return;}
            fitLock=Cursor.lockState;fitCursor=Cursor.visible;
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            atHome=room.Home;atWardrobe=false;
            FittingChoice=cast.ClosetNow.wearing;
            FittingOpen=true;fittingAction=FittingAction.Browse;
            setRow=fittingRow=0;
            detailOutfit=dragOutfit=false;dragDegrees=noteEnd=0;
            fitMouse=Vector2.negativeInfinity;
            cues.Open();
        }

        void EndFitting(bool restoreView=true)
        {
            if(!FittingOpen)return;
            FittingOpen=false;fitFrame=Time.frameCount;
            if(cast)cast.ApplyOutfit(cast.ClosetNow.wearing);
            if(walker)walker.EndFitting(restoreView);
            Cursor.lockState=fitLock;Cursor.visible=fitCursor;
            dragOutfit=false;
        }

        void StepClothes(int step)
        {
            noteEnd=0;
            if(fittingRow==FittingSlot)
            {
                setRow=(setRow+Wardrobe.Slots+step)%Wardrobe.Slots;
                cues.Tick();return;
            }
            int count=Wardrobe.List(cast.IsJesse,fittingRow).Length;
            int item=Wardrobe.Item(FittingChoice,fittingRow);
            int next=item;
            do next=(next+count+step)%count;
            while(next!=item && atHome && !cast.ClosetNow.Has(fittingRow,next));
            if(next==item){NoteFit("Другие вещи продаются в Canyon Outfitters");cues.Back();return;}
            FittingChoice=Wardrobe.Change(FittingChoice,fittingRow,next);
            cast.ApplyOutfit(FittingChoice);cues.Tick();
        }

        void StoreSet()
        {
            var closet=cast.ClosetNow;
            if(Cost>0){NoteFit("Сначала оплатите выбранные вещи");cues.Back();return;}
            if(closet.sets[setRow]>=0 && closet.sets[setRow]!=FittingChoice && fittingAction!=FittingAction.Replace)
            {fittingAction=FittingAction.Replace;noteEnd=0;cues.Tick();return;}
            closet.sets[setRow]=FittingChoice;
            fittingAction=FittingAction.Browse;
            NoteFit(setNames[setRow]+" сохранён");cues.Accept();
        }

        void SubmitOutfit()
        {
            if(fittingAction==FittingAction.Replace){StoreSet();return;}
            var closet=cast.ClosetNow;
            if(fittingRow==FittingSlot)
            {
                if(closet.sets[setRow]<0){StoreSet();return;}
                FittingChoice=closet.sets[setRow];cast.ApplyOutfit(FittingChoice);
            }
            int price=Cost;
            if(price>Ledger.For(cast.IsJesse).Cash)
            {
                NoteFit("Не хватает $"+(price-Ledger.For(cast.IsJesse).Cash));
                cues.Back();return;
            }
            if(price>0 && fittingAction!=FittingAction.Purchase)
            {fittingAction=FittingAction.Purchase;noteEnd=0;cues.Tick();return;}
            fittingAction=FittingAction.Browse;
            if(!closet.Confirm(cast.IsJesse,FittingChoice,Ledger,!atHome))
            {NoteFit("Покупка не прошла");cues.Back();return;}
            NoteFit(price>0?"Оплачено $"+price+"   ·   Вещи в гардеробе":"Комплект надет");
            cues.Accept();
        }

        const float FitWidth=487,FitHeight=59;
        float FitTop=>Mathf.Max(80,(sh-659)*.432f);
        Rect FitRow(int row)=>new(63,FitTop+103+FitHeight*row,FitWidth,FitHeight-2);
        Rect FitApply=>new(63,FitTop+103+6*FitHeight+54,FitWidth,57);
        Rect FitRecord=>new(63,FitApply.yMax+2,FitWidth,47);
        Rect FitExit=>new(63,FitApply.yMax+52,FitWidth,47);

        bool FittingInput(KeyCode injected)
        {
            atWardrobe=false;
            bool Key(KeyCode k)=>Probe.Active?injected==k:Hit(k);
            if(!FittingOpen)
            {
                if(!walker || !walker.LocateFitting(out var room))return false;
                if(!CanTryOn())
                {
                    if(Probe.Active && injected==KeyCode.F)Debug.Log($"ABQ FIT unavailable job={OnJob} school={SchoolActive} blood={BloodActive} choosing={Choosing} phone={Phone.Comms.State} safe={walker.MayOpenAppearanceMenu}");
                    return false;
                }
                atWardrobe=true;atHome=room.Home;
                if(!Key(KeyCode.F))return false;
                StartFitting(room);return true;
            }
            if(Key(KeyCode.Escape) || Key(KeyCode.Backspace) || !Probe.Active && Input.GetMouseButtonDown(1))
            {
                if(fittingAction!=FittingAction.Browse){fittingAction=FittingAction.Browse;cues.Back();}
                else {EndFitting();cues.Close();}
                return true;
            }
            Measure();
            Vector2 p=new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y)/scale;
            bool click=!Probe.Active && Input.GetMouseButtonDown(0);
            bool hover=!Probe.Active && (p-fitMouse).sqrMagnitude>.16f && float.IsFinite(fitMouse.x);
            fitMouse=p;
            if(click && FitExit.Contains(p))
            {
                if(fittingAction!=FittingAction.Browse){fittingAction=FittingAction.Browse;cues.Back();}
                else {EndFitting();cues.Close();}
                return true;
            }
            if(fittingAction==FittingAction.Browse)
            {
                if(Key(KeyCode.Z)||!Probe.Active && Input.GetMouseButtonDown(2))
                {
                    if(fittingRow==FittingSlot)fittingRow=Wardrobe.Tops;
                    detailOutfit=!detailOutfit;cues.Tick();
                }
                int row=fittingRow;
                if(Key(KeyCode.UpArrow)||Key(KeyCode.W))row=(row+FittingSlot)%(FittingSlot+1);
                if(Key(KeyCode.DownArrow)||Key(KeyCode.S))row=(row+1)%(FittingSlot+1);
                int step=0;
                if(Key(KeyCode.LeftArrow)||Key(KeyCode.A))step=-1;
                if(Key(KeyCode.RightArrow)||Key(KeyCode.D))step=1;
                if(!Probe.Active && Input.mouseScrollDelta.y!=0)step=Input.mouseScrollDelta.y<0?1:-1;
                if(click)dragOutfit=p.x>FitApply.xMax;
                if(!Input.GetMouseButton(0))dragOutfit=false;
                if(dragOutfit && !click)dragDegrees=Mathf.Clamp(-Input.GetAxisRaw("Mouse X")*2.7f,-48,48);
                if((hover || click) && !dragOutfit)
                    for(int i=0;i<=FittingSlot;i++)if(FitRow(i).Contains(p))
                    {
                        row=i;
                        if(click)step=p.x<FitRow(i).x+181?-1:1;
                        break;
                    }
                if(row!=fittingRow){fittingRow=row;noteEnd=0;cues.Tick();}
                if(step!=0)StepClothes(step);
                if(Key(KeyCode.R) || click && FitRecord.Contains(p))
                {
                    if(fittingRow!=FittingSlot){fittingRow=FittingSlot;cues.Tick();}
                    else StoreSet();
                    return true;
                }
            }
            if(Key(KeyCode.Return)||Key(KeyCode.KeypadEnter)||click && FitApply.Contains(p))
                SubmitOutfit();
            return true;
        }

        internal void FittingPose()
        {
            float spin=0;
            if(!Probe.Active)
            {
                if(Input.GetKey(KeyCode.Q))spin=97;
                if(Input.GetKey(KeyCode.E))spin=-97;
            }
            walker.PoseFitting(spin,detailOutfit?fittingRow:-1,dragDegrees);
            dragDegrees=0;
        }

        void DrawFitting()
        {
            var owner=cast.ClosetNow;
            int cash=Ledger.For(cast.IsJesse).Cash;
            int price=Cost;
            bool modal=fittingAction!=FittingAction.Browse;
            var header=new Rect(63,FitTop,FitWidth,99);
            Box(header,Black);
            Text(81,FitTop+7,FitWidth-34,44,atHome?"Гардероб":"Canyon Outfitters",34,Ivory,true);
            Text(82,FitTop+51,268,35,cast.IsJesse?"Джесси":"Уолтер",21,Muted);
            Text(82,FitTop+51,FitWidth-40,35,"$"+cash,22,Lime,true,Right);
            for(int i=0;i<=FittingSlot;i++)
            {
                var rect=FitRow(i);
                bool highlight=fittingRow==i && !modal;
                Color ink=highlight?Ink:Ivory;
                Box(rect,highlight?Ivory:Black);
                bool sets=i==FittingSlot;
                string group=sets?"Комплекты":i==Wardrobe.Extra && cast.IsJesse?"Очки":outfitCategories[i];
                Text(rect.x+18,rect.y,159,rect.height,group,19,highlight?Ink:Muted);
                string name;
                if(sets)name=setNames[setRow]+(owner.sets[setRow]<0?"   ·   пусто":"");
                else
                {
                    int item=Wardrobe.Item(FittingChoice,i);
                    var entry=Wardrobe.List(cast.IsJesse,i)[item];
                    name=entry.Name;
                    if(!owner.Has(i,item))name+="   $"+entry.Price;
                }
                Text(rect.x+189,rect.y,rect.width-222,rect.height,name,19,ink,true,Centre);
                if(highlight)
                {
                    Text(rect.x+166,rect.y,25,rect.height,"‹",30,ink,true,Centre);
                    Text(rect.xMax-34,rect.y,25,rect.height,"›",30,ink,true,Centre);
                }
            }
            var apply=FitApply;
            Box(apply.x,apply.y-52,apply.width,48,Black);
            string hint=modal?
                fittingAction==FittingAction.Replace?"Заменить сохранённый комплект?":"Списать $"+price+" наличными?":
                Time.unscaledTime<noteEnd?fittingNote:detailOutfit && fittingRow!=FittingSlot?
                "A/D  Выбор      Q/E  Поворот      Z  Дальше":
                "A/D  Выбор      Q/E  Поворот      Z  Ближе";
            Text(apply.x+17,apply.y-52,apply.width-32,48,hint,20,price>cash?Gold:Ivory);
            string submit=modal?"Подтвердить":fittingRow==FittingSlot?
                (owner.sets[setRow]<0?"Сохранить комплект":"Надеть комплект"):
                price>0?"Купить за $"+price:"Надеть";
            void Button(Rect r,string hotkey,string label,bool active)
            {
                bool over=r.Contains(fitMouse) && !Probe.Active;
                Box(r,over?Ivory:active?Lime:Black);
                Color color=over || active?Ink:Ivory;
                Text(r.x+18,r.y,91,r.height,hotkey,19,color,true);
                Text(r.x+115,r.y,r.width-133,r.height,label,21,color,true,Right);
            }
            Button(apply,"Enter",submit,true);
            if(!modal)Button(FitRecord,"R",fittingRow==FittingSlot?"Записать в этот слот":"Мои комплекты",false);
            Button(FitExit,"Esc",modal?"Отмена":"Закончить примерку",false);
        }
    }
}
