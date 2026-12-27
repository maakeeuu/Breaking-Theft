using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        Walk walker;
        Car car=>walker?.Car;
        // Explicit QA comparator only, never a setting or normal player path.
        static readonly bool mapOriginalDashes=HasMapQaFlag("-abqOriginalMapDashes");
        static bool HasMapQaFlag(string flag)
        {
            var args=System.Environment.GetCommandLineArgs();
            return System.Array.IndexOf(args,"-abqTest")>=0 && System.Array.IndexOf(args,flag)>=0;
        }
        long[] mapPerfDrawTicks;
        int[] mapPerfDashCalls;
        int mapPerfSampleCount;
        bool mapPerfFreezeClock;
        int lastHudSpeed=-1, lastHudRpm=-1;
        string hudSpeedText, hudRpmText;
        static bool BeyondPlot(Vector3 p)=>p.x< -6.25f || p.x>21.8f || p.z< -18f || p.z>20.75f;
        static bool BeyondNeighborhood(Vector3 p)=>!PiermontBounds.Contains(new Vector2(p.x,p.z));
        static bool UsesStreetMap(Vector3 p,bool occupied)=>occupied || BeyondPlot(p) || p.y>-.5f && p.z< -7.5f;
        bool StreetMap=>UsesStreetMap(player.position,car!=null && car.Occupied);

        readonly struct MapRoad
        {
            internal readonly float coordinate,start,end,width;
            internal readonly bool vertical,major,surveyed;
            internal readonly Vector2 a,b;
            internal MapRoad(float coordinate,float start,float end,float width,bool vertical,bool major)
            {
                this.coordinate=coordinate;this.start=start;this.end=end;this.width=width;
                this.vertical=vertical;this.major=major;surveyed=false;
                a=vertical?new Vector2(coordinate,start):new Vector2(start,coordinate);
                b=vertical?new Vector2(coordinate,end):new Vector2(end,coordinate);
            }
            internal MapRoad(Vector2 a,Vector2 b,float width)
            {
                this.a=a;this.b=b;this.width=width;surveyed=true;
                vertical=Mathf.Abs(b.y-a.y)>Mathf.Abs(b.x-a.x);
                major=false;coordinate=start=end=0;
            }
        }
        // Read-only projection of RoadNetwork.BuildLines. The minimap consumes
        // the same surveyed routes; it never creates or changes world roads.
        static readonly MapRoad[] MapRoads=BuildMapRoads();
        static MapRoad[] BuildMapRoads()
        {
            var roads=new List<MapRoad>();
            foreach(var segment in RoadNetwork.Segments())
                roads.Add(new MapRoad(segment.coordinate,segment.start,segment.end,segment.width,segment.vertical,segment.major));
            AddPiermontRoads(roads);
            roads.Add(new MapRoad(-34.506f,284f,300f,10.1f,false,false));
            return roads.ToArray();
        }
        readonly struct MapBuilding
        {
            internal readonly Vector2 centre,size;
            internal readonly string label;
            internal MapBuilding(float x,float z,float w,float h,string label)
            {centre=new Vector2(x,z);size=new Vector2(w,h);this.label=label;}
            internal bool Contains(Vector3 p)=>Mathf.Abs(p.x-centre.x)<=size.x*.5f && Mathf.Abs(p.z-centre.y)<=size.y*.5f;
        }
        // Existing CityBuildings sites, used only as map footprints.
        static readonly MapBuilding[] MapBuildings=
        {
            new(CityBuildings.CarWashCentre.x,CityBuildings.CarWashCentre.z,74,46,"A1A Car Wash"),
            new(CityBuildings.SaulOfficeCentre.x,CityBuildings.SaulOfficeCentre.z,52,40,"Офис Сола"),
            new(JesseHouseSite.Centre.x,JesseHouseSite.Centre.z,38,30,"Дом Джесси"),
            new(CityBuildings.LosPollosCentre.x,CityBuildings.LosPollosCentre.z,46,34,"Los Pollos Hermanos")
        };
        static string MapBuildingAt(Vector3 p)
        {
            foreach(var building in MapBuildings)if(building.Contains(p))return building.label;
            return null;
        }
        static string MapLocationAt(Vector3 p)
        {
            string building=MapBuildingAt(p);
            if(building!=null)return building;
            if(BeyondNeighborhood(p))return "Пустыня";
            return p.z< -17.5f || BeyondPlot(p)?"Лома-дель-Рей":HousePlan.Room(p);
        }
        static (string title,string subtitle) MapLocationSplash(Vector3 p,bool arrival)
        {
            string location=MapLocationAt(p);
            // Preserve the original home-arrival and room titles only at the
            // White property. The same location classifier supplies exterior
            // and remote landmark titles, including a spawn away from home.
            if(!BeyondPlot(p) && p.z>= -17.5f)
                return arrival?("Дом Уайтов","АЛЬБУКЕРКЕ"):(location,"ДОМ УАЙТОВ");
            return (location,BeyondNeighborhood(p)?"ОКРЕСТНОСТИ АЛЬБУКЕРКЕ":"АЛЬБУКЕРКЕ");
        }
        string Location=>MapLocationAt(player.position);
        static Rect MapAtlasBounds()
        {
            float minX=float.PositiveInfinity,maxX=float.NegativeInfinity,minZ=float.PositiveInfinity,maxZ=float.NegativeInfinity;
            foreach(var road in MapRoads)
            {
                // Include actual visible shoulders and the narrow authored path.
                float half=road.width*.5f+1.1f;
                if(road.surveyed)
                {
                    minX=Mathf.Min(minX,Mathf.Min(road.a.x,road.b.x)-half);
                    maxX=Mathf.Max(maxX,Mathf.Max(road.a.x,road.b.x)+half);
                    minZ=Mathf.Min(minZ,Mathf.Min(road.a.y,road.b.y)-half);
                    maxZ=Mathf.Max(maxZ,Mathf.Max(road.a.y,road.b.y)+half);
                    continue;
                }
                minX=Mathf.Min(minX,road.vertical?road.coordinate-half:road.start);
                maxX=Mathf.Max(maxX,road.vertical?road.coordinate+half:road.end);
                minZ=Mathf.Min(minZ,road.vertical?road.start:road.coordinate-half);
                maxZ=Mathf.Max(maxZ,road.vertical?road.end:road.coordinate+half);
            }
            foreach(var b in MapBuildings)
            {
                minX=Mathf.Min(minX,b.centre.x-b.size.x*.5f);maxX=Mathf.Max(maxX,b.centre.x+b.size.x*.5f);
                minZ=Mathf.Min(minZ,b.centre.y-b.size.y*.5f);maxZ=Mathf.Max(maxZ,b.centre.y+b.size.y*.5f);
            }
            // Leave room for marker clipping at the fitted city overview.
            return Rect.MinMaxRect(minX-12f,minZ-12f,maxX+12f,maxZ+12f);
        }
        static float StreetHudHeight(bool occupied,float speed)=>occupied?Mathf.Lerp(70f,220f,Mathf.Clamp01(Mathf.Abs(speed)/25f)):19f;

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

        void DrawCarControls(float x,float y,float width,Car vehicle)
        {
            Box(x,y,width,658,Black);
            Box(x,y,width,5,Lime);
            Text(x+20,y+12,width-40,53,vehicle.IsJesse?"El Camino":"Cernado Mesa",28,Ivory,true);
            Text(x+20,y+64,width-40,38,vehicle.IsJesse?"Ключ El Camino у Джесси":"Для поездки нужна связка ключей",19,Muted);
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

        // Same screen-space dash phase and pixel rounding as the original loop;
        // skip only dashes that cannot touch the clipped GUI group. The padding
        // covers group/rect rounding and large world-coordinate cancellation.
        static bool TryVisibleDashRange(float cross,float min,float length,float crossSize,float alongSize,float pixelScale,out int first,out int last)
        {
            first=0;last=-1;
            if(length<=8f || pixelScale<=0f)return false;
            float pad=1f/pixelScale+.15f;
            if(cross+1.2f < -pad || cross-1.2f > crossSize+pad)return false;
            int count=Mathf.CeilToInt((length-8f)/16f);
            first=Mathf.Max(0,Mathf.FloorToInt((-pad-min-13f)/16f));
            last=Mathf.Min(count-1,Mathf.CeilToInt((alongSize+pad-min-8f)/16f));
            return first<=last;
        }
        static bool TryMapDashRange(bool original,float cross,float min,float length,float crossSize,float alongSize,float pixelScale,out int first,out int last)
        {
            if(!original)return TryVisibleDashRange(cross,min,length,crossSize,alongSize,pixelScale,out first,out last);
            first=0;last=Mathf.CeilToInt((length-8f)/16f)-1;
            return last>=0;
        }
        // Keep the house and the driveway on their original survey, clipping
        // the whole plot to the wider street viewport.
        Vector2 DrawStreet(Rect r,bool large,out float size)
        {
            bool measure=mapPerfDrawTicks!=null && mapPerfSampleCount<mapPerfDrawTicks.Length;
            long started=measure?System.Diagnostics.Stopwatch.GetTimestamp():0;
            int dashCalls=0;
            Vector3 p=car.Occupied ? car.Position : player.position;
            size=large?Mathf.Min(r.width/101,r.height/52)*zoom:r.height/StreetHudHeight(car.Occupied,car.Speed);
            // The local atlas stays in world space. Keep the tracking arrow centered
            // outside the old test strip as well, even at the 12.5 km map edges.
            Vector2 point=r.size*.5f;
            Vector2 pan=large?mapPan:Vector2.zero;
            Vector2 origin=point+new Vector2(-p.x+pan.x,p.z+pan.y)*size;
            var viewport=new Rect(Vector2.zero,r.size);
            GUI.BeginGroup(Pixels(r));
            // Draw the same road skeleton and existing landmark footprints used
            // by the world systems. This is intentionally a 2D projection only.
            bool districtVisible=false;
            foreach(var road in MapRoads)
            {
                if(road.surveyed)
                {
                    var from=origin+new Vector2(road.a.x,-road.a.y)*size;
                    var to=origin+new Vector2(road.b.x,-road.b.y)*size;
                    float half=Mathf.Max(1f,road.width*size*.5f);
                    if(Mathf.Min(from.x,to.x)>r.width+half || Mathf.Max(from.x,to.x)<-half ||
                       Mathf.Min(from.y,to.y)>r.height+half || Mathf.Max(from.y,to.y)<-half)continue;
                    districtVisible=true;
                    var delta=to-from;
                    var matrix=GUI.matrix;
                    GUIUtility.RotateAroundPivot(Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,from*scale);
                    Box(from.x-half*.25f,from.y-half,delta.magnitude+half*.5f,half*2,new Color32(68,79,75,255));
                    GUI.matrix=matrix;
                    continue;
                }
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
                float stroke=Mathf.Max(2,road.width*size);
                float width=road.vertical?stroke:Mathf.Max(2,Mathf.Abs(b.x-a.x));
                float height=road.vertical?Mathf.Max(2,Mathf.Abs(b.y-a.y)):stroke;
                if(!road.vertical)minY-=stroke*.5f;
                else minX-=stroke*.5f;
                var rr=new Rect(minX,minY,width,height);
                if(viewport.Overlaps(rr)) Box(rr,road.major?new Color32(68,79,75,240):new Color32(76,88,84,210));
                if(road.major && size>.12f)
                {
                    float cross=road.vertical?a.x:a.y;
                    float alongMin=road.vertical?Mathf.Min(a.y,b.y):Mathf.Min(a.x,b.x);
                    float length=road.vertical?Mathf.Abs(b.y-a.y):Mathf.Abs(b.x-a.x);
                    Color dash=Opacity(Ivory,.45f);
                    if(TryMapDashRange(mapOriginalDashes,cross,alongMin,length,
                        road.vertical?r.width:r.height,road.vertical?r.height:r.width,scale,out int first,out int last))
                    {
                        if(measure)dashCalls+=last-first+1;
                        for(int k=first;k<=last;k++)
                        {
                            float t=8f+16f*k;
                            Box(road.vertical?new Rect(a.x-1.2f,alongMin+t,2.4f,5):new Rect(alongMin+t,a.y-1.2f,5,2.4f),dash);
                        }
                    }
                    // The old clipped Box calls still assigned GUI.color, which
                    // the following house texture inherited. Preserve that state
                    // here so this performance-only change is visually identical.
                    if(length>8f)GUI.color=dash;
                }
            }
            foreach(var building in MapBuildings)
            {
                Vector2 centre=origin+new Vector2(building.centre.x,-building.centre.y)*size;
                float bw=Mathf.Max(8f,building.size.x*size),bh=Mathf.Max(8f,building.size.y*size);
                var rr=new Rect(centre.x-bw*.5f,centre.y-bh*.5f,bw,bh);
                if(viewport.Overlaps(rr))
                {
                    Box(rr,new Color32(126,139,128,220));
                    Box(new Rect(rr.x+2,rr.y+2,Mathf.Max(1,rr.width-4),Mathf.Max(1,rr.height-4)),new Color32(35,47,42,240));
                }
            }
            var plot=new Rect(origin.x-6.25f*size,origin.y-20.75f*size,28.05f*size,38.75f*size);
            if(viewport.Overlaps(plot))
            {
                // House textures must not inherit the colour and alpha of a
                // preceding road or (even invisible) lane marking.
                GUI.color=large?Color.white:Opacity(Color.white,.89f);
                HousePlan.Draw(plot,new Vector3(7,0,-12),size,scale,map,wing);
            }
            float u=large?1.45f:1;
            for(int i=0;i<walker.Vehicles.Count;i++)
            {
                // Paint the current owner's marker last when two parked cars overlap.
                Car vehicle=walker.Vehicles[cast.IsJesse?i:1-i];
                if(vehicle.Occupied)continue;
                Vector2 projectedPark=origin+new Vector2(vehicle.Position.x,-vehicle.Position.z)*size;
                if(!TryMapMarkerAnchor(viewport,projectedPark,28f*u,vehicle.Heading,scale,out Vector2 park))continue;
                var saved=GUI.matrix;
                GUIUtility.RotateAroundPivot(vehicle.Heading,park*scale);
                Box(park.x-8*u,park.y-14*u,16*u,28*u,Ink);
                Box(park.x-6*u,park.y-12*u,12*u,24*u,vehicle.IsJesse==cast.IsJesse?Gold:Muted);
                Box(park.x-5*u,park.y-6*u,10*u,5*u,Ink);
                Box(park.x-5*u,park.y+6*u,10*u,3*u,Ink);
                GUI.matrix=saved;
            }
            if(large)DrawMapLocationLabels(viewport,origin,size);
            if(large && districtVisible)
            {
                Box(6,r.height-29,478,23,Opacity(Ink,.92f));
                Text(12,r.height-29,466,23,"© OpenStreetMap contributors · ODbL 1.0 · openstreetmap.org/copyright",13,Ivory);
            }
            // Return the player's actual projected point. When the map is
            // panned this moves the green triangle with the world instead of
            // leaving it glued to the viewport centre.
            Vector2 playerPoint=origin+new Vector2(p.x,-p.z)*size;
            GUI.EndGroup();
            if(measure)
            {
                mapPerfDrawTicks[mapPerfSampleCount]=System.Diagnostics.Stopwatch.GetTimestamp()-started;
                mapPerfDashCalls[mapPerfSampleCount++]=dashCalls;
            }
            return r.position+playerPoint;
        }

        readonly Rect[] mapLabelRects=new Rect[MapBuildings.Length];
        readonly float[] mapLabelWidths=new float[MapBuildings.Length];
        float mapLabelMeasureScale=-1f;
        static Rect MapLandmarkLabelRect(Rect viewport,Vector2 centre,float horizontal,float textWidth)
        {
            const float margin=4f,h=25f;
            float w=Mathf.Min(viewport.width-margin*2f,Mathf.Max(156f,textWidth+12f));
            float x=centre.x+horizontal;
            if(x+w>viewport.xMax-margin)x=centre.x-horizontal-w;
            return new Rect(Mathf.Clamp(x,viewport.xMin+margin,viewport.xMax-margin-w),
                Mathf.Clamp(centre.y-h*.5f,viewport.yMin+margin,viewport.yMax-margin-h),w,h);
        }
        void DrawMapLocationLabels(Rect viewport,Vector2 origin,float size)
        {
            // The actual font and rounded GUI font size decide the width, not
            // a guessed character count. Re-measure only on a display-scale change.
            if(mapLabelMeasureScale!=scale)
            {
                style.font=sans;style.fontSize=Mathf.Max(9,Mathf.RoundToInt(15f*scale));
                for(int i=0;i<MapBuildings.Length;i++)
                    mapLabelWidths[i]=style.CalcSize(new GUIContent(MapBuildings[i].label)).x/scale;
                mapLabelMeasureScale=scale;
            }
            System.Array.Clear(mapLabelRects,0,mapLabelRects.Length);
            for(int buildingIndex=0;buildingIndex<MapBuildings.Length;buildingIndex++)
            {
                var building=MapBuildings[buildingIndex];
                Vector2 c=origin+new Vector2(building.centre.x,-building.centre.y)*size;
                if(!viewport.Contains(c))continue;
                float horizontal=Mathf.Max(8,building.size.x*size*.5f+6);
                Rect label=MapLandmarkLabelRect(viewport,c,horizontal,mapLabelWidths[buildingIndex]);
                float initialY=label.y;
                for(int attempt=0;attempt<5;attempt++)
                {
                    // Look above as well as below, especially near the bottom edge.
                    if(attempt>0)label.y=Mathf.Clamp(initialY+((attempt%2==1)?1:-1)*((attempt+1)/2)*(label.height+3),4,viewport.height-label.height-4);
                    bool overlap=false;
                    for(int i=0;i<buildingIndex;i++)if(mapLabelRects[i].width>0 && mapLabelRects[i].Overlaps(label)){overlap=true;break;}
                    if(!overlap)
                    {
                        mapLabelRects[buildingIndex]=label;
                        Box(label,Opacity(Ink,.88f));
                        Text(label.x+5,label.y,label.width-10,label.height,building.label,15,Ivory);
                        break;
                    }
                }
            }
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

