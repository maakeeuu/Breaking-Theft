using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        internal VitalSigns Health { get; private set; }
        int lastHudHp=-1, lastHudMax=-1, lastReliefSecond=-1;
        string hudHpText, reliefText;

        void DrawVitals(Rect mini)
        {
            float x=mini.x,y=mini.yMax+10;
            float hp=Health.Fraction;
            Color tint=hp<.36f?new Color32(248,79,71,255):Lime;
            Box(x,y,mini.width,31,Black);
            Box(x+10,y+12,14,5,tint);
            Box(x+15,y+7,4,15,tint);
            Box(x+33,y+10,173,10,Rule);
            if(hp>0)Box(x+33,y+10,173*hp,10,tint);
            Box(x+119,y+10,2,10,Black);
            int shownHp=Health.Hp, shownMax=Health.Max;
            if(shownHp!=lastHudHp || shownMax!=lastHudMax)
            {
                hudHpText=shownHp+" / "+shownMax;
                lastHudHp=shownHp;
                lastHudMax=shownMax;
            }
            Text(x+212,y-1,70,31,hudHpText,16,Ivory,true,Right);
            if(Health.Air<1 || HandsBusy && player.GetComponent<Walk>().Pool.Wet)
            {
                Color air=Health.Air<.2f?Pink:new Color32(104,203,247,255);
                Box(x,y+33,mini.width,25,Black);
                Text(x+10,y+32,77,26,"ВОЗДУХ",16,air,true);
                Box(x+83,y+42,198,7,Rule);
                if(Health.Air>0)Box(x+83,y+42,198*Health.Air,7,air);
            }
            else if(Health.Relief>0)
            {
                Box(x,y+33,mini.width,25,Black);
                Text(x+10,y+32,268,26,"Обезболивание",16,Gold);
                int seconds=Mathf.CeilToInt(Health.Relief);
                if(seconds!=lastReliefSecond)
                {
                    reliefText=seconds+" с";
                    lastReliefSecond=seconds;
                }
                Text(x+10,y+32,268,26,reliefText,17,Gold,true,Right);
            }
            if(Health.Flash>0)
                Box(0,0,sw,sh,new Color(.51f,.02f,.01f,.13f*Health.Flash));
        }

        void DrawDeath()
        {
            float t=Health.Elapsed;
            float a=Mathf.SmoothStep(0,1,(t-.24f)/.51f);
            float mid=sh*.5f;
            Box(0,0,sw,sh,Opacity(Color.black,a*.23f));
            Box(0,mid-110,sw,218,Opacity(Color.black,a*.61f));
            Text(0,mid-125,sw,169,"ПОГИБ",114,Opacity(new Color32(226,60,48,255),a),true,Centre);
            string reason=Health.Drowned?"Утопление":"Падение с высоты";
            if(Health.Fee>0)reason+="     −"+Dollars(Health.Fee);
            Text(0,mid+43,sw,41,reason,25,Opacity(Ivory,a),false,Centre);
            Box(0,0,sw,sh,Opacity(Color.black,Mathf.SmoothStep(0,1,(t-3.27f)/.78f)));
        }

        string Treatment(bool pills)
        {
            if(Health.Count(pills)==0)return "Запас закончился";
            if(Health.Hp==Health.Max)return "Здоровье полное";
            if(pills && Health.Relief>0)return "Обезболивание ещё действует";
            return pills?"+15 здоровья, снимает хромоту на 30 с":"+55 здоровья";
        }
    }
}
