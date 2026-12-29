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

        Car WorkshopTarget
        {
            get
            {
                if(workshopBike||walker&&walker.DucatiOccupied)return null;
                if(workshopVehicle!=null && workshopVehicle.CanService)return workshopVehicle;
                var active=car;
                if(active!=null && active.CanService)return active;
                var nearby=walker?.NearbyVehicle(5f);
                return nearby!=null && nearby.CanService?nearby:null;
            }
        }

        void OpenWorkshop()
        {
            workshopBike=null;workshopVehicle=null;
            var bike=FindWorkshopBike();
            var target=bike?null:WorkshopTarget;
            if(!bike&&target==null)
            {
                MovementHint="Остановите машину рядом, чтобы открыть SERVICE BAY";
                return;
            }
            workshopVehicle=target;workshopBike=bike;workshopTab=0;workshopFocus=0;workshopOpen=true;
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
                int count=workshopTab==0?1:WorkshopBikeTarget?4:3;
                workshopFocus=(workshopFocus+move+count)%count;cues.Tick();return;
            }
            var bike=WorkshopBikeTarget;
            if(workshopTab==1 && horizontal!=0)
            {
                if(bike){if(TuneBikeRow(bike,horizontal,false))cues.Accept();return;}
                var target=WorkshopTarget;if(target==null)return;
                int current=workshopFocus==0?target.EngineLevel:workshopFocus==1?target.BrakeLevel:target.SuspensionLevel;
                target.Tune(workshopFocus==0?ServicePart.Engine:workshopFocus==1?ServicePart.Tires:ServicePart.Body,
                    Mathf.Clamp(current+horizontal,0,3));
                cues.Accept();return;
            }
            if(!Hit(KeyCode.Return)&&!Hit(KeyCode.KeypadEnter)&&!Hit(KeyCode.Space))return;
            if(bike)
            {
                if(workshopTab==1&&TuneBikeRow(bike,1,true))cues.Accept();
                return;
            }
            var vehicle=WorkshopTarget;if(vehicle==null)return;
            if(workshopTab==0)
            {
                if(vehicle.Repair(ServicePart.All))cues.Accept();
                return;
            }
            int level=workshopFocus==0?vehicle.EngineLevel:workshopFocus==1?vehicle.BrakeLevel:vehicle.SuspensionLevel;
            vehicle.Tune(workshopFocus==0?ServicePart.Engine:workshopFocus==1?ServicePart.Tires:ServicePart.Body,Mathf.Min(3,level+1));
            cues.Accept();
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
            Text(x+25,by,w-50,58,needs?"ПОЧИНИТЬ ВСЁ — 0 $":"АВТОМОБИЛЬ ИСПРАВЕН",20,needs?Ink:Muted,true,TextAnchor.MiddleCenter);
            Text(x+25,by+92,w-50,52,needs?"После ремонта станут доступны настройки тюнинга":"Тюнинг можно открыть во вкладке справа",18,Muted);
        }

        void DrawTunePanel(Car vehicle,float x,float y,float w)
        {
            bool blocked=vehicle.NeedsRepair(ServicePart.All);
            Text(x+25,y+18,w-50,36,"НАСТРОЙКА ХОДОВОЙ",21,Ivory,true);
            string[] labels={"Двигатель","Тормоза","Подвеска"};
            int[] levels={vehicle.EngineLevel,vehicle.BrakeLevel,vehicle.SuspensionLevel};
            for(int i=0;i<labels.Length;i++)
            {
                float py=y+72+i*68;Color c=blocked?Muted:i==workshopFocus?Gold:Ivo; // replaced below
                Box(x+25,py,w-50,1,Rule);
                Text(x+25,py+5,w-190,35,labels[i],21,blocked?Muted:Ivo,i==workshopFocus);
                Text(x+w-160,py+5,135,35,levels[i]+" / 3",22,blocked?Muted:(i==workshopFocus?Lime:Ivory),true,TextAnchor.MiddleRight);
                for(int n=0;n<3;n++)Box(x+25+n*30,py+46,22,6,n<levels[i]?(blocked?Muted:Gold):Rule);
            }
            if(blocked)
            {
                Box(x+25,y+315,w-50,66,Opacity(Gold,.16f));
                Text(x+40,y+320,w-80,55,"Сначала выполните ремонт",22,Gold,true,TextAnchor.MiddleCenter);
            }
            else
            {
                Box(x+25,y+315,w-50,66,Opacity(Lime,.12f));
                Text(x+40,y+320,w-80,55,"Каждый уровень усиливает выбранный узел",18,Muted,false,TextAnchor.MiddleCenter);
            }
        }

        void DrawBikeRepairPanel(float x,float y,float w)
        {
            Text(x+25,y+18,w-50,36,"\u0421\u043e\u0441\u0442\u043e\u044f\u043d\u0438\u0435 Ducati",21,Ivory,true);
            Text(x+25,y+74,w-50,54,"\u041c\u043e\u0442\u043e\u0446\u0438\u043a\u043b \u0438\u0441\u043f\u0440\u0430\u0432\u0435\u043d",24,Lime,true);
            Text(x+25,y+140,w-50,50,"\u041f\u043e\u0441\u0442\u0443\u043f\u043d\u043e\u0441\u0442\u044c \u0442\u044e\u043d\u0438\u043d\u0433\u0430: Q / E",18,Muted);
        }

        void DrawBikeTunePanel(Ducati848Vehicle bike,float x,float y,float w)
        {
            Text(x+25,y+18,w-50,36,"\u0422\u044e\u043d\u0438\u043d\u0433 Ducati 848",21,Ivory,true);
            string[] labels={"\u0414\u0432\u0438\u0433\u0430\u0442\u0435\u043b\u044c","\u0422\u043e\u0440\u043c\u043e\u0437\u0430","\u041f\u043e\u0434\u0432\u0435\u0441\u043a\u0430","\u0422\u0443\u0440\u0431\u043e\u043a\u043e\u043c\u043f\u0440\u0435\u0441\u0441\u043e\u0440"};
            int[] levels={bike.EngineLevel,bike.BrakeLevel,bike.SuspensionLevel,bike.TurboInstalled?1:0};
            for(int i=0;i<4;i++)
            {
                float py=y+72+i*68;
                Box(x+25,py,w-50,1,Rule);
                Text(x+25,py+5,w-190,35,labels[i],21,Ivory,i==workshopFocus);
                string value=i==3?(bike.TurboInstalled?"\u0415\u0441\u0442\u044c":"\u041d\u0435\u0442"):levels[i]+" / 3";
                Text(x+w-160,py+5,135,35,value,22,i==workshopFocus?Lime:Ivory,true,TextAnchor.MiddleRight);
                int count=i==3?1:3;
                for(int n=0;n<count;n++)Box(x+25+n*30,py+46,i==3?82:22,6,n<levels[i]?Gold:Rule);
            }
            // Turbo remains a plain binary installed/not-installed choice.
            if(workshopFocus!=3)
            {
                Box(x+25,y+365,w-50,95,Opacity(Lime,.12f));
                string perk=workshopFocus==0?"+6% \u0442\u044f\u0433\u0438 / \u0443\u0440\u043e\u0432\u0435\u043d\u044c":workshopFocus==1?"+8% \u043a \u0443\u0441\u0438\u043b\u0438\u044e \u0442\u043e\u0440\u043c\u043e\u0437\u043e\u0432 / \u0443\u0440\u043e\u0432\u0435\u043d\u044c":"\u0416\u0451\u0441\u0442\u0447\u0435 \u0438 \u043f\u043b\u043e\u0442\u043d\u0435\u0435 \u043f\u043e\u0434\u0432\u0435\u0441\u043a\u0430";
                Text(x+40,y+375,w-80,70,perk,20,Gold,true,TextAnchor.MiddleCenter);
            }
        }

        static Color Ivo => new Color32(249,246,228,255);
    }
}
