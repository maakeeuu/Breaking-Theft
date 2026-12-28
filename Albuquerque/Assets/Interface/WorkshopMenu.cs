using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        bool workshopOpen;
        int workshopTab,workshopFocus;
        Car workshopVehicle;
        string workshopRepairNote;

        Car WorkshopTarget=>workshopVehicle!=null && workshopVehicle.CanService?workshopVehicle:null;

        void OpenWorkshop()
        {
            // On foot, Walk.Car is the hero's default vehicle regardless of distance.
            var active=car;
            bool occupied=active!=null && active.Occupied;
            var target=occupied?active:walker?.NearbyVehicle(5f);
            if(target==null || !target.CanService)
            {
                StoryNotice(occupied?"Полностью остановите машину":"Подойдите к стоящей машине на расстояние до 5 м");
                return;
            }
            workshopVehicle=target;workshopRepairNote=null;
            workshopTab=0;workshopFocus=0;workshopOpen=true;
            SetPaused(true);
        }

        void CloseWorkshop()
        {
            workshopOpen=false;workshopVehicle=null;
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
                int count=workshopTab==0?1:3;
                workshopFocus=(workshopFocus+move+count)%count;cues.Tick();return;
            }
            bool apply=Hit(KeyCode.Return)||Hit(KeyCode.KeypadEnter)||Hit(KeyCode.Space);
            if(!apply && (workshopTab==0 || horizontal==0))return;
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
            int level=workshopFocus==0?vehicle.EngineLevel:workshopFocus==1?vehicle.BrakeLevel:vehicle.SuspensionLevel;
            var part=workshopFocus==0?ServicePart.Engine:workshopFocus==1?ServicePart.Tires:ServicePart.Body;
            if(vehicle.Tune(part,level+(horizontal==0?1:horizontal)))cues.Accept();
        }

        void DrawWorkshop()
        {
            Measure();
            Box(0,0,sw,sh,new Color(.016f,.047f,.039f,.84f));
            Box(new Rect(0,0,sw,sh),new Color(.01f,.08f,.055f,.38f),shade);
            float x=left,y=top+35,w=span*.66f,r=x+w+22,rw=span-w-22;
            Box(x,y,span,86,Black);Box(x,y,6,86,Lime);
            Text(x+26,y+6,w-30,43,"SERVICE BAY",35,Ivory,true);
            var vehicle=WorkshopTarget;
            Text(x+28,y+48,w-32,26,vehicle==null?"Машина недоступна":vehicle.DisplayName,18,Gold,true);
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
            if(vehicle==null)
            {
                Text(x+26,panelY+30,w-52,70,"Нужна остановленная машина",28,Ivory,true);
                Text(x+26,panelY+103,w-52,58,"Сядьте за руль или подойдите к припаркованной машине",20,Muted);
                return;
            }
            if(workshopTab==0)DrawRepairPanel(vehicle,x,panelY,w);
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

        void DrawTunePanel(Car vehicle,float x,float y,float w)
        {
            bool blocked=vehicle.NeedsRepair(ServicePart.All);
            Text(x+25,y+18,w-50,36,"НАСТРОЙКА АВТОМОБИЛЯ",21,Ivory,true);
            void DrawPart(int i,string label,int level,string bonus)
            {
                float py=y+72+i*68;
                Box(x+25,py,w-50,1,Rule);
                Text(x+25,py+5,w-420,35,label,21,blocked?Muted:Ivory,i==workshopFocus);
                Text(x+w-375,py+5,210,35,bonus,21,blocked?Muted:Gold,true,TextAnchor.MiddleRight);
                Text(x+w-160,py+5,135,35,level+" / 3",22,blocked?Muted:(i==workshopFocus?Lime:Ivory),true,TextAnchor.MiddleRight);
                for(int n=0;n<3;n++)Box(x+25+n*30,py+46,22,6,n<level?(blocked?Muted:Gold):Rule);
            }
            DrawPart(0,"Двигатель",vehicle.EngineLevel,$"Разгон  +{Car.AccelerationPercent(vehicle.EngineLevel)}%");
            DrawPart(1,"Тормоза",vehicle.BrakeLevel,$"+{Car.TunePercent(vehicle.BrakeLevel)}%");
            DrawPart(2,"Жёсткость подвески",vehicle.SuspensionLevel,$"+{Car.TunePercent(vehicle.SuspensionLevel)}%");

            float split=.40f*w;
            string stock=$"С завода   {Car.SpeedLimit(vehicle.IsJesse,0)*3.6f:0} км/ч";
            string limit=$"Макс. скорость   {vehicle.MaximumSpeed*3.6f:0} км/ч   +{Car.SpeedPercent(vehicle.EngineLevel)}%";
            Box(x+25,y+300,w-50,66,Opacity(blocked?Ivory:Lime,.12f));
            Text(x+40,y+300,split-50,66,stock,19,Muted);
            Text(x+split,y+300,w-split-40,66,limit,20,blocked?Muted:Lime,true,TextAnchor.MiddleRight);
            if(blocked)
            {
                Box(x+25,y+385,w-50,66,Opacity(Gold,.16f));
                Text(x+40,y+385,w-80,66,"Сначала выполните ремонт",22,Gold,true,TextAnchor.MiddleCenter);
            }
        }
    }
}
