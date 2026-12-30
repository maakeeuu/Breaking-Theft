using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        // Only one chapter is offered at a time. This is a world position, not
        // the nearest road node, and the marker survives clearing a GPS route.
        readonly struct MissionPin
        {
            internal readonly string Letter,Title,Detail;
            internal readonly Vector2 Point;
            internal readonly bool Closed,Call;
            internal MissionPin(string letter,string title,string detail,Vector3 position,bool closed=false,bool call=false)
            {
                Letter=letter;Title=title;Detail=detail;
                Point=new Vector2(position.x,position.z);
                Closed=closed;Call=call;
            }
        }

        // The atlas offers chapters. The HUD only guides an accepted mission.
        bool TryMissionPin(out MissionPin pin,bool large=true)
        {
            pin=default;
            if(props==null || !cast || FilmPlaying)return false;
            if(cast.IsJesse && BloodActive)
            {
                // The invitation is a full-map pin. Once the call begins the
                // accepted objective also appears on the minimap.
                if(!large && bloodPhase==BloodPhase.RingPending)return false;
                Vector3 target=bloodPhase==BloodPhase.RingPending?JesseHouseSite.Centre:
                    bloodPhase is BloodPhase.NeedBat?bloodProps.ShopStand:
                    bloodPhase is BloodPhase.NeedModify?bloodProps.GarageBench:
                    bloodPhase is BloodPhase.Yard?bloodProps.Yard:
                    bloodProps.GarageBench;
                string detail=bloodPhase switch
                {
                    BloodPhase.RingPending=>"Дом Джесси   /   выйти во двор",
                    BloodPhase.NeedBat=>"Good Sport Dick   /   купить биту",
                    BloodPhase.NeedModify=>"Гараж Джесси   /   подготовить биту",
                    BloodPhase.Yard=>"Свалка   /   вернуть товар",
                    _=>"Гараж Джесси   /   оставить товар"
                };
                pin=new MissionPin("J","Кровный товар",detail,target);
                return true;
            }
            if(!large && (!OnJob && !SchoolActive || cast.IsJesse))return false;
            if(job==Job.Done)
            {
                if(!SchoolAvailable && !SchoolActive || schoolProps==null || !schoolProps.Ready)return false;
                var target=schoolPhase==SchoolPhase.AtDesk?schoolProps.PrepStand:
                    schoolPhase==SchoolPhase.TeachLesson?schoolProps.BoardStand:schoolProps.Exterior;
                string detail=schoolPhase switch
                {
                    SchoolPhase.AtDesk=>"Кабинет химии   /   Портфель на столе",
                    SchoolPhase.TeachLesson=>"Кабинет химии   /   Классная доска",
                    _=>cast.IsJesse?"За Уолтера   /   Школа   ·   "+SchoolHours:"Школа Уолтера   /   Главный вход   ·   "+SchoolHours
                };
                pin=new MissionPin("S",SchoolTitle,detail,target.position,SchoolAvailable && !SchoolOpen(Clock.Now));
                return true;
            }
            Vector3 spot;
            string action;
            switch(job)
            {
                case Job.Bill:
                    spot=props.Bill;
                    action=cast.IsJesse?"За Уолтера   /   Счёт на кухне дома Уайтов":
                        suspended?"Продолжить у счёта на кухне":"Дом Уайтов   /   Счёт на кухне";
                    break;
                case Job.Dial: spot=player.position;action="Позвоните Джесси";break;
                case Job.Parking: spot=JesseAtLot;action="Мойка A1A   /   Встреча с Джесси";break;
                case Job.Inspect:
                case Job.CloseTruck: spot=Tailgate;action="Мойка A1A   /   Задний борт El Camino";break;
                case Job.Trailer:
                    spot=CabinActive?Rv.Table:Rv.Entrance;
                    action=sealedOrder?"Автодом   /   Кейс на столе":"Автодом Джесси   /   Рабочий стол";
                    break;
                case Job.Load:
                case Job.Secure: spot=Trunk;action="Mesa   /   Багажник";break;
                case Job.Deliver: spot=DeliverySpace;action="Торговый ряд   /   Доставка";break;
                case Job.Carry: spot=Delivery;action="Торговый ряд   /   Передача Джесси";break;
                case Job.Home: spot=props.Bill;action="Дом Уайтов   /   Вернитесь на кухню";break;
                default: return false;
            }
            pin=new MissionPin("J",JobTitle,action,spot,call:job==Job.Dial);
            return true;
        }

        static Rect MissionRouteButton(Rect r)=>new(r.xMax-250,r.yMax+10,230,46);
        static Color PinColor(MissionPin pin)=>pin.Closed?new Color32(222,221,202,255):Gold;
        bool viewingMissionRoute;
        int shownMissionMetres=-1;
        string missionDistance;

        bool MissionRouted(MissionPin pin)=>navigationHasTarget && !navigationArrived &&
            (navigationRawTarget-pin.Point).sqrMagnitude<.01f;

        // Fit the untravelled polyline as well as both endpoints. The school
        // entrance lies well beyond the nearest road in the navigation graph.
        void FrameMissionRoute(Rect r,Vector2 from,Vector2 to)
        {
            var min=Vector2.Min(from,to);
            var max=Vector2.Max(from,to);
            if(navigationRoute!=null)
            {
                for(int i=navigationProgressSegment+1;i<navigationRoute.Count;i++)
                {
                    min=Vector2.Min(min,navigationRoute[i]);
                    max=Vector2.Max(max,navigationRoute[i]);
                }
            }
            var pad=new Vector2(188,108);
            var extent=max-min;
            float fit=Mathf.Min((r.width-2*pad.x)/Mathf.Max(1,extent.x),
                (r.height-2*pad.y)/Mathf.Max(1,extent.y));
            zoom=Mathf.Min(.33f,fit/StreetBaseSize(r));
            var centre=(min+max)*.5f;
            mapPan=new Vector2(from.x-centre.x,centre.y-from.y);
            viewingMissionRoute=true;
        }

        // Local floor plans and the world atlas use different origins. Keep
        // the pin in the safe inset and leave room for the actor arrow when
        // the two coincide (particularly at city scale).
        Vector2 MissionAnchor(Rect r,bool large,float size,MissionPin pin,out bool outside)
        {
            bool street=StreetMapFor(large);
            Vector2 origin=MapBaseCentre(r,size,street);
            Vector2 c=r.center+(large?mapPan*size:Vector2.zero);
            Vector2 Project(Vector2 p)=>c+new Vector2(p.x-origin.x,origin.y-p.y)*size;
            var target=Project(pin.Point);
            Vector3 pos=MapPlayerPosition;
            var actor=Project(new Vector2(pos.x,pos.z));
            float inset=large?39:28;
            var half=r.size*.5f-Vector2.one*inset;
            var diff=target-r.center;
            float ratio=Mathf.Max(Mathf.Abs(diff.x)/half.x,Mathf.Abs(diff.y)/half.y);
            outside=ratio>1;
            if(outside)target=r.center+diff/ratio;
            float spacing=large?58:36;
            if((target-actor).sqrMagnitude<spacing*spacing)
            {
                var d=(target-actor).sqrMagnitude>4?(target-actor).normalized:Vector2.up*-1;
                Vector2 proposed=actor+d*spacing;
                if(Mathf.Abs(proposed.x-r.center.x)>half.x || Mathf.Abs(proposed.y-r.center.y)>half.y)
                    proposed=actor+new Vector2(actor.x<r.center.x?spacing:-spacing,0);
                target=proposed;
            }
            if(large)
            {
                if(target.x<r.x+306 && target.y<r.y+99)target.y=r.y+99;
                if(target.x>r.xMax-210 && target.y<r.y+90)target.y=r.y+90;
                if(target.x<r.x+172 && target.y>r.yMax-103)target.y=r.yMax-103;
            }
            return new Vector2(Mathf.Clamp(target.x,r.xMin+inset,r.xMax-inset),
                Mathf.Clamp(target.y,r.yMin+inset,r.yMax-inset));
        }

        bool SelectMissionPin(Rect r,Vector2 cursor,bool shortcut)
        {
            if(!TryMissionPin(out var pin) || pin.Call)return false;
            if(!shortcut && !MissionRouteButton(r).Contains(cursor))
            {
                if(!r.Contains(cursor))return false;
                var anchor=MissionAnchor(r,true,MapViewSize(r,StreetMapFor(true)),pin,out _);
                if((cursor-anchor).sqrMagnitude>26*26)return false;
            }
            mapDragging=false;
            bool house=!StreetMap && HousePlan.MapBounds(player.position).Contains(pin.Point);
            mapCityOverride=!house && !StreetMap;
            mapOverview=false;
            bool wasRouted=MissionRouted(pin);
            var source=new Vector2(MapPlayerPosition.x,MapPlayerPosition.z);
            bool distant=!house && (source-pin.Point).sqrMagnitude>12*12;
            if(distant && !wasRouted)SetNavigationDestination(source,pin.Point);
            if(distant && (!wasRouted || !viewingMissionRoute))
                FrameMissionRoute(r,source,pin.Point);
            else
            {
                viewingMissionRoute=false;
                zoom=house?1.45f:.32f;
                float size=MapViewSize(r,!house);
                var centre=MapBaseCentre(r,size,!house);
                mapPan=ClampMapPan(r,size,new Vector2(centre.x-pin.Point.x,pin.Point.y-centre.y));
            }
            cues.Tick();
            return true;
        }

        void MissionDisc(Vector2 at,float radius,Color ink)
        {
            GUI.color=Color.white;
            GUI.DrawTexture(Pixels(new Rect(at.x-radius,at.y-radius,2*radius,2*radius)),
                Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,ink,0,radius*scale);
        }

        void PinBadge(MissionPin pin,Vector2 centre,bool large,bool hot)
        {
            float radius=large?22:14;
            var colour=hot?Ivory:PinColor(pin);
            MissionDisc(centre+Vector2.up*2,radius+1,Opacity(Color.black,.48f));
            MissionDisc(centre,radius,Ink);
            MissionDisc(centre,radius-(large?3:2),colour);
            Text(centre.x-radius,centre.y-radius-1,radius*2,radius*2,pin.Letter,large?31:20,Ink,true,Centre);
            if(!pin.Closed)return;
            var clock=centre+Vector2.one*radius*.7f;
            float c=large?9:6;
            MissionDisc(clock,c+1,Ivory);
            MissionDisc(clock,c,Ink);
            Box(clock.x-1,clock.y-c*.72f,2,c*.72f+1,Ivory);
            Box(clock.x,clock.y-1,c*.57f,2,Ivory);
        }

        void DrawMissionPin(Rect r,bool large,float size)
        {
            if(!TryMissionPin(out var pin,large) || pin.Call)return;
            var at=MissionAnchor(r,large,size,pin,out bool outside);
            if(outside && !large && !StreetMap)DrawOffsiteDistance(r,pin,at);
            bool hot=large && ((mouse-at).sqrMagnitude<26*26 || MissionRouteButton(r).Contains(mouse));
            PinBadge(pin,at,large,hot);
        }

        void DrawOffsiteDistance(Rect r,MissionPin pin,Vector2 at)
        {
            float metres=(new Vector2(player.position.x,player.position.z)-pin.Point).magnitude;
            if(metres<40)return;
            int value=metres<1000?Mathf.RoundToInt(metres):Mathf.RoundToInt(metres/100)*100;
            if(value!=shownMissionMetres)
            {
                shownMissionMetres=value;
                missionDistance=value<1000?value+" м":value/1000+","+(value/100)%10+" км";
            }
            float x=at.x+91<r.xMax?at.x+21:at.x-87;
            Box(x,at.y-12,66,24,Black);
            Text(x,at.y-13,66,24,missionDistance,16,Ivory,true,Centre);
        }

        bool DrawMissionLegend(Rect r)
        {
            if(!TryMissionPin(out var pin))return false;
            var button=MissionRouteButton(r);
            bool hot=!pin.Call && button.Contains(mouse);
            PinBadge(pin,new Vector2(r.x+40,r.yMax+33),true,hot);
            Text(r.x+78,r.yMax,279,66,pin.Title,27,Ivory,true);
            Box(r.x+355,r.yMax+16,2,34,Rule);
            Text(r.x+380,r.yMax,r.width-644,66,pin.Detail,21,pin.Closed?Gold:Ivory);
            if(!pin.Call)
            {
                Box(button,hot?Ivory:Opacity(Ivory,.12f));
                bool close=(new Vector2(MapPlayerPosition.x,MapPlayerPosition.z)-pin.Point).sqrMagnitude<=144 ||
                    !StreetMap && HousePlan.MapBounds(player.position).Contains(pin.Point);
                string text=close?"R   Показать":!MissionRouted(pin)?"R   Проложить путь":
                    viewingMissionRoute?"R   К месту задания":"R   Весь маршрут";
                Text(button.x,button.y,button.width,button.height,text,20,hot?Ink:Gold,true,Centre);
            }
            return true;
        }
    }
}
