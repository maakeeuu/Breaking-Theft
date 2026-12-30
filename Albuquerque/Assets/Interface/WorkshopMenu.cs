using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        bool workshopOpen;
        int workshopTab,workshopFocus;
        Car workshopVehicle;
        Ducati848Vehicle workshopBike;

        Ducati848Vehicle FindWorkshopBike()
        {
            if(!walker||!walker.Ducati)return null;
            var bike=walker.Ducati;
            if(workshopOpen)return workshopBike==bike&&bike.CanService?bike:null;
            if(walker.DucatiOccupied)return walker.DucatiRiding&&bike.CanService?bike:null;
            if(car!=null&&car.Occupied)return null;
            if(!bike.CanService)return null;
            float distance=Vector3.Distance(bike.transform.position,player.position);
            var nearby=walker.NearbyVehicle(5f);
            return distance<=5f&&(nearby==null||!nearby.CanService||distance<Vector3.Distance(nearby.Position,player.position))?bike:null;
        }
        Ducati848Vehicle WorkshopBikeTarget=>FindWorkshopBike();

        string workshopRepairNote;
        static readonly (ServicePart part,string label)[] TuneRows=
        {
            (ServicePart.Engine,"Двигатель"),
            (ServicePart.Tires,"Тормоза"),
            (ServicePart.Body,"Жёсткость подвески"),
            (ServicePart.Handling,"Управляемость")
        };

        static int TuneLevel(Car vehicle,ServicePart part)=>part switch
        {
            ServicePart.Engine=>vehicle.EngineLevel,
            ServicePart.Tires=>vehicle.BrakeLevel,
            ServicePart.Body=>vehicle.SuspensionLevel,
            ServicePart.Handling=>vehicle.HandlingLevel,
            _=>0
        };

        Car WorkshopTarget=>workshopVehicle!=null && workshopVehicle.CanService?workshopVehicle:null;

        void OpenWorkshop()
        {
            // On foot, Walk.Car is the hero's default vehicle regardless of distance.
            var bike=FindWorkshopBike();
            var active=car;
            bool occupied=walker.DucatiOccupied || active!=null && active.Occupied;
            var target=bike || walker.DucatiOccupied ? null : occupied ? active : walker?.NearbyVehicle(5f);
            if(!bike && (target==null || !target.CanService))
            {
                StoryNotice(occupied?"Полностью остановите машину":"Подойдите к стоящей машине на расстояние до 5 м");
                return;
            }
            workshopVehicle=target;workshopBike=bike;workshopRepairNote=null;
            workshopTab=0;workshopFocus=0;workshopOpen=true;
            SetPaused(true);
        }

        void CloseWorkshop()
        {
            workshopOpen=false;workshopVehicle=null;workshopBike=null;
            if(Paused)SetPaused(false);
        }

        void UpdateWorkshopInput()
        {
            if(Hit(KeyCode.F1)){CloseWorkshop();return;}
            int tabMove=Hit(KeyCode.Q)||Hit(KeyCode.LeftArrow)?-1:Hit(KeyCode.E)||Hit(KeyCode.RightArrow)?1:0;
            if(tabMove!=0){workshopTab=(workshopTab+tabMove+2)%2;workshopFocus=0;cues.Tick();return;}
            int move=Hit(KeyCode.W)||Hit(KeyCode.UpArrow)?-1:Hit(KeyCode.S)||Hit(KeyCode.DownArrow)?1:0;
            int horizontal=Hit(KeyCode.A)?-1:Hit(KeyCode.D)?1:0;
            if(move!=0)
            {
                int count=workshopTab==0?1:WorkshopBikeTarget?4:TuneRows.Length;
                workshopFocus=(workshopFocus+move+count)%count;cues.Tick();return;
            }
            bool apply=Hit(KeyCode.Return)||Hit(KeyCode.KeypadEnter)||Hit(KeyCode.Space);
            if(!apply && (workshopTab==0 || horizontal==0))return;
            var bike=WorkshopBikeTarget;
            if(bike)
            {
                if(workshopTab==1 && TuneBikeRow(bike,horizontal==0?1:horizontal,apply))cues.Accept();
                return;
            }
            var vehicle=WorkshopTarget;if(vehicle==null)return;
            if(workshopTab==0)
            {
                if(!vehicle.NeedsRepair(ServicePart.All))return;
                bool overturned=vehicle.OnSide;
                if(!vehicle.Repair(ServicePart.All))
                {
                    workshopRepairNote=overturned?"Недостаточно места, чтобы поставить машину на колёса":"Ремонт недоступен";
                    return;
                }
                workshopRepairNote=overturned?"Машина отремонтирована и снова на колёсах":"Ремонт завершён";
                cues.Accept();
                return;
            }
            var part=TuneRows[workshopFocus].part;
            int level=TuneLevel(vehicle,part);
            if(vehicle.Tune(part,level+(horizontal==0?1:horizontal)))cues.Accept();
        }

        // The automated player may exercise the same F1 menu/row route without hardware keys.
        internal bool OpenDucatiWorkshopForProbe()
        {
            if(!Probe.Active||Paused||workshopOpen)return false;
            OpenWorkshop();
            if(workshopOpen&&WorkshopBikeTarget){workshopTab=1;workshopFocus=3;return true;}
            if(workshopOpen)CloseWorkshop();return false;
        }
        internal bool ToggleDucatiTurboForProbe()
        {
            var bike=WorkshopBikeTarget;
            return Probe.Active&&workshopOpen&&bike&&workshopTab==1&&workshopFocus==3&&TuneBikeRow(bike,1,true);
        }
        internal void CloseDucatiWorkshopForProbe(){if(Probe.Active&&workshopOpen)CloseWorkshop();}

        bool TuneBikeRow(Ducati848Vehicle bike,int direction,bool submit)
        {
            if(workshopFocus==3)return bike.SetTurboInstalled(submit?!bike.TurboInstalled:direction>0);
            int current=workshopFocus==0?bike.EngineLevel:workshopFocus==1?bike.BrakeLevel:bike.SuspensionLevel;
            return bike.Tune(workshopFocus==0?ServicePart.Engine:workshopFocus==1?ServicePart.Tires:ServicePart.Body,
                Mathf.Clamp(current+direction,0,3));
        }

        void DrawWorkshop()
        {
            Measure();
            Box(0,0,sw,sh,new Color(.016f,.047f,.039f,.84f));
            Box(new Rect(0,0,sw,sh),new Color(.01f,.08f,.055f,.38f),shade);
            float x=left,y=top+35,w=span*.66f,r=x+w+22,rw=span-w-22;
            Box(x,y,span,86,Black);Box(x,y,6,86,Lime);
            Text(x+26,y+6,w-30,43,"SERVICE BAY",35,Ivory,true);
            var bike=WorkshopBikeTarget;
            var vehicle=WorkshopTarget;
            Text(x+28,y+48,w-32,26,bike?"Ducati 848":vehicle==null?"Машина недоступна":vehicle.DisplayName,18,Gold,true);
            Text(r,y+10,rw-20,31,"ЦЕНА ОПЕРАЦИИ",17,Muted);
            Text(r,y+35,rw-20,42,"0 $",31,Lime,true,TextAnchor.MiddleRight);

            float bodyY=y+108;
            Box(x,bodyY,w,78,Ivory);
            Box(x+2,bodyY+2,w-4,74,Ink);
            Text(x+21,bodyY+9,w*.5f,32,"РЕМОНТ",25,workshopTab==0?Lime:Muted,true);
            Text(x+w*.5f,bodyY+9,w*.5f-20,32,"ТЮНИНГ",25,workshopTab==1?Lime:Muted,true,TextAnchor.MiddleRight);
            Box(x+20,bodyY+63,w-40,2,workshopTab==0?Lime:Gold);

            float panelY=bodyY+98;
            Box(x,panelY,w,550,Black);Box(x,panelY,w,5,workshopTab==0?Lime:Gold);
            if(!bike&&vehicle==null)
            {
                Text(x+26,panelY+30,w-52,70,"Нужна остановленная машина",28,Ivory,true);
                Text(x+26,panelY+103,w-52,58,"Сядьте за руль или подойдите к припаркованной машине",20,Muted);
                return;
            }
            if(bike)
            {
                if(workshopTab==0)DrawBikeRepairPanel(x,panelY,w);
                else DrawBikeTunePanel(bike,x,panelY,w);
            }
            else if(workshopTab==0)DrawRepairPanel(vehicle,x,panelY,w);
            else DrawTunePanel(vehicle,x,panelY,w);

            Box(x,sh-105,span,62,Black);
            Text(x+21,sh-102,span-42,28,"W/S   Выбор     A/D   Уровень     Q/E   Вкладки",18,Ivory);
            Text(x+21,sh-76,span-42,27,"Enter   Применить     F1 / Esc   Выйти",18,Gold);
        }

        void DrawRepairPanel(Car vehicle,float x,float y,float w)
        {
            Text(x+25,y+18,w-50,36,"СОСТОЯНИЕ АВТОМОБИЛЯ",21,Ivory,true);
            string[] labels={"Двигатель","Кузов","Шины","Стёкла"};
            ServicePart[] parts={ServicePart.Engine,ServicePart.Body,ServicePart.Tires,ServicePart.Glass};
            for(int i=0;i<labels.Length;i++)
            {
                float py=y+72+i*58;float health=vehicle.ServiceHealth(parts[i]);
                Color c=health<.999f?Gold:Lime;
                Box(x+25,py,w-50,1,Rule);
                Text(x+25,py+7,w-170,34,labels[i],20,Ivory,i==workshopFocus);
                Text(x+w-140,py+7,115,34,Mathf.RoundToInt(health*100)+"%",20,c,true,TextAnchor.MiddleRight);
            }
            float by=y+325;bool needs=vehicle.NeedsRepair(ServicePart.All);
            Box(x+25,by,w-50,58,needs?Lime:Opacity(Ivory,.16f));
            string action=vehicle.OnSide?"ПОСТАВИТЬ НА КОЛЁСА И ПОЧИНИТЬ — 0 $":needs?"ПОЧИНИТЬ ВСЁ — 0 $":"АВТОМОБИЛЬ ИСПРАВЕН";
            Text(x+25,by,w-50,58,action,20,needs?Ink:Muted,true,TextAnchor.MiddleCenter);
            string hint=needs?"После ремонта станут доступны настройки тюнинга":"Тюнинг можно открыть во вкладке справа";
            Text(x+25,by+92,w-50,52,workshopRepairNote??hint,18,workshopRepairNote==null?Muted:needs?Gold:Lime);
        }

        const string HandlingHint="На дороге машина быстрее реагирует на поворот руля.";
        static float TuneRowTop(int row)=>72+row*68;
        static float TuneSummaryTop=>TuneRowTop(TuneRows.Length)+18;

        void DrawTunePanel(Car vehicle,float x,float y,float w)
        {
            bool blocked=vehicle.NeedsRepair(ServicePart.All);
            Text(x+25,y+18,w-50,36,"НАСТРОЙКА АВТОМОБИЛЯ",21,Ivory,true);
            for(int i=0;i<TuneRows.Length;i++)
            {
                var (part,label)=TuneRows[i];
                int level=TuneLevel(vehicle,part);
                string bonus=part switch
                {
                    ServicePart.Engine=>$"Разгон  +{Car.AccelerationPercent(level)}%",
                    ServicePart.Handling=>$"+{Car.HandlingPercent(level)}%",
                    _=>$"+{Car.TunePercent(level)}%"
                };
                float py=y+TuneRowTop(i);
                if(i==workshopFocus)Box(x+25,py,w-50,67,Opacity(blocked?Muted:Lime,.1f));
                Box(x+25,py,w-50,1,Rule);
                Text(x+25,py+5,w-420,35,label,21,blocked?Muted:Ivory,i==workshopFocus);
                Text(x+w-375,py+5,210,35,bonus,21,blocked?Muted:Gold,true,TextAnchor.MiddleRight);
                Text(x+w-160,py+5,135,35,level+" / 3",22,blocked?Muted:(i==workshopFocus?Lime:Ivory),true,TextAnchor.MiddleRight);
                for(int n=0;n<3;n++)Box(x+25+n*30,py+46,22,6,n<level?(blocked?Muted:Gold):Rule);
            }
            float summaryY=y+TuneSummaryTop;
            float split=.40f*w;
            string stock=$"С завода   {Car.SpeedLimit(vehicle.IsJesse,0)*3.6f:0} км/ч";
            string limit=$"Макс. скорость   {vehicle.MaximumSpeed*3.6f:0} км/ч   +{Car.SpeedPercent(vehicle.EngineLevel)}%";
            Box(x+25,summaryY,w-50,66,Opacity(blocked?Ivory:Lime,.12f));
            Text(x+40,summaryY,split-50,66,stock,19,Muted);
            Text(x+split,summaryY,w-split-40,66,limit,20,blocked?Muted:Lime,true,TextAnchor.MiddleRight);
            if(blocked)
            {
                Box(x+25,summaryY+85,w-50,66,Opacity(Gold,.16f));
                Text(x+40,summaryY+85,w-80,66,"Сначала выполните ремонт",22,Gold,true,TextAnchor.MiddleCenter);
            }
            else if(TuneRows[workshopFocus].part==ServicePart.Handling)
                Text(x+25,summaryY+85,w-50,52,HandlingHint,19,Muted);
        }

        void DrawBikeRepairPanel(float x,float y,float w)
        {
            Text(x+25,y+18,w-50,36,"Состояние Ducati",21,Ivory,true);
            Text(x+25,y+74,w-50,54,"Мотоцикл исправен",24,Lime,true);
            Text(x+25,y+140,w-50,50,"Поступность тюнинга: Q / E",18,Muted);
        }

        void DrawBikeTunePanel(Ducati848Vehicle bike,float x,float y,float w)
        {
            Text(x+25,y+18,w-50,36,"Тюнинг Ducati 848",21,Ivory,true);
            string[] labels={"Двигатель","Тормоза","Подвеска","Турбокомпрессор"};
            int[] levels={bike.EngineLevel,bike.BrakeLevel,bike.SuspensionLevel,bike.TurboInstalled?1:0};
            for(int i=0;i<4;i++)
            {
                float py=y+72+i*68;
                Box(x+25,py,w-50,1,Rule);
                Text(x+25,py+5,w-190,35,labels[i],21,Ivory,i==workshopFocus);
                string value=i==3?(bike.TurboInstalled?"Есть":"Нет"):levels[i]+" / 3";
                Text(x+w-160,py+5,135,35,value,22,i==workshopFocus?Lime:Ivory,true,TextAnchor.MiddleRight);
                int count=i==3?1:3;
                for(int n=0;n<count;n++)Box(x+25+n*30,py+46,i==3?82:22,6,n<levels[i]?Gold:Rule);
            }
            // Turbo remains a plain binary installed/not-installed choice.
            if(workshopFocus!=3)
            {
                Box(x+25,y+365,w-50,95,Opacity(Lime,.12f));
                string perk=workshopFocus==0?"+6% тяги / уровень":workshopFocus==1?"+8% к усилию тормозов / уровень":"Жёстче и плотнее подвеска";
                Text(x+40,y+375,w-80,70,perk,20,Gold,true,TextAnchor.MiddleCenter);
            }
        }

        static Color Ivo => new Color32(249,246,228,255);
    }
}
