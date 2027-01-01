using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        bool MapDriving=>car?.Occupied==true || walker && (walker.DucatiOccupied || walker.Rv?.Driving==true);
        float MapVelocity=>walker.Rv?.Driving==true?walker.Rv.Drive.Speed:walker.DucatiOccupied?walker.Ducati.Speed:car.Speed;
        Vector3 MapPlayerPosition=>car?.Occupied==true?car.Position:
            walker && walker.Rv?.Driving==true?walker.Rv.Root.position:
            walker && walker.DucatiOccupied?walker.Ducati.transform.position:player.position;
        float MapHeading=>car.Occupied?car.Heading:walker.Rv?.Driving==true?walker.Rv.Root.eulerAngles.y:
            walker.DucatiOccupied?walker.Ducati.transform.eulerAngles.y:player.eulerAngles.y;

        Texture2D districtSheet;
        readonly Texture2D[] atlasSheets=new Texture2D[MapBuildings.Length];
        readonly Texture2D[] siteIcons=new Texture2D[(int)PlaceKind.Ramp+1];
        readonly Rect[] siteHits=new Rect[MapBuildings.Length];
        readonly string[] placeDistances=new string[MapBuildings.Length];
        static readonly string[] categories={"Все","Дома","Места","Авто","АЗС"};
        readonly int[] placesByDistance=new int[MapBuildings.Length];
        readonly float[] travelMetres=new float[MapBuildings.Length];
        int placeGroup,placeOffset;
        bool placeIndex;
        int selectedPlace=-1;
        static Vector2 PlanPoint(Vector2 origin,Vector2 world,float size)=>origin+new Vector2(world.x,-world.y)*size;

        void PrepareAtlas()
        {
            districtSheet=Resources.Load<Texture2D>("StreetAtlas/Piermont");
            for(int i=0;i<atlasSheets.Length;i++)
                if(MapBuildings[i].layer!=null)atlasSheets[i]=Resources.Load<Texture2D>("StreetAtlas/"+MapBuildings[i].layer);
            for(int i=0;i<siteIcons.Length;i++)siteIcons[i]=DrawSiteGlyph((PlaceKind)i);
        }
        void ReleaseAtlas()
        {
            foreach(var icon in siteIcons)if(icon)Destroy(icon);
        }

        // Source and destination are intersected before they reach IMGUI. This
        // is also valid for an extreme close-up at a fractional screen scale.
        static bool CropSheet(Rect viewport,Vector2 centre,float extent,out Rect dest,out Rect uv)
        {
            Vector2 start=centre-Vector2.one*(extent*.5f);
            var low=Vector2.Max(start,viewport.min);
            var high=Vector2.Min(start+Vector2.one*extent,viewport.max);
            dest=Rect.MinMaxRect(low.x,low.y,high.x,high.y);
            uv=default;
            if(extent<1 || high.x<=low.x || high.y<=low.y)return false;
            uv=new Rect((low.x-start.x)/extent,1-(high.y-start.y)/extent,dest.width/extent,dest.height/extent);
            return true;
        }

        bool DrawAtlasGround(Rect viewport,Vector2 origin,float size)
        {
            GUI.color=Color.white;
            bool area=CropSheet(viewport,origin,2*PiermontDistrict.Extent*size,out var dest,out var uv);
            if(area && districtSheet)GUI.DrawTextureWithTexCoords(Pixels(dest),districtSheet,uv);
            for(int i=0;i<atlasSheets.Length;i++)
            {
                var place=MapBuildings[i];
                if(atlasSheets[i] && CropSheet(viewport,PlanPoint(origin,place.anchor,size),place.sheet*size,out dest,out uv))
                    GUI.DrawTextureWithTexCoords(Pixels(dest),atlasSheets[i],uv);
            }
            return area;
        }

        // Anti-aliased cartographic symbols in a common 24-unit square.
        // Generate once, using the same artwork for the legend and the street.
        static Texture2D DrawSiteGlyph(PlaceKind kind)
        {
            const int n=64;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){name="Place "+kind,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[n*n];
            void Stroke(float ax,float ay,float bx,float by,float weight=2)
            {
                var a=new Vector2(ax,ay);var d=new Vector2(bx,by)-a;
                float norm=1/Mathf.Max(.001f,d.sqrMagnitude);
                for(int y=0;y<n;y++)
                for(int x=0;x<n;x++)
                {
                    Vector2 v=new Vector2((x+.5f)*24/n,24-(y+.5f)*24/n)-a;
                    float dist=(v-d*Mathf.Clamp01(Vector2.Dot(d,v)*norm)).magnitude;
                    byte alpha=(byte)(255*Mathf.Clamp01((weight*.5f-dist)*n/24+.5f));
                    if(alpha>pixels[y*n+x].a)pixels[y*n+x]=new Color32(255,255,255,alpha);
                }
            }
            void Path(params float[] p)
            {
                for(int k=2;k<p.Length;k+=2)Stroke(p[k-2],p[k-1],p[k],p[k+1]);
            }
            switch(kind)
            {
                case PlaceKind.Home:
                    Path(2,11,12,3,22,11);Path(5,9,5,20,10,20,10,14,14,14,14,20,19,20,19,9);break;
                case PlaceKind.School:
                    Path(1,9,12,4,23,9,12,14,1,9);Path(5,11,5,17,12,20,19,17,19,11);Stroke(22,10,22,16);break;
                case PlaceKind.Fuel:
                    Path(5,20,5,4,14,4,14,20);Stroke(3,20,16,20);Stroke(6,11,13,11);Path(14,13,17,13,17,18,20,18,20,8,17,5);break;
                case PlaceKind.Service:
                    Path(3,17,3,12,6,6,18,6,21,12,21,17,3,17);Stroke(4,11,20,11);
                    for(int i=5;i<=19;i+=14){Stroke(i,17,i,19,3);Stroke(i,14,i+1,14);}break;
                case PlaceKind.Law:
                    Stroke(12,3,12,20);Stroke(6,20,18,20);Stroke(4,6,20,6);
                    for(int i=6;i<=18;i+=12)Path(i,6,i-4,14,i+4,14,i,6);break;
                case PlaceKind.Sport:
                    Path(4,18,17,3,21,7,6,20);Stroke(3,17,7,21);Stroke(17,17,17,17,6);break;
                case PlaceKind.Diner:
                    Path(4,3,4,10,10,10,10,3);Stroke(7,3,7,21);Path(18,21,18,3,15,7,15,13,18,13);break;
                case PlaceKind.Ramp:
                    Path(3,19,21,19,21,9,3,19);Path(4,12,15,4,11,4);Stroke(15,4,14,8);break;
                case PlaceKind.Clothes:
                    Path(8,4,5,5,2,10,6,12,7,10,7,20,17,20,17,10,18,12,22,10,19,5,16,4,14,7,10,7,8,4);break;
                default:
                    Path(4,19,10,13,10,8,15,3,15,8,17,10,22,10,17,15,12,15,6,21,4,19);break;
            }
            tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
        }

        static Color PlaceHue(PlaceKind k)=>k switch{
            PlaceKind.Fuel=>new Color32(121,205,202,255),
            PlaceKind.Home=>new Color32(178,215,146,255),
            _=>new Color32(225,219,192,255)
        };
        void DrawParkedVehicle(Rect viewport,Vector2 origin,float size,float u,Transform vehicle,bool bike)
        {
            var p=vehicle.position;
            Vector2 point=PlanPoint(origin,new Vector2(p.x,p.z),size);
            float yaw=vehicle.eulerAngles.y;
            if(!TryMapMarkerAnchor(viewport,point,(bike?24:34)*u,yaw,scale,out var at))return;
            var prior=GUI.matrix;
            GUIUtility.RotateAroundPivot(yaw,at*scale);
            void Stroke(float x,float y,float w,float h,Color ink)=>Box(at.x+x*u,at.y+y*u,w*u,h*u,ink);
            if(bike)
            {
                Stroke(-3,-12,6,24,Ink);Stroke(-8,-7,16,5,Ink);Stroke(-5,-4,10,12,Ink);
                Stroke(-1.5f,-10,3,20,Ivory);Stroke(-6,-6,12,2,Ivory);Stroke(-3,-3,6,9,Gold);
            }
            else
            {
                Stroke(-8,-17,16,34,Ink);Stroke(-6,-15,12,30,Ivory);Stroke(-5,-12,10,4,Ink);
                Stroke(-3,-4,6,5,Ink);Stroke(-3,6,6,5,Ink);
            }
            GUI.matrix=prior;
        }
        static Rect PlaceToggle(Rect r)=>new(r.x+22,r.y+80,167,37);
        static Rect PlaceRow(Rect r,int i)=>new(r.x+22,r.y+152+i*34,325,34);
        static Rect CategoryButton(Rect r,int i)=>new(r.x+22+i*65,r.y+117,65,35);
        static int VisiblePlaces(Rect r)=>Mathf.Max(1,Mathf.FloorToInt((r.height-196)/34));
        int FilteredPlaces()
        {
            int total=0;
            foreach(var place in MapBuildings)if(InGroup(place.kind))total++;
            return total;
        }
        bool ScrollPlaces(Rect r,int delta)
        {
            if(!placeIndex)return false;
            int limit=Mathf.Max(0,FilteredPlaces()-VisiblePlaces(r));
            int next=Mathf.Clamp(placeOffset+delta,0,limit);
            if(next!=placeOffset){placeOffset=next;cues.Tick();}
            return limit>0;
        }
        bool InGroup(PlaceKind kind)=>placeGroup==0 || placeGroup==(kind switch {
            PlaceKind.Home=>1,PlaceKind.Fuel=>4,PlaceKind.Ramp or PlaceKind.Service or PlaceKind.Salvage=>3,_=>2
        });
        static string MapDistance(float distance)
        {
            int m=Mathf.Max(0,Mathf.RoundToInt(distance));
            return m<1000?m+" м":(m/1000f).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture).Replace('.',',')+" км";
        }
        void TogglePlaceIndex()
        {
            placeIndex=!placeIndex;mapDragging=false;
            if(placeIndex)
            {
                var p=MapPlayerPosition;var here=new Vector2(p.x,p.z);
                placeOffset=placeGroup=0;
                for(int i=0;i<MapBuildings.Length;i++)
                {
                    var end=MapBuildings[i].entry;
                    var route=BuildNavigationRoute(here,end);
                    float metres=float.PositiveInfinity;
                    if(route!=null && route.Count>0)
                    {
                        metres=(route[0]-here).magnitude+(route[^1]-end).magnitude;
                        for(int j=1;j<route.Count;j++)metres+=Vector2.Distance(route[j-1],route[j]);
                    }
                    travelMetres[i]=metres;placesByDistance[i]=i;
                    placeDistances[i]=float.IsInfinity(metres)?"—":MapDistance(metres);
                }
                System.Array.Sort(placesByDistance,(a,b)=>travelMetres[a].CompareTo(travelMetres[b]));
                if(!StreetMapFor(true)){mapCityOverride=true;FitMapOverview(MapViewportRect());}
            }
            cues.Tick();
        }

        void FocusPlace(int i,Rect r)
        {
            var site=MapBuildings[i];
            placeIndex=false;mapCityOverride=!StreetMap;mapOverview=false;mapDragging=false;
            selectedPlace=i;
            var p=MapPlayerPosition;
            Vector2 from=new(p.x,p.z);
            SetNavigationDestination(from,site.entry);
            float fit=Mathf.Min((r.width-160)/(site.size.x+34),(r.height-98)/(site.size.y+34));
            zoom=Mathf.Min(.85f,fit/StreetBaseSize(r));
            // Keep the fixed crosshair off the destination icon and its label.
            mapPan=ClampMapPan(r,MapViewSize(r,true),new Vector2(from.x-site.centre.x,
                site.centre.y-from.y-45/MapViewSize(r,true)));
            cues.Tick();
        }

        bool ChoosePlace(Rect r,Vector2 at,bool click,bool alternate,bool toggle)
        {
            Rect button=PlaceToggle(r);
            if(placeIndex)button.width=325;
            if(toggle || click && button.Contains(at)){TogglePlaceIndex();return true;}
            if(!r.Contains(at) || !click && !alternate)return false;
            if(placeIndex)
            {
                for(int i=0;i<categories.Length;i++)
                    if(CategoryButton(r,i).Contains(at)){placeGroup=i;placeOffset=0;cues.Tick();return true;}
                int line=-placeOffset,visible=VisiblePlaces(r);
                foreach(int i in placesByDistance)
                {
                    if(!InGroup(MapBuildings[i].kind))continue;
                    if(line>=0 && line<visible && PlaceRow(r,line).Contains(at)){FocusPlace(i,r);return true;}
                    line++;
                }
                var pages=PlaceRow(r,visible);
                if(pages.Contains(at) && ScrollPlaces(r,at.x<pages.center.x?-visible:visible))return true;
                placeIndex=false;
            }
            if(!StreetMapFor(true))return false;
            if(alternate)
            {
                var p=MapPlayerPosition;lastMapSize=MapViewSize(r,true);
                selectedPlace=-1;var delta=at-r.center;
                SetNavigationDestination(new Vector2(p.x,p.z),MapWorldAtMouse(r,false)+new Vector2(delta.x,-delta.y)/lastMapSize);
                cues.Tick();return true;
            }
            // Job button has priority over a POI on the same doorway.
            if(TryMissionPin(out var pin) && !pin.Call &&
                (at-MissionAnchor(r,true,MapViewSize(r,true),pin,out _)).sqrMagnitude<26*26)return false;
            at-=r.position;
            for(int i=0;i<MapBuildings.Length;i++)
                if(siteHits[i].Contains(at)||mapLabelRects[i].Contains(at)){FocusPlace(i,r);return true;}
            return false;
        }
        void DrawPlaceIndex(Rect r)
        {
            var button=PlaceToggle(r);
            if(placeIndex)button.width=325;
            Box(button,placeIndex || button.Contains(mouse)?Ivory:Black);
            var ink=placeIndex || button.Contains(mouse)?Ink:Ivory;
            Text(button.x+12,button.y,button.width-20,button.height,placeIndex?"G    Закрыть список":"G    Все места",19,ink,true);
            if(!placeIndex)return;
            for(int i=0;i<categories.Length;i++)
            {
                Rect tab=CategoryButton(r,i);
                bool active=placeGroup==i;
                Box(tab,active?Lime:tab.Contains(mouse)?Muted:Ink);
                Text(tab.x,tab.y,tab.width,tab.height,categories[i],16,active?Ink:Ivory,true,Centre);
            }
            int slot=-placeOffset,visible=VisiblePlaces(r);
            foreach(int i in placesByDistance)
            {
                var site=MapBuildings[i];
                if(!InGroup(site.kind))continue;
                if(slot<0){slot++;continue;}
                if(slot>=visible)break;
                Rect row=PlaceRow(r,slot++);
                bool hot=row.Contains(mouse);
                Color line=hot?Ink:PlaceHue(site.kind);
                Box(row,hot?Ivory:i==selectedPlace?new Color32(50,84,66,255):new Color32(20,33,30,251));
                Box(new Rect(row.x+9,row.y+7,20,20),line,siteIcons[(int)site.kind]);
                Text(row.x+37,row.y,208,34,site.label,15,hot?Ink:Ivory);
                Text(row.x+245,row.y,70,34,placeDistances[i],15,hot?Ink:Muted,false,Right);
            }
            int total=FilteredPlaces();
            if(total>visible)
            {
                var row=PlaceRow(r,visible);
                Box(row,Ink);
                Text(row.x+10,row.y,70,34,"‹  Назад",15,placeOffset>0?Ivory:Muted);
                Text(row.x+79,row.y,167,34,(placeOffset+1)+"–"+(placeOffset+visible)+" из "+total,15,Muted,false,Centre);
                Text(row.x+243,row.y,72,34,"Далее  ›",15,placeOffset+visible<total?Ivory:Muted,false,Right);
            }
        }

        void DrawMapPlaces(Rect viewport,Vector2 origin,float size,bool large)
        {
            if(large && mapLabelMeasureScale!=scale)
            {
                style.font=sans;style.fontSize=Mathf.Max(9,Mathf.RoundToInt(16*scale));
                for(int i=0;i<MapBuildings.Length;i++)
                    mapLabelWidths[i]=style.CalcSize(new GUIContent(MapBuildings[i].label)).x/scale;
                mapLabelMeasureScale=scale;
            }
            System.Array.Clear(siteHits,0,siteHits.Length);
            System.Array.Clear(mapLabelRects,0,mapLabelRects.Length);
            Rect missionArea=default;
            if(TryMissionPin(out var pin,large) && !pin.Call)
            {
                var at=MissionAnchor(viewport,large,size,pin,out _);
                missionArea=new Rect(at.x-30,at.y-30,60,60);
            }
            var actor=viewport.center+(large?mapPan*size:Vector2.zero);
            float margin=large?35:20;
            Rect playerArea=new(actor.x-margin,actor.y-margin,margin*2,margin*2);
            var pointer=mouse-MapViewportRect().position;
            for(int i=0;i<MapBuildings.Length;i++)
            {
                var site=MapBuildings[i];
                var c=PlanPoint(origin,site.centre,size);
                if(!viewport.Contains(c))continue;
                bool compact=size<.3f;
                bool selected=navigationHasTarget && (navigationRawTarget-site.entry).sqrMagnitude<.1f;
                int radius=large?(compact?3:15):10;
                Rect hit=new(c.x-radius,c.y-radius,radius*2,radius*2);
                if(large && (hit.xMin<293 && hit.yMin<121 || hit.xMax>viewport.width-195 && hit.yMin<65))continue;
                bool hidden=missionArea.Overlaps(hit)||playerArea.Overlaps(hit);
                if(!hidden)
                {
                    siteHits[i]=hit;
                    bool highlight=selected || large&&hit.Contains(pointer);
                    MissionDisc(c,radius+1,Ink);
                    MissionDisc(c,radius,highlight?Gold:PlaceHue(site.kind));
                    if(!compact)Box(new Rect(c.x-radius*.69f,c.y-radius*.69f,radius*1.38f,radius*1.38f),Ink,siteIcons[(int)site.kind]);
                }
                if(!large)continue;
                float w=mapLabelWidths[i]+19,h=28;
                float inset=hidden?54:radius+7;
                bool preferLeft=compact && (site.kind==PlaceKind.Diner ||
                    site.kind==PlaceKind.Fuel && site.anchor.x> -12000 || site.kind==PlaceKind.Ramp);
                float start=(!preferLeft || c.x-w-inset<5) && c.x+inset+w<viewport.xMax-5?c.x+inset:c.x-w-inset;
                float x=Mathf.Clamp(start,5,viewport.width-w-5);
                for(int attempt=0;attempt<13;attempt++)
                {
                    float y=c.y-h*.5f+(attempt%2==1?-1:1)*((attempt+1)/2)*(h+3);
                    Rect label=new(x,y,w,h);
                    if(y<5 || label.yMax>viewport.yMax-6 || label.Overlaps(playerArea) || label.Overlaps(missionArea) ||
                        x<294 && y<122 || label.xMax>viewport.xMax-173 && y<67 ||
                        x<183 && label.yMax>viewport.yMax-77 || label.xMax>viewport.xMax-491 && label.yMax>viewport.yMax-32)continue;
                    bool overlap=false;
                    for(int j=0;j<MapBuildings.Length;j++)
                    {
                        if(j<i && mapLabelRects[j].Overlaps(label)){overlap=true;break;}
                        var other=PlanPoint(origin,MapBuildings[j].centre,size);
                        if(j!=i && label.Overlaps(new Rect(other.x-radius-2,other.y-radius-2,radius*2+4,radius*2+4))){overlap=true;break;}
                    }
                    if(overlap)continue;
                    mapLabelRects[i]=label;
                    bool hot=label.Contains(pointer) || siteHits[i].Contains(pointer);
                    if(attempt>0 && !hidden)
                    {
                        float leadX=x>c.x?x-3:x+w+3;
                        var tint=Opacity(PlaceHue(site.kind),.7f);
                        Box(leadX,Mathf.Min(c.y,label.center.y),1,Mathf.Abs(label.center.y-c.y)+1,tint);
                        float from=c.x+(leadX>c.x?radius:-radius);
                        Box(Mathf.Min(from,leadX),c.y,Mathf.Abs(from-leadX),1,tint);
                    }
                    Box(label,hot?Ivory:Opacity(Ink,.94f));Box(x,y,3,h,selected?Gold:PlaceHue(site.kind));
                    Text(x+9,y,w-12,h,site.label,16,hot?Ink:selected?Gold:Ivory);
                    break;
                }
            }
        }

        void DrawAtlasLegend(Rect r)
        {
            if(DrawMissionLegend(r))return;
            Vector2 centre=MapWorldAtMouse(r,false);
            Vector3 at=new(centre.x,0,centre.y);
            string title=MapBuildingAt(at);
            if(!BeyondPlot(at))title="Дом Уайтов";
            if(!StreetMapFor(true))title=Location;
            bool trip=navigationHasTarget && selectedPlace>=0;
            if(trip)title=MapBuildings[selectedPlace].label;
            float x=r.x,y=r.yMax;
            Text(x+23,y,460,66,title??(BeyondNeighborhood(at)?"Окрестности Альбукерке":"Лома-дель-Рей"),27,Ivory,true);
            if(navigationHasTarget)
            {
                var p=MapPlayerPosition;
                NextManeuver(new Vector2(p.x,p.z),out _,out float remaining);
                int metres=Mathf.RoundToInt(remaining);
                if(lastTotal!=metres){lastTotal=metres;totalText=MapDistance(metres);}
                Text(x+491,y,r.width-830,66,"До цели   "+totalText,21,Gold,true);
            }
            else Text(x+491,y,r.width-830,66,mapOverview?"Карта города":!BeyondPlot(at)?"308 Negra Arroyo Lane":"Альбукерке",21,Muted);
            Text(r.xMax-335,y,313,66,Location,22,Lime,true,Right);
        }
    }
}
