using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        Car car;
        int lastHudSpeed=-1, lastHudRpm=-1;
        string hudSpeedText, hudRpmText, hudConditionText;
        int lastHudCondition=-1;
        static bool BeyondPlot(Vector3 p)=>p.x< -6.25f || p.x>21.8f || p.z< -18f || p.z>20.75f;
        static bool BeyondNeighborhood(Vector3 p)=>p.x< -65 || p.x>66.2f || p.z< -80 || p.z>27;
        bool StreetMap=>car.Occupied || player.position.y>-.5f && (player.position.z< -7.5f || BeyondPlot(player.position));
        string Location
        {
            get
            {
                var p=player.position;
                if(BeyondNeighborhood(p))return "Пустыня";
                return p.z< -17.5f || BeyondPlot(p)?"Негра Арройо":HousePlan.Room(p);
            }
        }

        static readonly (string action,string key)[] CarControls =
        {
            ("Сесть или выйти", "E"),
            ("Центральный замок снаружи", "U"),
            ("Зажигание", "I"),
            ("Газ и автозапуск", "W"),
            ("Тормоз и задний ход", "S"),
            ("Руль", "A  /  D"),
            ("Ручник", "Пробел"),
            ("Камера", "C"),
            ("Фары", "L"),
            ("Поворотники", "Q  /  R"),
            ("Аварийка", "X"),
            ("Гудок", "B")
        };

        void DrawCarControls(float x,float y,float width)
        {
            Box(x,y,width,658,Black);
            Box(x,y,width,5,Lime);
            Text(x+20,y+12,width-40,53,"Cernado Mesa",28,Ivory,true);
            Text(x+20,y+64,width-40,38,"Для поездки нужна связка ключей",19,Muted);
            for(int i=0;i<CarControls.Length;i++)
            {
                var (action,key)=CarControls[i];
                float line=y+110+i*45;
                Box(x+20,line,width-40,1,Rule);
                Text(x+20,line,width-119,44,action,20,Ivory);
                Text(x+width-115,line,95,44,key,20,Gold,true,Right);
            }
        }

        // Keep the house and the driveway on their original survey, clipping
        // the whole plot to the wider street viewport.
        Vector2 DrawStreet(Rect r,bool large,out float size)
        {
            Vector3 p=car.Occupied ? car.Position : player.position;
            size=large?Mathf.Min(r.width/101,r.height/52)*zoom:r.height/19;
            // The local atlas stays in world space. Keep the tracking arrow centered
            // outside the old test strip as well, even at the 12.5 km map edges.
            Vector2 point=r.size*.5f;
            Vector2 origin=point+new Vector2(-p.x,p.z)*size;
            var viewport=new Rect(Vector2.zero,r.size);
            var group=Pixels(r);
            GUI.BeginGroup(group);
            var plot=new Rect(origin.x-6.25f*size,origin.y-20.75f*size,28.05f*size,38.75f*size);
            if(viewport.Overlaps(plot))HousePlan.Draw(plot,new Vector3(7,0,-12),size,scale,map,wing);
            float street=origin.y+17.5f*size;
            var road=new Rect(origin.x-55*size,street,115*size,10.5f*size);
            if(viewport.Overlaps(road))
            {
                Box(road,new Color32(68,79,75,240));
                // IMGUI clips the group after submission. Reject only fully clipped
                // or zero-area pixel rectangles; leave visible edge pixels untouched.
                var clip=new Rect(Vector2.zero,group.size);
                void Mark(float x,float y,float width,float height,Color color)
                {
                    var pixels=Pixels(new Rect(x,y,width,height));
                    if(pixels.width<=0 || pixels.height<=0 || !clip.Overlaps(pixels))return;
                    GUI.color=color;
                    GUI.DrawTexture(pixels,Texture2D.whiteTexture);
                }
                Mark(road.x,street,road.width,.19f*size,Muted);
                Mark(road.x,road.yMax-.19f*size,road.width,.19f*size,Muted);
                for(int i=-42;i<50;i+=6)
                    Mark(origin.x+i*size,street+5.12f*size,2.7f*size,.16f*size,Opacity(Ivory,.44f));
            }
            Vector2 park=origin+new Vector2(car.Position.x,-car.Position.z)*size;
            if(!car.Occupied && viewport.Overlaps(new Rect(park.x-23,park.y-23,46,46)))
            {
                var saved=GUI.matrix;
                GUIUtility.RotateAroundPivot(car.Heading,park*scale);
                float u=large?1.45f:1;
                Box(park.x-8*u,park.y-14*u,16*u,28*u,Ink);
                Box(park.x-6*u,park.y-12*u,12*u,24*u,Gold);
                Box(park.x-5*u,park.y-6*u,10*u,5*u,Ink);
                Box(park.x-5*u,park.y+6*u,10*u,3*u,Ink);
                GUI.matrix=saved;
            }
            GUI.EndGroup();
            return r.position+point;
        }

        void DrawDashboard()
        {
            float x=sw-354,y=sh-194;
            int speed=Mathf.RoundToInt(Mathf.Abs(car.Speed)*3.6f);
            Box(x,y,291,139,Black);
            Box(x+16,y+17,53,53,car.Handbrake?Gold:car.Running?Lime:Muted);
            Text(x+16,y+16,53,53,car.Gear,32,Ink,true,Centre);
            if(speed!=lastHudSpeed)
            {
                hudSpeedText=speed.ToString();
                lastHudSpeed=speed;
            }
            Text(x+73,y-5,135,86,hudSpeedText,71,Ivory,true,Right);
            Text(x+215,y+38,70,34,"км/ч",22,Muted);
            int bars=Mathf.RoundToInt(Mathf.Clamp01(car.Rpm/6000)*30);
            for(int i=0;i<30;i++)
            {
                Color zone=i>=27?Pink:i>=23?Gold:Lime;
                Box(x+16+i*8.7f,y+84,7,9,i<bars?zone:Opacity(zone,.23f));
            }
            int rpm=Mathf.RoundToInt(car.Rpm/50)*50;
            if(car.Running && rpm!=lastHudRpm)
            {
                hudRpmText=rpm+" об/мин";
                lastHudRpm=rpm;
            }
            Text(x+15,y+97,130,35,car.Running?hudRpmText:"Мотор выкл.",17,Muted);
            if(car.Handbrake)Text(x+132,y+97,104,35,"РУЧНИК",17,Gold,true);
            if(car.Lights)Text(x+207,y+97,68,35,"ФАРЫ",17,Lime,true,Right);
            TurnArrow(x+216,y+25,-1,car.LeftBlink);
            TurnArrow(x+273,y+25,1,car.RightBlink);
            if(car.Condition<1)
            {
                int condition=Mathf.RoundToInt(car.Condition*100);
                if(lastHudCondition!=condition)
                {
                    lastHudCondition=condition;
                    hudConditionText="Кузов и агрегаты: "+condition+"%";
                }
                float bandY=y-(speed>1?42:90);
                Box(x,bandY,291,34,Black);
                Text(x+8,bandY,275,34,hudConditionText,17,condition<35?Pink:Gold,true,Centre);
            }
            if(speed>1)return;
            Box(x,y-48,291,38,Black);
            Text(x,y-48,291,38,car.Running?"C   Камера       E   Выйти":"I   Зажигание       W   Газ",19,Ivory,true,Centre);
        }

        void TurnArrow(float x,float y,int direction,bool lit)
        {
            Color color=lit?Gold:Rule;
            float centre=x-direction*12;
            Box(centre-12,y-3,24,6,color);
            for(int i=0;i<5;i++)
                Box(x-direction*(i+1)*2,y-2-i*2,3,4+i*4,color);
        }
    }
}
