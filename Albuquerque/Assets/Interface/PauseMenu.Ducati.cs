using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        internal bool OnDucatiBlocked()=>CabinActive||HasCase||FilmPlaying||Paused||Choosing||Phone.Open||Phone.Visible||HandsBusy;
        void DrawDucatiDashboard()
        {
            var bike=walker.Ducati; if(!bike)return;
            float x=sw-354,y=sh-232;
            int speed=Mathf.RoundToInt(Mathf.Abs(bike.Speed)*3.6f);
            Box(x,y,291,177,Black);
            FuelGauge(x+16,y+134,bike.FuelLitres,bike.OutOfFuel);
            Box(x+16,y+17,53,53,bike.Running?Lime:Muted);
            string gear=bike.Gear==0?"N":(walker.DucatiManual?"":"D")+bike.Gear;
            Text(x+16,y+16,53,53,gear,32,Ink,true,Centre);
            Text(x+73,y-5,135,86,speed.ToString(),71,Ivory,true,Right);
            Text(x+215,y+38,70,34,"км/ч",22,Muted);
            int bars=Mathf.RoundToInt(Mathf.Clamp01(bike.Rpm/Ducati848Vehicle.MaxRpm)*30);
            for(int i=0;i<30;i++)
            {
                Color zone=i>=28?Pink:i>=24?Gold:Lime;
                Box(x+16+i*8.7f,y+84,7,9,i<bars?zone:Opacity(zone,.23f));
            }
            int rpm=Mathf.RoundToInt(bike.Rpm/50)*50;
            Text(x+15,y+97,130,35,bike.Running?rpm+" об/мин":"Мотор выкл.",17,Muted);
            Text(x+132,y+97,104,35,walker.DucatiManual?"МКПП":"АКПП",17,Gold,true);
            if(bike.HighBeam)Text(x+207,y+97,68,35,"Дальний",17,Lime,true,Right);
            bool blink=Mathf.Repeat(Time.time,1)<.5f;
            TurnArrow(x+216,y+25,-1,bike.LeftSignal&&blink);
            TurnArrow(x+273,y+25,1,bike.RightSignal&&blink);
            if(speed>1&&walker.DucatiNotice==null)return;
            if(walker.DucatiFuelOffer.Volume>0)FuelPrompt(x,y-158,walker.DucatiFuelOffer);
            Box(x,y-48,291,38,Black);
            string hint=walker.DucatiNotice??(walker.DucatiFuelProgress>0?"Удерживай Y для заправки":
                bike.Cranking?"Запуск двигателя...":!bike.Running?"F   Запустить   E   Сойти":"F   Выкл. мотор   E   Сойти");
            Text(x,y-48,291,38,hint,19,Ivory,true,Centre);
        }
        void DrawDucatiControls(float x,float y,float width)
        {
            var controls=new (string,string)[]{
                ("Сесть / сойти","E"),("Блокировка","U"),("Запуск / остановка","F"),
                ("Газ","W"),("Передний / оба тормоза","S"),("Руление / наклон","A / D"),("Задний тормоз","Пробел"),
                ("На заднее колесо","W + Ctrl"),("Прижаться к баку (АКПП)","Лев. Shift"),("Пробуксовка на месте","W + S"),
                ("Камера / назад","C / СКМ"),("Крен / тангаж в полёте","A,D / Shift,Ctrl"),("Разворот в полёте","Пробел + A,D"),("Дальний / ближний свет","L"),("Поворотники","Q / R"),("Аварийка","X"),("Клаксон","B"),
                ("Автомат / МКПП","Прав. Shift"),("Сцепление (МКПП)","Лев. Shift"),("Передачи","PgUp / PgDn"),("Нейтраль","N"),("Заправка (мотор выкл.)","Y")};
            Box(x,y,width,765,Black);Box(x,y,width,5,Lime);
            Text(x+20,y+12,width-40,53,"Ducati 848",28,Ivory,true);
            Text(x+20,y+64,width-40,38,"2008 · 6 передач",19,Muted);
            for(int i=0;i<controls.Length;i++)
            {
                float line=y+110+i*(645f/controls.Length);Box(x+20,line,width-40,1,Rule);
                Text(x+20,line,width-180,33,controls[i].Item1,18,Ivory);
                Text(x+width-180,line,164,33,controls[i].Item2,16,Gold,true,Right);
            }
        }
    }
}
