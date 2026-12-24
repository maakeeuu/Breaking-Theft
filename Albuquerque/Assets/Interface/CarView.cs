using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        Car car;
        int lastHudSpeed=-1, lastHudRpm=-1;
        string hudSpeedText, hudRpmText;
        static bool BeyondPlot(Vector3 p)=>p.x< -6.25f || p.x>21.8f || p.z< -18f || p.z>20.75f;
        static bool BeyondNeighborhood(Vector3 p)=>p.x< -65 || p.x>66.2f || p.z< -80 || p.z>27;
        bool StreetMap=>car.Occupied || player.position.y>-.5f && (player.position.z< -7.5f || BeyondPlot(player.position));

        readonly struct MapRoad
        {
            internal readonly float coordinate,start,end,width;
            internal readonly bool vertical,major;
            internal MapRoad(float coordinate,float start,float end,float width,bool vertical,bool major)
            {this.coordinate=coordinate;this.start=start;this.end=end;this.width=width;this.vertical=vertical;this.major=major;}
        }
        // Read-only projection of RoadNetwork.BuildLines. The minimap consumes
        // the same surveyed routes; it never creates or changes world roads.
        static readonly MapRoad[] MapRoads=
        {
            new(-22.7f,60,330,8,false,false),new(-1800,-2500,330,14,false,true),
            new(-3855,-12200,-2500,14,false,true),new(-11150,-12450,-11900,8,false,false),
            new(-3855,-10850,-10200,8,false,false),new(320,170,520,8,false,false),
            new(330,-1800,430,14,true,true),new(-2500,-3855,-1800,14,true,true),
            new(-10200,-10550,-3855,14,true,true),new(-12200,-11150,-3855,14,true,true),
            new(75,-2080,-1650,8,true,false),new(330,120,520,8,true,false),
            new(-10550,-4050,-3650,8,true,false)
        };
        readonly struct MapBuilding
        {
            internal readonly Vector2 centre,size;
            internal MapBuilding(float x,float z,float w,float h){centre=new Vector2(x,z);size=new Vector2(w,h);}
        }
        // Existing CityBuildings sites, used only as map footprints.
        static readonly MapBuilding[] MapBuildings=
        {
            new(118.1f,-1772.9f,74,46),new(420,344,52,40),
            new(-10620f,-3875.1f,38,30),new(-12260f,-11150f,46,34)
        };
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
            ("Вставить / вынуть ключ на стоянке", "F"),
            ("Газ", "W"),
            ("Тормоз и задний ход", "S"),
            ("Руль", "A  /  D"),
            ("Ручник", "Пробел"),
            ("Камера", "C"),
            ("Фары", "L"),
            ("Поворотники", "Q  /  R"),
            ("Аварийка", "X"),
            ("Гудок", "B"),
            ("Телефон", "P / ↑")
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
                const float step=42;
                float line=y+110+i*step;
                Box(x+20,line,width-40,1,Rule);
                Text(x+20,line,width-119,step-1,action,20,Ivory);
                Text(x+width-115,line,95,step-1,key,20,Gold,true,Right);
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
            Vector2 origin=point+new Vector2(-p.x+mapPan.x,p.z+mapPan.y)*size;
            var viewport=new Rect(Vector2.zero,r.size);
            GUI.BeginGroup(Pixels(r));
            // Draw the same road skeleton and existing landmark footprints used
            // by the world systems. This is intentionally a 2D projection only.
            foreach(var road in MapRoads)
            {
                Vector2 a,b;
                if(road.vertical)
                {
                    a=origin+new Vector2(road.coordinate,-road.start)*size;
                    b=origin+new Vector2(road.coordinate,-road.end)*size;
                }
                else
                {
                    a=origin+new Vector2(road.start,-road.coordinate)*size;
                    b=origin+new Vector2(road.end,-road.coordinate)*size;
                }
                float minX=Mathf.Min(a.x,b.x),minY=Mathf.Min(a.y,b.y);
                float width=Mathf.Max(2,road.vertical?road.width*size:Mathf.Abs(b.x-a.x));
                float height=Mathf.Max(2,road.vertical?Mathf.Abs(b.y-a.y):road.width*size);
                if(!road.vertical) { minY-=road.width*size*.5f; height=road.width*size; }
                else minX-=road.width*size*.5f;
                var rr=new Rect(minX,minY,width,height);
                if(viewport.Overlaps(rr)) Box(rr,road.major?new Color32(68,79,75,240):new Color32(76,88,84,210));
                if(road.major && size>.12f)
                {
                    if(road.vertical)
                        for(float t=8;t<Mathf.Abs(b.y-a.y);t+=16) Box(new Rect(a.x-1.2f,Mathf.Min(a.y,b.y)+t,2.4f,5),Opacity(Ivory,.45f));
                    else
                        for(float t=8;t<Mathf.Abs(b.x-a.x);t+=16) Box(new Rect(Mathf.Min(a.x,b.x)+t,a.y-1.2f,5,2.4f),Opacity(Ivory,.45f));
                }
            }
            foreach(var building in MapBuildings)
            {
                Vector2 centre=origin+new Vector2(building.centre.x,-building.centre.y)*size;
                var rr=new Rect(centre.x-building.size.x*size*.5f,centre.y-building.size.y*size*.5f,
                    building.size.x*size,building.size.y*size);
                if(viewport.Overlaps(rr))
                {
                    Box(rr,new Color32(126,139,128,220));
                    Box(new Rect(rr.x+2,rr.y+2,Mathf.Max(1,rr.width-4),Mathf.Max(1,rr.height-4)),new Color32(35,47,42,240));
                }
            }
            var plot=new Rect(origin.x-6.25f*size,origin.y-20.75f*size,28.05f*size,38.75f*size);
            if(viewport.Overlaps(plot))HousePlan.Draw(plot,new Vector3(7,0,-12),size,scale,map,wing);
            float street=origin.y+17.5f*size;
            var drivewayRect=new Rect(origin.x-55*size,street,115*size,10.5f*size);
            if(viewport.Overlaps(drivewayRect))
            {
                Box(drivewayRect,new Color32(68,79,75,240));
                Box(drivewayRect.x,street,drivewayRect.width,.19f*size,Muted);
                Box(drivewayRect.x,drivewayRect.yMax-.19f*size,drivewayRect.width,.19f*size,Muted);
                for(int i=-42;i<50;i+=6)
                    Box(origin.x+i*size,street+5.12f*size,2.7f*size,.16f*size,Opacity(Ivory,.44f));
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
            // Return the player's actual projected point. When the map is
            // panned this moves the green triangle with the world instead of
            // leaving it glued to the viewport centre.
            Vector2 playerPoint=origin+new Vector2(p.x,-p.z)*size;
            GUI.EndGroup();
            return r.position+playerPoint;
        }

        void DrawDashboard()
        {
            // The handset stays at its usual lower-right position. While it is
            // in use, park the instruments beside the minimap instead of behind it.
            float x=Phone.Open || Phone.Visible ? 370 : sw-354, y=sh-194;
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
            if(speed>1)return;
            Box(x,y-48,291,38,Black);
            string hint=Phone.Open ? "P / Esc   Убрать телефон" : Phone.Visible ? "Телефон убирается" :
                car.Cranking ? "Запуск двигателя…" :
                !car.Running ? "F   Вставить ключ" :
                Mathf.Abs(car.Speed)<=.08f ? "F   Вынуть ключ    E   Выйти" : "C   Камера       E   Выйти";
            Text(x,y-48,291,38,hint,19,Ivory,true,Centre);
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

