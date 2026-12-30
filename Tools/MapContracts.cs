// Standalone contracts for actual map source. Only engine-facing UI/game dependencies
// not exercised by these mathematical tests are supplied by the test partial below.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ABQ
{
    // Pure map queries must never instantiate a live site or its physical stairs.
    internal static class JesseTreadSupport
    {
        internal static void Install(Transform site) => throw new System.InvalidOperationException("Map contracts attempted a live scene install");
    }
    public sealed partial class PauseMenu
    {
        Transform player = null;
        Cast cast = new();
        float zoom = 1, scale = 1, sw = 1920, sh = 1080, left = 200, top = 74, span = 1520, lastMapSize;
        Vector2 mapPan, mouse, mapDragLast;
        bool mapDragging,lastMapLarge;
        int tab;
        string room;
        float enteredAt,timeInRoom;
        MenuAudio cues = new MenuAudio();
        Texture2D map, wing;
        GUIStyle style; Font sans;
        HandsetStub Phone = new HandsetStub();
        static readonly Color Ink=Color.black, Ivory=new Color32(249,246,228,255), Muted=Color.gray,
            Gold=Color.yellow, Lime=Color.green, Black=Color.black, Rule=Color.gray, Pink=Color.red;
        static readonly TextAnchor Right=TextAnchor.MiddleRight, Centre=TextAnchor.MiddleCenter;
        static Color Opacity(Color c,float a){c.a*=a;return c;}
        static bool Hit(KeyCode key)=>false;
        Rect Pixels(Rect r)=>r;
        void Box(Rect r,Color c,Texture2D t=null){}
        void Box(float x,float y,float w,float h,Color c){}
        void Text(float x,float y,float w,float h,string s,float size,Color c,bool title=false,TextAnchor anchor=TextAnchor.MiddleLeft){}
        internal List<Vector2> ContractRoute(Vector2 from,Vector2 to)=>BuildNavigationRoute(from,to);
        internal void ContractResetGraph(){navigationGraphBuilt=false;navigationNodes.Clear();navigationEdges.Clear();}
        internal List<Vector2> ContractSetRoute(Vector2 from,Vector2 to){SetNavigationDestination(from,to);return navigationRoute;}
        internal (float distance,Vector2 point,int segment) ContractProgress(Vector2 current){RefreshNavigationProgress(current);return(navigationProgressDistance,navigationProgressPoint,navigationProgressSegment);}
        internal List<Vector2> ContractActiveRoute=>navigationRoute;
        internal bool ContractHasTarget=>navigationHasTarget;
        internal Vector2 ContractTarget=>navigationRawTarget;
        internal void ContractHeroRelocate(Vector2 current,bool jesse,bool switching)=>RelocateNavigation(current,jesse,switching);
    }
    sealed class Walk {internal Car Car; internal IReadOnlyList<Car> Vehicles;}
    sealed class Cast {internal bool IsJesse;}
    sealed class MenuAudio {internal void Back(){} internal void Tick(){}}
    sealed class HandsetStub {internal bool Open,Visible;}
    sealed class Car
    {
        internal bool Occupied,Handbrake,Running,Lights,LeftBlink,RightBlink,Cranking,IsJesse;
        internal Vector3 Position; internal float Heading,Speed,Rpm; internal string Gear="N";
    }
    static class MapContracts
    {
        static void Check(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        static void Near(float actual,float expected,float eps=.01f){Check(Math.Abs(actual-expected)<=eps,$"expected {expected}, got {actual}");}
        static float Distance(List<Vector2> points){Check(points!=null,"expected a route, got null");float n=0;for(int i=1;i<points.Count;i++)n+=Vector2.Distance(points[i-1],points[i]);return n;}
        static (bool visible,int first,int last) DashRange(float cross,float min,float length,float crossSize,float alongSize,float scale)
        {
            var method=typeof(PauseMenu).GetMethod("TryVisibleDashRange",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
            Check(method!=null,"map still submits every dash; missing visible range calculation");
            object[] args={cross,min,length,crossSize,alongSize,scale,0,0};
            return ((bool)method.Invoke(null,args),(int)args[6],(int)args[7]);
        }
        static void Culling()
        {
            var outside=DashRange(-100,0,60000,168,291,1);
            Check(!outside.visible,"completely invisible road should submit zero road dashes");
            var crossing=DashRange(84,-10000,30000,168,291,1);
            Check(crossing.visible && crossing.last-crossing.first+1<=24,"long visible road must submit only its on-screen dash window");
            var seed=new System.Random(7312);
            // Compare pixel-visible indices, not just range lengths or total counts.
            // Inputs include pan/zoom edge cases and actual logical HUD/full-map dimensions.
            for(int i=0;i<800;i++)
            {
                float scale=new[]{.5f,.711111f,1f,1.333333f,2f}[i%5];
                float crossSize=i%2==0?168:651,alongSize=i%2==0?291:1515;
                float length=10+(float)seed.NextDouble()*290000;
                float min=(float)(seed.NextDouble()*-length);
                float cross=(float)(seed.NextDouble()*(crossSize+6)-3);
                if(i%5==1)cross=-1.2f;if(i%5==2)cross=crossSize+1.2f;
                var range=DashRange(cross,min,length,crossSize,alongSize,scale);
                var expected=new List<int>();var actual=new List<int>();
                bool Visible(int k)
                {
                    float t=8+16*k, p=min+t, q=p+5f;
                    int x0=(int)Math.Round((cross-1.2f)*scale),x1=(int)Math.Round((cross+1.2f)*scale);
                    int y0=(int)Math.Round(p*scale),y1=(int)Math.Round(q*scale);
                    return x0<x1&&y0<y1&&x1>0&&y1>0&&x0<(int)Math.Round(crossSize*scale)&&y0<(int)Math.Round(alongSize*scale);
                }
                int count=Math.Max(0,(int)Math.Ceiling((length-8)/16));
                for(int k=0;k<count;k++)if(Visible(k))expected.Add(k);
                if(range.visible)for(int k=range.first;k<=range.last;k++)if(Visible(k))actual.Add(k);
                Check(expected.Count==actual.Count,$"dash visible count differs at case {i}");
                for(int j=0;j<expected.Count;j++)Check(expected[j]==actual[j],$"dash phase differs at case {i}");
            }
        }
        static void FirstRoute()
        {
            var menu=new PauseMenu();menu.ContractResetGraph();
            var result=menu.ContractRoute(new Vector2(220,-22.7f),new Vector2(330,0));
            Check(result!=null,"first cross-road request should not fail before graph is initialized");
        }
        static void ShortestRoutes()
        {
            var menu=new PauseMenu();menu.ContractResetGraph();
            Near(Distance(menu.ContractRoute(new Vector2(190,-22.7f),new Vector2(330,0))),162.7f);
            Near(Distance(menu.ContractRoute(new Vector2(-6400,-3855),new Vector2(-2500,-3800))),3955f);
            Near(Distance(menu.ContractRoute(new Vector2(330,220),new Vector2(330,320))),100f);
        }
        static void HomeStreet()
        {
            var menu=new PauseMenu();menu.ContractResetGraph();
            Near(Distance(menu.ContractRoute(new Vector2(0,-22.7f),new Vector2(40,-22.7f))),40f);
        }
        static void Backtrack()
        {
            var menu=new PauseMenu();menu.ContractResetGraph();
            var route=menu.ContractSetRoute(new Vector2(-2500,-2200),new Vector2(-2100,-1800));
            Check(route!=null,"expected an L-shaped route");
            menu.ContractProgress(new Vector2(-2500,-2200));
            menu.ContractProgress(new Vector2(-2500,-1800));
            menu.ContractProgress(new Vector2(-2150,-1800));
            var returned=menu.ContractProgress(new Vector2(-2500,-2200));
            Near(returned.point.x,-2500);Near(returned.point.y,-2200);
        }
        static void Arrival()
        {
            var menu=new PauseMenu();menu.ContractResetGraph();
            menu.ContractSetRoute(new Vector2(190,-22.7f),new Vector2(330,0));
            menu.ContractProgress(new Vector2(190,-22.7f));
            menu.ContractProgress(new Vector2(330,0));
            Check(menu.ContractActiveRoute==null || menu.ContractActiveRoute.Count==0,"completed road route must disappear");
            menu.ContractProgress(new Vector2(330,20));
            Check(menu.ContractActiveRoute==null || menu.ContractActiveRoute.Count==0,"departing after arrival must not resurrect old route");
        }
        static void OffRoute()
        {
            var menu=new PauseMenu();menu.ContractResetGraph();
            menu.ContractSetRoute(new Vector2(-2500,-2200),new Vector2(-2100,-1800));
            menu.ContractProgress(new Vector2(-2500,-2200));
            menu.ContractProgress(new Vector2(-2400,-1950));
            var route=menu.ContractActiveRoute;
            Check(route!=null&&route.Count>0,"off-route navigation should still have guidance");
            Check(Vector2.Distance(route[0],new Vector2(-2500,-2200))>20f,"off-route movement should recompute from a fresh projection");
        }
        static void Teleport()
        {
            var menu=new PauseMenu();menu.ContractResetGraph();
            menu.ContractSetRoute(new Vector2(-2500,-2200),new Vector2(-2100,-1800));
            menu.ContractProgress(new Vector2(-2500,-2200));
            menu.ContractProgress(new Vector2(-2150,-1800));
            menu.ContractProgress(new Vector2(330,0));
            var route=menu.ContractActiveRoute;
            Check(route!=null&&route.Count>0,"respawn/teleport should retain a route to the pending destination");
            Near(route[0].x,330);Near(route[0].y,0);
        }
        static void OffRoadArrivalTeleport()
        {
            var menu=new PauseMenu();menu.ContractResetGraph();
            menu.ContractSetRoute(new Vector2(190,-22.7f),new Vector2(400,0));
            menu.ContractProgress(new Vector2(330,0));
            Check(menu.ContractHasTarget&&menu.ContractActiveRoute==null,"off-road waypoint remains after reaching its carriageway");
            menu.ContractProgress(new Vector2(0,-22.7f));
            Check(menu.ContractHasTarget&&menu.ContractActiveRoute!=null,"teleport after road arrival must restore guidance to remaining waypoint");
        }
        static void HeroWaypoints()
        {
            var menu=new PauseMenu();menu.ContractResetGraph();
            var w=new Vector2(330,0);var j=new Vector2(-2100,-1800);
            var wTarget=new Vector2(-2500,-2200);var jTarget=new Vector2(190,-22.7f);
            menu.ContractSetRoute(w,wTarget);
            menu.ContractHeroRelocate(j,true,true);
            Check(!menu.ContractHasTarget&&menu.ContractActiveRoute==null,"first Jesse entry has no Walter route");
            menu.ContractSetRoute(j,jTarget);
            menu.ContractHeroRelocate(w,false,true);
            Check(menu.ContractHasTarget&&menu.ContractTarget==wTarget,"Walter's target restored independently");
            menu.ContractHeroRelocate(j,true,true);
            Check(menu.ContractHasTarget&&menu.ContractTarget==jTarget,"Jesse's target restored independently");
            menu.ContractHeroRelocate(w,true,false);
            Check(menu.ContractHasTarget&&menu.ContractTarget==jTarget,"respawn without switch preserves current hero waypoint");
            menu.ContractHeroRelocate(w,false,true);
            Check(menu.ContractTarget==wTarget,"respawn did not overwrite inactive hero's waypoint");
        }
        static void RouteMatrix()
        {
            // Independent graph construction: place every sampled point on the
            // surveyed segments, add intersections, sort and connect adjacent
            // points, then solve all pairs with Floyd-Warshall, not production Dijkstra.
            var roads=new List<(bool vertical,float coordinate,float start,float end,float width,bool major)>(RoadNetwork.Segments());
            var nodes=new List<(double x,double z)>();var samples=new List<Vector2>();
            int Add(double x,double z)
            {
                for(int i=0;i<nodes.Count;i++)if(Math.Abs(nodes[i].x-x)<.0001 && Math.Abs(nodes[i].z-z)<.0001)return i;
                nodes.Add((x,z));return nodes.Count-1;
            }
            foreach(var r in roads)foreach(float t in new[]{.1f,.25f,.49f,.5f,.51f,.75f,.9f})
            {
                float a=r.start+(r.end-r.start)*t;Vector2 p=r.vertical?new Vector2(r.coordinate,a):new Vector2(a,r.coordinate);
                if(Add(p.x,p.y)==samples.Count)samples.Add(p);
            }
            Check(samples.Count==91,$"expected 91 independent route sample points, got {samples.Count}");
            roads.Add((false,-22.7f,-55,60,10.08f,false));
            foreach(var r in roads){Add(r.vertical?r.coordinate:r.start,r.vertical?r.start:r.coordinate);Add(r.vertical?r.coordinate:r.end,r.vertical?r.end:r.coordinate);}
            foreach(var h in roads)if(!h.vertical)foreach(var v in roads)if(v.vertical && v.coordinate>=h.start && v.coordinate<=h.end && h.coordinate>=v.start && h.coordinate<=v.end)Add(v.coordinate,h.coordinate);
            int n=nodes.Count;var distances=new double[n,n];
            for(int i=0;i<n;i++)for(int j=0;j<n;j++)distances[i,j]=i==j?0:double.PositiveInfinity;
            foreach(var r in roads)
            {
                var on=new List<int>();
                for(int i=0;i<n;i++) {var p=nodes[i];double across=r.vertical?p.x:p.z,along=r.vertical?p.z:p.x;if(Math.Abs(across-r.coordinate)<.0001 && along>=r.start-.0001 && along<=r.end+.0001)on.Add(i);}
                on.Sort((a,b)=>(r.vertical?nodes[a].z:nodes[a].x).CompareTo(r.vertical?nodes[b].z:nodes[b].x));
                for(int i=1;i<on.Count;i++){int a=on[i-1],b=on[i];double d=Math.Abs(nodes[a].x-nodes[b].x)+Math.Abs(nodes[a].z-nodes[b].z);distances[a,b]=distances[b,a]=d;}
            }
            for(int k=0;k<n;k++)for(int i=0;i<n;i++)for(int j=0;j<n;j++)distances[i,j]=Math.Min(distances[i,j],distances[i,k]+distances[k,j]);
            var menu=new PauseMenu();menu.ContractResetGraph();int pairs=0;
            for(int i=0;i<samples.Count;i++)for(int j=0;j<samples.Count;j++)if(i!=j)
            {
                var route=menu.ContractRoute(samples[i],samples[j]);float actual=Distance(route);double expected=distances[i,j];
                Check(Math.Abs(actual-expected)<.08,$"route {samples[i]} -> {samples[j]}: expected {expected}, got {actual}");
                pairs++;
            }
            Check(pairs==8190,"expected 8190 route comparisons");
        }
        static object StaticMapCall(string name,params object[] args)
        {
            var method=typeof(PauseMenu).GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
            Check(method!=null,"missing map behavior: "+name);return method.Invoke(null,args);
        }
        static void MapClassification()
        {
            bool Street(Vector3 p,bool car=false)=>(bool)StaticMapCall("UsesStreetMap",p,car);
            Check(!Street(new Vector3(0,0,0)),"Walter's interior should use floor map");
            Check(!Street(new Vector3(17,-1,2)),"Walter's crawlspace should use floor map");
            Check(Street(new Vector3(-10624,-2,-3878)),"Jesse's basement must not show Walter's house");
            Check(Street(new Vector3(0,0,-22.7f)),"street should use city atlas");
            Check(Street(new Vector3(7,0,-4),true),"car uses city atlas");
        }
        static void Locations()
        {
            string At(Vector3 p)=>(string)StaticMapCall("MapLocationAt",p);
            Check(At(CityBuildings.CarWashCentre).Contains("A1A"),"car wash location must not say desert");
            Check(At(CityBuildings.SaulOfficeCentre).Contains("Сол"),"Saul location must not say desert");
            Check(At(new Vector3(JesseHouseSite.Centre.x,-2,JesseHouseSite.Centre.z)).Contains("Джесси"),"Jesse's basement location must be Jesse");
            Check(At(CityBuildings.LosPollosCentre).Contains("Pollos"),"Los Pollos location must not say desert");
            Check(At(new Vector3(10000,0,10000))=="Пустыня","empty desert location");
        }
        static void MapPanBounds()
        {
            Vector2 Clamp(Rect bounds,Rect viewport,float size,Vector2 pan,Vector2 center)=>(Vector2)StaticMapCall("ClampPanToBounds",bounds,viewport,size,pan,center);
            Rect house=Rect.MinMaxRect(-3,-8,19,7),viewport=new Rect(0,0,1200,650);
            Vector2 pan=Clamp(house,viewport,45f,new Vector2(500,-500),new Vector2(5,0));
            Check(Math.Abs(pan.x)<10 && Math.Abs(pan.y)<10,"indoor pan cannot move entire house offscreen");
            pan=Clamp(house,viewport,10f,new Vector2(100,100),new Vector2(5,0));
            Near(pan.x,5-house.center.x);Near(pan.y,house.center.y);
            Rect atlas=(Rect)StaticMapCall("MapAtlasBounds");
            Check(atlas.yMin<=-11154 && atlas.Contains(new Vector2(CityBuildings.LosPollosCentre.x,CityBuildings.LosPollosCentre.z)),"atlas must include southern road shoulder and relocated landmark");
        }
        static void ControllerPan()
        {
            Vector2 Axis(Vector2 raw)=>(Vector2)StaticMapCall("MapPanAxis",raw);
            Check(Axis(new Vector2(.1f,.1f))==Vector2.zero,"stick drift should not pan");
            Vector2 diagonal=Axis(new Vector2(1,1));
            Check(diagonal.x>.6f&&diagonal.y>.6f&&diagonal.magnitude<=1.001f,"both joystick axes must pan rather than switch tabs");
        }
        static void OverviewAndScale()
        {
            Rect r=new Rect(0,0,1515,651),bounds=(Rect)StaticMapCall("MapAtlasBounds");
            float z=(float)StaticMapCall("OverviewZoom",r),size=Math.Min(r.width/101f,r.height/52f)*z;
            Check(bounds.width*size<=r.width+.1f&&bounds.height*size<=r.height+.1f,"overview fits the complete developed city atlas");
            Check(z<.01f,"city overview must zoom beyond the old 10% district limit");
            foreach(float pixelsPerMeter in new[]{size,.5f,1.25f,12.5f,40f})
            {
                float metres=(float)StaticMapCall("MapScaleBarMeters",pixelsPerMeter);
                Check(metres>0&&metres*pixelsPerMeter>=35f&&metres*pixelsPerMeter<=90.1f,"adaptive scale bar remains legible across zoom levels");
            }
            float driving=(float)StaticMapCall("StreetHudHeight",true,80f/3.6f);
            Check(driving/2f/(80f/3.6f)>3f,"driving mini map should anticipate turns by several seconds");
        }
        static void StreetCursorEdges()
        {
            Rect atlas=(Rect)StaticMapCall("MapAtlasBounds"),viewport=new Rect(0,0,1515,651);
            Vector2 player=new Vector2(190,-22.7f),target=new Vector2(520,320);
            const float size=3.3f;
            Rect bounds=(Rect)StaticMapCall("ExpandStreetBoundsForCursor",atlas,viewport,size,player);
            Vector2 requested=new Vector2(player.x-target.x,target.y-player.y);
            Vector2 pan=(Vector2)StaticMapCall("ClampPanToBounds",bounds,viewport,size,requested,player);
            Near(pan.x,requested.x);Near(pan.y,requested.y);
        }
        static void MarkerEdges()
        {
            var method=typeof(PauseMenu).GetMethod("TryMapMarkerAnchor",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
            Check(method!=null,"rotated marker must stay inside the viewport before GUI rotation");
            Rect viewport=new Rect(200,256,1515,651);
            foreach(float angle in new[]{0f,20f,45f,89f,90f,135f,180f,225f,270f,315f})
            foreach(float pixelScale in new[]{.5f,.711111f,1f,1.333333f,2f})
            {
                const float size=57f;
                Vector2 Anchor(Vector2 point,bool visible=true)
                {
                    object[] args={viewport,point,size,angle,pixelScale,Vector2.zero};
                    Check((bool)method.Invoke(null,args)==visible,$"marker visibility {point} at {angle} degrees");
                    return (Vector2)args[5];
                }
                Near(Vector2.Distance(Anchor(viewport.center),viewport.center),0f);
                float theta=angle*(float)Math.PI/180f, c=(float)Math.Cos(theta), t=(float)Math.Sin(theta);
                foreach(Vector2 point in new[]{new Vector2(viewport.xMax-1,viewport.center.y),new Vector2(viewport.xMin+1,viewport.center.y),new Vector2(viewport.center.x,viewport.yMax-1),new Vector2(viewport.xMax-1,viewport.yMin+1)})
                {
                    Vector2 anchor=Anchor(point);
                    foreach(float dx in new[]{-size*.5f,size*.5f})foreach(float dy in new[]{-size*.5f,size*.5f})
                    {
                        Vector2 corner=anchor+new Vector2(c*dx-t*dy,t*dx+c*dy);
                        Check(viewport.Contains(corner),$"rotated marker corner escapes map at {angle} degrees");
                    }
                    Check(Vector2.Distance(anchor,point)<=Math.Sqrt(2)*(size*.5f*(Math.Abs(c)+Math.Abs(t))+2f/pixelScale)+.01f,"marker should stay close to its projected point");
                }
                Anchor(new Vector2(viewport.xMax+100,viewport.center.y),false);
            }
        }
        static void OverviewMargins()
        {
            Rect r=new Rect(0,0,1515,651),bounds=(Rect)StaticMapCall("MapAtlasBounds");
            float z=(float)StaticMapCall("OverviewZoom",r),size=Math.Min(r.width/101f,r.height/52f)*z;
            Check((r.width-bounds.width*size)*.5f>=42f && (r.height-bounds.height*size)*.5f>=42f,"fitted atlas must leave actual UI-space marker/label margins");
        }
        static void LandmarkLabelFit()
        {
            Rect r=new Rect(0,0,1515,651);
            foreach(Vector2 centre in new[]{new Vector2(700,300),new Vector2(1495,638),new Vector2(20,5)})
            {
                Rect rect=(Rect)StaticMapCall("MapLandmarkLabelRect",r,centre,8f,165f);
                Check(rect.width>=175f,"label must retain measured full text and padding");
                Check(rect.xMin>=4f && rect.xMax<=r.width-4f && rect.yMin>=4f && rect.yMax<=r.height-4f,"landmark label extends outside viewport");
                Check(rect.xMin>=centre.x+8f || rect.xMax<=centre.x-8f,"label should not cover its own landmark");
            }
        }
        static void LocationSplash()
        {
            (string title,string subtitle) Splash(Vector3 p,bool arrival=false)
                =>((string title,string subtitle))StaticMapCall("MapLocationSplash",p,arrival);
            Vector3 home=new Vector3(1,0,-2.36f);
            var start=Splash(home,true);Check(start.title=="Дом Уайтов" && start.subtitle=="АЛЬБУКЕРКЕ","house arrival style must remain");
            var room=Splash(home);Check(room.title=="Гостиная" && room.subtitle=="ДОМ УАЙТОВ","local room keeps its actual property");
            var street=Splash(new Vector3(0,0,-22.7f));Check(street.title=="Негра Арройо" && street.subtitle=="АЛЬБУКЕРКЕ","street must not say house");
            foreach(bool arrival in new[]{false,true})
            {
                var desert=Splash(new Vector3(190,0,-22.7f),arrival);
                Check(desert.title=="Пустыня" && desert.subtitle=="ОКРЕСТНОСТИ АЛЬБУКЕРКЕ","desert splash must not show Walter's house, including spawn");
                foreach(Vector3 p in new[]{CityBuildings.CarWashCentre,CityBuildings.SaulOfficeCentre,CityBuildings.LosPollosCentre,JesseHouseSite.Centre+new Vector3(0,-2,0)})
                {
                    var landmark=Splash(p,arrival);
                    Check(landmark.title==(string)StaticMapCall("MapLocationAt",p) && landmark.subtitle=="ОКРЕСТНОСТИ АЛЬБУКЕРКЕ","remote landmark splash must match location, not Walter's house");
                }
            }
        }
        static void MapDashControl()
        {
            var method=typeof(PauseMenu).GetMethod("TryMapDashRange",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
            Check(method!=null,"missing opt-in full-dash comparator");
            (bool visible,int first,int last) Range(bool original,float cross,float min,float length,float crossSize,float alongSize,float scale)
            {
                object[] args={original,cross,min,length,crossSize,alongSize,scale,0,0};
                return ((bool)method.Invoke(null,args),(int)args[7],(int)args[8]);
            }
            var normal=Range(false,-100,0,60000,168,291,1);var original=Range(true,-100,0,60000,168,291,1);
            Check(!normal.visible && original.visible && original.first==0 && original.last==3749,"control must draw every old hidden dash");
            foreach(float length in new[]{0f,8f,8.001f,24f,24.001f,1000f,82000f})
            {
                int expected=0;for(float t=8f;t<length;t+=16f)expected++;
                var full=Range(true,84,-20,length,168,291,1);
                Check(expected==(full.visible?full.last-full.first+1:0),"control must reproduce old 8+16k loop bounds exactly");
                var active=Range(false,84,-20,length,168,291,1);
                if(active.visible)Check(full.visible && active.first>=full.first && active.last<=full.last,"active candidate must be subset of full loop");
            }
        }
        static void MapPerfFixedGeometry()
        {
            // Fixed benchmark: 2560x1440 -> GUI scale 4/3; 291x168 logical
            // minimap on Eubank (330,-210). Independently count the old loop
            // and pixel-visible strokes from the surveyed major road segments.
            const float scale=4f/3f,width=291f,height=168f,size=height/19f;
            Vector2 p=new Vector2(330,-210),origin=new Vector2(width*.5f,height*.5f)+new Vector2(-p.x,p.y)*size;
            int all=0,candidates=0,visible=0;
            foreach(var road in RoadNetwork.Segments())
            {
                if(!road.major)continue;
                Vector2 a=origin+new Vector2(road.vertical?road.coordinate:road.start,-(road.vertical?road.start:road.coordinate))*size;
                Vector2 b=origin+new Vector2(road.vertical?road.coordinate:road.end,-(road.vertical?road.end:road.coordinate))*size;
                float cross=road.vertical?a.x:a.y,min=road.vertical?Math.Min(a.y,b.y):Math.Min(a.x,b.x);
                float length=road.vertical?Math.Abs(b.y-a.y):Math.Abs(b.x-a.x);
                float crossSize=road.vertical?width:height,alongSize=road.vertical?height:width;
                var range=DashRange(cross,min,length,crossSize,alongSize,scale);
                if(range.visible)candidates+=range.last-range.first+1;
                for(float t=8f;t<length;t+=16f)
                {
                    all++;
                    int x0=(int)Math.Round((cross-1.2f)*scale),x1=(int)Math.Round((cross+1.2f)*scale);
                    int y0=(int)Math.Round((min+t)*scale),y1=(int)Math.Round((min+t+5f)*scale);
                    if(x0<x1&&y0<y1&&x1>0&&y1>0&&x0<(int)Math.Round(crossSize*scale)&&y0<(int)Math.Round(alongSize*scale))visible++;
                }
            }
            Check(all==17262 && candidates==13 && visible==11,$"fixed benchmark geometry: full {all}, candidates {candidates}, pixel-visible {visible}");
        }
        static void VehicleWorldSelection()
        {
            var type=typeof(PauseMenu).Assembly.GetType("ABQ.VehicleWorldPolicy");
            Check(type!=null,"missing independent two-car world policy");
            object Call(string name,params object[] args)=>type.GetMethod(name,BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).Invoke(null,args);
            int Pick(float mesa,float jesse,bool hero)=>(int)Call("PickApproach",mesa,jesse,hero);
            Check(Pick(1,5,false)==0 && Pick(5,1,false)==1,"only closest approach receives input");
            Check(Pick(2,2,true)==1 && Pick(2,2,false)==0,"equal approach prioritizes current hero's vehicle");
            Check(Pick(float.PositiveInfinity,float.PositiveInfinity,false)==-1 && Pick(float.NaN,3,true)==1,"no approach or invalid candidate must not consume input");
            var mesa=((float halfWidth,float halfLength))Call("ExtendEnvelope",.94f,2.30f,Vector3.zero,new Vector3(1.86f,.91f,4.52f));
            Near(mesa.halfWidth,.94f);Near(mesa.halfLength,2.30f);
            var longBody=((float halfWidth,float halfLength))Call("ExtendEnvelope",.94f,2.30f,new Vector3(.10f,.5f,.25f),new Vector3(2,.9f,5.2f));
            Near(longBody.halfWidth,1.10f);Near(longBody.halfLength,2.85f);
            Vector3 park=(Vector3)type.GetProperty("JesseParking",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).GetValue(null);
            Vector3 revive=(Vector3)type.GetProperty("JesseRespawn",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).GetValue(null);
            Rect parcel=Rect.MinMaxRect(JesseHouseSite.Centre.x-23.5f,JesseHouseSite.Centre.z-15f,JesseHouseSite.Centre.x+13.5f,JesseHouseSite.Centre.z+12f);
            Rect footprint=new Rect(park.x-1.10f,park.z-2.85f,2.20f,5.70f);
            Check(!parcel.Overlaps(footprint),"Jesse parking must avoid the authored parcel, sidewalk and driveway");
            Check(footprint.yMax<-3862f && Vector3.Distance(park,JesseHouseSite.Centre)<30f,"park beside residence, clear of the actual major road");
            Check(JesseHouseSite.AuthoredParcel(revive)&&!JesseHouseSite.BelowGradeOpening(revive),"Jesse respawn is on the home frontage, not excavation or car");
        }
        public static int Main(string[] args)
        {
            var checks=new Dictionary<string,Action>{{"culling",Culling},{"first-route",FirstRoute},{"shortest",ShortestRoutes},{"home-street",HomeStreet},{"backtrack",Backtrack},{"arrival",Arrival},{"off-route",OffRoute},{"teleport",Teleport},{"offroad-arrival-teleport",OffRoadArrivalTeleport},{"route-matrix",RouteMatrix},{"hero-waypoints",HeroWaypoints},{"map-classification",MapClassification},{"locations",Locations},{"map-pan-bounds",MapPanBounds},{"controller-pan",ControllerPan},{"overview-scale",OverviewAndScale},{"street-cursor-edges",StreetCursorEdges},{"marker-edges",MarkerEdges},{"overview-margins",OverviewMargins},{"landmark-label-fit",LandmarkLabelFit},{"location-splash",LocationSplash},{"map-dash-control",MapDashControl},{"map-perf-fixed-geometry",MapPerfFixedGeometry},{"vehicle-world-selection",VehicleWorldSelection}};
            int failures=0;
            foreach(var pair in checks){if(args.Length>0&&Array.IndexOf(args,pair.Key)<0)continue;try{pair.Value();Console.WriteLine("PASS "+pair.Key);}catch(Exception e){Console.WriteLine("FAIL "+pair.Key+": "+e.ToString());failures++;}}
            return failures==0?0:1;
        }
    }
}
