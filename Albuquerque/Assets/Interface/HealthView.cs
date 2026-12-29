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
            DefeatBanner(t,"ПОГИБ",null);
            Box(0,0,sw,sh,Opacity(Color.black,Mathf.SmoothStep(0,1,(t-3.27f)/.78f)));
        }

        void DefeatBanner(float t,string title,string detail)
        {
            float a=Mathf.SmoothStep(0,1,(t-.24f)/.51f);
            float mid=sh*.5f;
            float height=(detail==null?174:211)*(.88f+.12f*a);
            Box(0,0,sw,sh,Opacity(Color.black,a*.19f));
            Box(0,mid-height*.5f,sw,height,Opacity(Color.black,a*.66f));
            float y=mid-(detail==null?87:113)+9*(1-a);
            Strong(0,y,sw,170,title,detail==null?114:91,Opacity(new Color32(231,60,47,255),a),Centre);
            if(detail!=null)
                Text(0,mid+36,sw,44,detail,27,Opacity(Ivory,a),false,Centre);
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
