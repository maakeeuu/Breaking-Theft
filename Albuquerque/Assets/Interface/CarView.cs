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
        int lastHudRpm=-1;
        string hudRpmText;
        static bool BeyondPlot(Vector3 p)=>p.x< -6.25f || p.x>21.8f || p.z< -18f || p.z>20.75f;
        static bool BeyondNeighborhood(Vector3 p)=>!PiermontBounds.Contains(new Vector2(p.x,p.z));
        static bool UsesStreetMap(Vector3 p,bool occupied)=>occupied || BeyondPlot(p) || p.y>-.5f && p.z< -7.5f;
        bool StreetMap=>UsesStreetMap(MapPlayerPosition,MapDriving);

        readonly struct MapRoad
        {
            internal readonly float coordinate,start,end,width;
            internal readonly bool vertical,major,surveyed,course;
            internal readonly Vector2 a,b;
            internal MapRoad(float coordinate,float start,float end,float width,bool vertical,bool major,bool course=false)
            {
                this.coordinate=coordinate;this.start=start;this.end=end;this.width=width;
                this.vertical=vertical;this.major=major;surveyed=false;this.course=course;
                a=vertical?new Vector2(coordinate,start):new Vector2(start,coordinate);
                b=vertical?new Vector2(coordinate,end):new Vector2(end,coordinate);
            }
            internal MapRoad(Vector2 a,Vector2 b,float width)
            {
                this.a=a;this.b=b;this.width=width;surveyed=true;course=false;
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
            // These edges terminate on the apron. Through traffic and GPS
            // routes between unrelated addresses stay on public roads.
            for(int i=0;i<LaunchRamp.Sites.Length;i++)
            {
                var s=LaunchRamp.Sites[i];
                var e=LaunchRamp.Entry(i);
                if(i==0)roads.Add(new MapRoad(e.y,330,e.x,12,false,false,true));
                roads.Add(new MapRoad(e.y,e.x,s.Start-9,11,false,false,true));
                roads.Add(new MapRoad(e.x,e.y,e.y+(i==0?13.5f:33),9,true,false,true));
                roads.Add(new MapRoad(e.y+13.5f,e.x,s.Start+222,8,false,false,true));
                roads.Add(new MapRoad(s.Start+222,e.y,e.y+13.5f,11,true,false,true));
                roads.Add(new MapRoad(e.y,s.Start+61,s.Start+222,12,false,false,true));
            }
            return roads.ToArray();
        }
        // World-space placements are shared with the landmark spawners. The
        // parcel is for names and framing only. Surfaces use full plan geometry.
        enum PlaceKind { Home, School, Fuel, Service, Law, Diner, Sport, Salvage, Clothes, Ramp }
        readonly struct MapBuilding
        {
            internal readonly Vector2 centre,size,anchor,entry;
            internal readonly string label,layer;
            internal readonly PlaceKind kind;
            internal readonly float sheet;
            internal MapBuilding(Vector3 site,PlaceKind kind,string label,string layer,float sheet,
                float w,float h,float x,float z,float dx=0,float dz=0)
            {
                anchor=new Vector2(site.x,site.z);
                centre=anchor+new Vector2(dx,dz);entry=anchor+new Vector2(x,z);
                this.kind=kind;this.sheet=sheet;this.label=label;this.layer=layer;
                size=new Vector2(w,h);
            }
            internal bool Contains(Vector3 p)=>Mathf.Abs(p.x-centre.x)<=size.x*.5f && Mathf.Abs(p.z-centre.y)<=size.y*.5f;
        }
        const string SchoolMapLabel="Школа Уолтера";
        static readonly MapBuilding[] MapBuildings=BuildMapBuildings();
        static MapBuilding[] BuildMapBuildings()
        {
            var sites=new List<MapBuilding>{
                new(Vector3.zero,PlaceKind.Home,"Дом Уайтов",null,0,27.25f,36.15f,7.3f,-15,7.775f,2.425f),
                new(JesseHouseSite.Centre,PlaceKind.Home,"Дом Джесси","JesseHouse",64,37,27,-15,10,-5,-1.5f),
                new(CityBuildings.SchoolCentre,PlaceKind.School,SchoolMapLabel,"WalterSchool",128,79,96.8f,0,32.5f,3.5f,-13.4f),
                new(CityBuildings.CarWashCentre,PlaceKind.Service,"A1A Car Wash","A1ACarWash",96,76,38,-8,-14),
                new(CityBuildings.SaulOfficeCentre,PlaceKind.Law,"Офис Сола","SaulOffice",64,41.8f,30.7f,11,-14,0,-3.55f),
                new(CityBuildings.LosPollosCentre,PlaceKind.Diner,"Los Pollos Hermanos","LosPollos",64,46,44.8f,0,-14,0,5.4f),
                new(BloodCargoProps.Shop,PlaceKind.Sport,"Good Sport Dick","Sports",96,78,64,0,-31),
                new(BloodCargoProps.Yard,PlaceKind.Salvage,"South Valley Auto Salvage","Salvage",256,210,170,0,-85)
            };
            foreach(var s in LaunchRamp.Sites)
                sites.Add(new MapBuilding(s.World(),PlaceKind.Ramp,s.Name,null,0,541,37.5f,-251,0,-7.5f,8));
            for(int i=0;i<Outfitters.Sites.Length;i++)
                sites.Add(new MapBuilding(Outfitters.Sites[i],PlaceKind.Clothes,i==0?"Canyon · Пирмонт":"Canyon · Южная долина",
                    "Canyon",64,Outfitters.Width,Outfitters.Depth,8.2f,-16.8f));
            for(int i=0;i<FuelStations.SiteCount;i++)
            {
                sites.Add(new MapBuilding(FuelStations.CentreAt(i),PlaceKind.Fuel,"Sol Mesa","SolMesa",64,
                    FuelStations.LotHalfWidth*2f,FuelStations.LotHalfDepth*2f,0,-6));
            }
            return sites.ToArray();
        }
        static string MapBuildingAt(Vector3 p)
        {
            if(SchoolGround.OnLot(p))return SchoolMapLabel;
            foreach(var building in MapBuildings)
            {
                if(building.kind==PlaceKind.School || building.anchor==Vector2.zero)continue;
                if(building.Contains(p))return building.label;
            }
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
        static float StreetHudHeight(bool occupied,float speed)=>occupied?Mathf.Lerp(70f,220f,Mathf.Clamp01(Mathf.Abs(speed)/25f)):43f;

        static readonly (string action,string key)[] CarControls =
        {
            ("Сесть или выйти", "E"),
            ("Центральный замок снаружи", "U"),
            ("Ключ зажигания на стоянке", "F"),
            ("Газ", "W"),
            ("Тормоз и задний ход", "S"),
            ("Руль / раскачка на боку", "A / D"),
            ("Ручник", "Пробел"),
            ("Крен в полёте", "A / D"),
            ("Нос вниз / вверх", "Shift / Ctrl"),
            ("Разворот в полёте", "Пробел + A / D"),
            ("Камера", "C"),
            ("Взгляд назад", "Удерж. СКМ"),
            ("Фары", "L"),
            ("Поворотники", "Q  /  R"),
            ("Аварийка", "X"),
            ("Гудок", "B"),
            ("Телефон", "P / ↑"),
            ("Колонка пешком / подвоз", "E / держ. Y")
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
                float step=538f/CarControls.Length;
                float line=y+110+i*step;
                Box(x+20,line,width-40,1,Rule);
                Text(x+20,line,width-202,step-1,action,19,Ivory);
                Text(x+width-180,line,160,step-1,key,19,Gold,true,Right);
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
            Vector3 p=MapPlayerPosition;
            size=large?Mathf.Min(r.width/101,r.height/52)*zoom:r.height/StreetHudHeight(MapDriving,MapVelocity);
            // The local atlas stays in world space. Keep the tracking arrow centered
            // outside the old test strip as well, even at the 12.5 km map edges.
            Vector2 point=r.size*.5f;
            Vector2 pan=large?mapPan:Vector2.zero;
            Vector2 origin=point+new Vector2(-p.x+pan.x,p.z+pan.y)*size;
            var viewport=new Rect(Vector2.zero,r.size);
            GUI.BeginGroup(Pixels(r));
            // Use an axis-aligned UV crop for curved streets. The player
            // marker and vehicles are the only rotated quads on this map.
            Box(viewport,new Color32(30,44,41,large?(byte)245:(byte)224));
            foreach(var road in MapRoads)
            {
                if(road.surveyed || road.course)continue;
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
                if(viewport.Overlaps(rr)) Box(rr,road.major?new Color32(155,168,158,255):new Color32(142,158,150,255));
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
            bool districtVisible=DrawAtlasGround(viewport,origin,size);
            DrawJumpPlans(viewport,origin,size);
            float u=large?1.25f:.94f;
            if(size>.46f)
            {
                if(walker.Ducati && !walker.DucatiOccupied)
                    DrawParkedVehicle(viewport,origin,size,u,walker.Ducati.transform,true);
                if(Rv!=null && !Rv.Inside)
                    DrawParkedVehicle(viewport,origin,size,u,Rv.Root,false);
            }
            if(size>.46f)for(int i=0;i<walker.Vehicles.Count;i++)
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
            GUI.EndGroup();
            DrawRouteStroke(r,origin,size,large);
            GUI.BeginGroup(Pixels(r));
            DrawMapPlaces(viewport,origin,size,large);
            if(large && districtVisible)
            {
                Box(r.width-490,r.height-29,478,23,Opacity(Ink,.92f));
                Text(r.width-484,r.height-29,466,23,"© OpenStreetMap contributors · ODbL 1.0 · openstreetmap.org/copyright",13,Ivory);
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
        int fuelTenths=-1;
        string fuelText;

        void FuelGauge(float x,float y,double litres,bool empty)
        {
            int tenths=empty?0:Mathf.Clamp(Mathf.RoundToInt((float)(litres*10)),1,500);
            if(fuelTenths!=tenths)
            {
                fuelTenths=tenths;
                fuelText=tenths==0?"ПУСТО":$"{tenths/10},{tenths%10} л";
            }
            Color ink=litres<=5?Pink:litres<=10?Gold:Ivory;
            Box(x,y,259,1,Rule);
            // Silhouette of the pump, with a transparent reading window and side hose.
            Box(x+2,y+11,13,18,ink);
            Box(x+4,y+13,9,5,Ink);
            Box(x,y+29,17,2,ink);
            Box(x+15,y+20,3,2,ink);
            Box(x+17,y+20,2,7,ink);
            Box(x+17,y+26,6,2,ink);
            Box(x+21,y+15,2,12,ink);
            for(int i=0;i<4;i++)Box(x+17+i,y+11+i,3,3,ink);
            float cells=(float)(litres/FuelTank.Capacity)*10;
            for(int i=0;i<10;i++)
            {
                float start=x+36+i*15.3f;
                Box(start,y+17,13,8,Rule);
                float f=Mathf.Clamp01(cells-i);
                if(f>0)Box(start,y+17,Mathf.Max(1f,13*f),8,i==0 && litres>10?Gold:ink);
            }
            Text(x+188,y+3,71,35,fuelText,19,ink,true,Right);
        }

        int quoteCentilitres,quoteCash=-1,quoteBank,quoteDebt;
        bool quoteDelivery;
        string volumeText,paymentText,priceText,dispensedText,fillPercentText;
        int shownPercent=-1,shownCentilitres=-1;
        void FuelPrompt(float x,float y,FuelTank.Offer offer)
        {
            int volume=(int)System.Math.Round(offer.Volume*100);
            if(quoteCentilitres!=volume || quoteDelivery!=offer.Delivery || quoteCash!=offer.Cash ||
               quoteBank!=offer.Bank || quoteDebt!=offer.Debt)
            {
                quoteCentilitres=volume; quoteDelivery=offer.Delivery;
                quoteCash=offer.Cash; quoteBank=offer.Bank; quoteDebt=offer.Debt;
                volumeText=$"+{volume/100},{volume%100:00} л";
                paymentText=quoteCash>0?"Нал. "+Dollars(quoteCash):"";
                if(quoteBank>0)paymentText+=(paymentText.Length>0?"   ":"")+"Счёт "+Dollars(quoteBank);
                if(quoteDebt>0)paymentText+=(paymentText.Length>0?"   ":"")+"Долг "+Dollars(quoteDebt);
                if(offer.Total==0)paymentText="Из аванса на бензин";
                priceText=offer.Delivery?"Подвоз $5  +  бензин $0,65/л":"$0,65/л     К оплате  $"+offer.Total;
            }
            float progress=offer.Delivery?car.FuelProgress:walker.Fuel.Fraction;
            bool pumping=progress>0 && !offer.Delivery;
            if(pumping)
            {
                int percent=Mathf.RoundToInt(progress*100);
                if(percent!=shownPercent)
                {
                    shownPercent=percent;
                    fillPercentText="$0,65/л     "+percent+"%";
                }
                int dispensed=(int)System.Math.Round(offer.Volume*progress*100);
                if(dispensed!=shownCentilitres)
                {
                    shownCentilitres=dispensed;
                    dispensedText=$"{dispensed/100},{dispensed%100:00} л";
                }
            }
            var accent=offer.Debt>0?Gold:Lime;
            Box(x,y,291,102,Black);
            Box(x+16,y+14,26,26,accent);
            Text(x+16,y+13,26,26,offer.Delivery?"Y":"S",18,Ink,true,Centre);
            Text(x+51,y+9,148,34,offer.Delivery?(progress>0?"Не отпускайте":"Удерживайте"):"SOL MESA",18,Ivory,true);
            Text(x+183,y+8,92,35,pumping?dispensedText:volumeText,18,accent,true,Right);
            Text(x+16,y+41,260,26,pumping?fillPercentText:priceText,16,Muted);
            Text(x+16,y+65,260,27,paymentText,17,offer.Debt>0?Gold:Ivory,true);
            Box(x,y+98,291,4,Rule);
            if(progress>0)Box(x,y+98,291*progress,4,accent);
        }

        void DrawDashboard()
        {
            // The handset stays at its usual lower-right position. While it is
            // in use, park the instruments beside the minimap instead of behind it.
            float x=Phone.Open || Phone.Visible ? 370 : sw-354, y=sh-232;
            int speed=Mathf.RoundToInt(Mathf.Abs(car.Speed)*3.6f);
            Box(x,y,291,177,Black);
            FuelGauge(x+16,y+134,car.FuelLitres,car.OutOfFuel);
            Box(x+16,y+17,53,53,car.Handbrake?Gold:car.Running?Lime:Muted);
            Text(x+16,y+16,53,53,car.Gear,32,Ink,true,Centre);
            Text(x+73,y-5,135,86,HudNumber(speed),71,Ivory,true,Right);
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
            if(car.OnSide && !Phone.Open && !Phone.Visible)
            {
                Box(x,y-76,291,66,Black);
                Text(x,y-75,291,32,car.ReleaseSteering?"Отпустите руль":"A / D   Раскачать машину",19,Gold,true,Centre);
                Text(x,y-44,291,32,car.Rocking?"Удерживайте направление":"E   Выйти     F1   Ремонт",17,Ivory,true,Centre);
                return;
            }
            if(speed>1)return;
            if(!Phone.Open && !Phone.Visible && car.FuelOffer.Volume>0)
                FuelPrompt(x,y-158,car.FuelOffer);
            Box(x,y-48,291,38,Black);
            string hint=Phone.Open ? "P / Esc   Убрать телефон" : Phone.Visible ? "Телефон убирается" :
                car.FuelProgress>0 ? "Отпустите Y для отмены" :
                car.Cranking ? "Запуск двигателя…" :
                car.AtPump && car.FuelLitres<=49.99 && car.FuelOffer.Volume==0 ?
                    (car.World.Stations.CanReach(car)?"E   Выйти к колонке":"Встаньте левым боком") :
                car.OutOfFuel ? "Бак пуст     E   Выйти" :
                !car.Running && car.HasIgnitionKey ? "F   Запустить двигатель" :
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
