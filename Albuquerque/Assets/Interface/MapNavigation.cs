using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        // GTA-like road navigation state. This is a 2D map projection only;
        // it never creates markers or changes the world/road colliders.
        static readonly List<Vector2> navigationNodes = new List<Vector2>();
        static readonly List<List<int>> navigationEdges = new List<List<int>>();
        static bool navigationGraphBuilt;
        List<Vector2> navigationRoute;
        Vector2 navigationRawTarget;
        Vector2 navigationTarget;
        bool navigationHasTarget;
        bool navigationNoPath;
        bool navigationArrived;
        Vector2 navigationRouteOrigin;
        int navigationProgressSegment;
        Vector2 navigationProgressPoint;
        Vector2 navigationProgressLastPosition;
        bool navigationProgressValid;
        float navigationProgressDistance;
        float navigationFurthest;
        Material navigationLineMaterial;
        bool mapCityOverride;
        bool mapOverview;
        readonly (bool active,Vector2 target)[] heroWaypoints=new (bool,Vector2)[2];

        void RelocateNavigation(Vector2 current,bool jesse,bool switching)
        {
            if(switching)
            {
                heroWaypoints[jesse?0:1]=(navigationHasTarget||navigationNoPath,navigationRawTarget);
                var destination=heroWaypoints[jesse?1:0];
                ClearMapNavigation();
                if(destination.active)SetNavigationDestination(current,destination.target);
            }
            else if(navigationHasTarget || navigationNoPath)SetNavigationDestination(current,navigationRawTarget);
        }

        internal void HeroMapRelocated(bool jesse,bool switching)
        {
            Vector3 p=player.position;
            RelocateNavigation(new Vector2(p.x,p.z),jesse,switching);
            ResetMapViewport();
            room=Location;
            enteredAt=timeInRoom;
        }

        bool StreetMapFor(bool large)=>StreetMap || large && mapCityOverride;
        static float StreetBaseSize(Rect r)=>Mathf.Min(r.width/101f,r.height/52f);
        float MapViewSize(Rect r,bool street)=>street?StreetBaseSize(r)*zoom:HousePlan.Fit(r,player.position)*zoom;
        internal Rect MapViewportRect()=>new Rect(left,top+182,span-5,651);

        static Vector2 ClampPanToBounds(Rect bounds,Rect viewport,float size,Vector2 pan,Vector2 centre)
        {
            if(size<=.001f)return Vector2.zero;
            float halfX=viewport.width/(2f*size),halfZ=viewport.height/(2f*size);
            if(bounds.width<=2f*halfX)pan.x=centre.x-bounds.center.x;
            else pan.x=Mathf.Clamp(pan.x,centre.x+halfX-bounds.xMax,centre.x-halfX-bounds.xMin);
            if(bounds.height<=2f*halfZ)pan.y=bounds.center.y-centre.y;
            else pan.y=Mathf.Clamp(pan.y,bounds.yMin-centre.y+halfZ,bounds.yMax-centre.y-halfZ);
            return pan;
        }

        Vector2 MapBaseCentre(Rect r,float size,bool street)
        {
            Vector3 p=MapPlayerPosition;
            return street?new Vector2(p.x,p.z):HousePlan.MapCentre(r,p,size);
        }

        static Rect ExpandStreetBoundsForCursor(Rect atlas,Rect viewport,float size,Vector2 player)
        {
            float hx=viewport.width/(2f*size),hz=viewport.height/(2f*size);
            // A fixed-crosshair map needs its centre to reach every atlas edge;
            // otherwise the last half-viewport of roads cannot be marked.
            return Rect.MinMaxRect(Mathf.Min(atlas.xMin,player.x)-hx,Mathf.Min(atlas.yMin,player.y)-hz,
                Mathf.Max(atlas.xMax,player.x)+hx,Mathf.Max(atlas.yMax,player.y)+hz);
        }
        Vector2 ClampMapPan(Rect mapRect,float size,Vector2 pan)
        {
            bool street=StreetMapFor(true);
            Vector3 p=MapPlayerPosition;
            Rect bounds=street?MapAtlasBounds():HousePlan.MapBounds(p);
            if(street && !mapOverview)
            {
                // The playable desert extends beyond the developed road atlas.
                // Always allow a centred view of the actual player, rather than
                // jumping to a distant road as soon as the user zooms or drags.
                bounds=ExpandStreetBoundsForCursor(bounds,mapRect,size,new Vector2(p.x,p.z));
            }
            return ClampPanToBounds(bounds,mapRect,size,pan,MapBaseCentre(mapRect,size,street));
        }

        // IMGUI's rotated group clipping is not an axis-aligned screen scissor.
        // Keep a partially visible marker at the nearest safe edge, unchanged
        // everywhere its rotated quad fits. Never alter its heading or the map
        // projection/route coordinates; fully offscreen world points stay hidden.
        static bool TryMapMarkerAnchor(Rect viewport,Vector2 point,float size,float heading,float pixelScale,out Vector2 anchor)
        {
            anchor=point;
            if(size<=0f || pixelScale<=0f)return false;
            double angle=heading*Math.PI/180.0;
            float extent=size*.5f*(float)(Math.Abs(Math.Cos(angle))+Math.Abs(Math.Sin(angle)));
            if(!viewport.Overlaps(new Rect(point.x-extent,point.y-extent,extent*2f,extent*2f)))return false;
            // Box rounds every source rectangle to pixels; leave two pixels for
            // cumulative rounding and the texture filter at the viewport edge.
            float inset=extent+2f/pixelScale;
            if(viewport.width<2f*inset || viewport.height<2f*inset)return false;
            anchor=new Vector2(Mathf.Clamp(point.x,viewport.xMin+inset,viewport.xMax-inset),
                Mathf.Clamp(point.y,viewport.yMin+inset,viewport.yMax-inset));
            return true;
        }

        static float OverviewZoom(Rect r)
        {
            Rect bounds=MapAtlasBounds();
            // The old fixed 12 world metres are less than one pixel at city fit.
            // Reserve a screen-space margin for the rotated player, small site
            // markers and their label plates at the ends of the road network.
            const float inset=45f;
            return Mathf.Min(Mathf.Max(1f,r.width-2f*inset)/bounds.width,
                Mathf.Max(1f,r.height-2f*inset)/bounds.height)/StreetBaseSize(r);
        }
        void FitMapOverview(Rect r)
        {
            Rect bounds=MapAtlasBounds();Vector3 p=MapPlayerPosition;
            zoom=OverviewZoom(r);mapOverview=true;
            mapPan=new Vector2(p.x-bounds.center.x,bounds.center.y-p.z);
        }
        void ResetMapViewport()
        {
            placeIndex=false;
            viewingMissionRoute=false;
            zoom=1f;mapPan=Vector2.zero;mapDragging=false;lastMapSize=0;lastMapLarge=false;
            mapCityOverride=false;mapOverview=false;
        }
        void ToggleMapOverview(Rect r)
        {
            placeIndex=false;
            viewingMissionRoute=false;
            // A paused indoor player may switch from their floor plan to the
            // complete city atlas without leaving the house. The HUD is local.
            if(!StreetMap)
            {
                if(mapCityOverride){ResetMapViewport();return;}
                mapCityOverride=true;FitMapOverview(r);return;
            }
            if(mapOverview){ResetMapViewport();return;}
            FitMapOverview(r);
        }
        void RecenterMap(Rect r)
        {
            viewingMissionRoute=false;
            if(mapOverview)zoom=1f;
            mapOverview=false;mapPan=ClampMapPan(r,MapViewSize(r,StreetMapFor(true)),Vector2.zero);
        }

        void ZoomMapAt(Rect mapRect,float delta)
        {
            viewingMissionRoute=false;
            bool street=StreetMapFor(true);
            float oldSize=MapViewSize(mapRect,street);
            Vector2 oldCentre=MapBaseCentre(mapRect,oldSize,street);
            Vector2 focus=oldCentre+new Vector2(-mapPan.x,mapPan.y);
            // A multiplicative step stays usable at both room zoom and city-fit
            // scales, while keeping the world under the fixed crosshair.
            float minimum=street?Mathf.Min(.10f,OverviewZoom(mapRect)):.10f;
            float next=Mathf.Clamp(zoom*(float)Math.Pow(1.25,delta),minimum,2.4f);
            if(Mathf.Abs(next-zoom)<.000001f)return;
            zoom=next;mapOverview=false;
            float nextSize=MapViewSize(mapRect,street);
            Vector2 nextCentre=MapBaseCentre(mapRect,nextSize,street);
            mapPan=ClampMapPan(mapRect,nextSize,new Vector2(nextCentre.x-focus.x,focus.y-nextCentre.y));
        }

        static Vector2 MapPanAxis(Vector2 raw)
        {
            float magnitude=raw.magnitude;
            if(magnitude<=.25f)return Vector2.zero;
            return raw/magnitude*Mathf.InverseLerp(.25f,1f,Mathf.Min(1f,magnitude));
        }

        // The normal input dispatcher and the opt-in map probe use the same
        // command path, so controller and mouse mapping can be exercised in Player.
        internal readonly struct MapInput
        {
            internal readonly Vector2 axis,mouse;
            internal readonly float zoomDelta,dt;
            internal readonly bool submit,clear,recenter,overview,dragStart,dragHeld;
            internal MapInput(Vector2 axis,Vector2 mouse,float zoomDelta,float dt,
                bool submit=false,bool clear=false,bool recenter=false,bool overview=false,bool dragStart=false,bool dragHeld=false)
            {
                this.axis=axis;this.mouse=mouse;this.zoomDelta=zoomDelta;this.dt=dt;
                this.submit=submit;this.clear=clear;this.recenter=recenter;this.overview=overview;
                this.dragStart=dragStart;this.dragHeld=dragHeld;
            }
        }
        internal void ApplyMapInput(Rect mapRect,MapInput input)
        {
            if(input.clear){ClearMapNavigation();cues.Back();return;}
            if(input.overview){ToggleMapOverview(mapRect);return;}
            if(input.recenter){RecenterMap(mapRect);return;}
            if(input.dragStart && SelectMissionPin(mapRect,input.mouse,false))return;
            bool street=StreetMapFor(true);
            lastMapSize=MapViewSize(mapRect,street);
            if(input.submit && street)
            {
                Vector3 p=MapPlayerPosition;
                SetNavigationDestination(new Vector2(p.x,p.z),MapWorldAtMouse(mapRect,false));
                if(navigationHasTarget || !navigationNoPath)cues.Tick();
                return;
            }
            if(!input.dragHeld)mapDragging=false;
            if(input.dragStart && mapRect.Contains(input.mouse))
            {mapDragging=true;mapDragLast=input.mouse;}
            if(mapDragging && input.dragHeld)
            {
                Vector2 delta=input.mouse-mapDragLast;
                if(lastMapSize>.001f && delta!=Vector2.zero)
                {mapOverview=false;mapPan=ClampMapPan(mapRect,lastMapSize,mapPan+delta/lastMapSize);}
                mapDragLast=input.mouse;return;
            }
            Vector2 axis=MapPanAxis(input.axis);
            if(axis!=Vector2.zero && lastMapSize>.001f)
            {
                mapOverview=false;
                mapPan=ClampMapPan(mapRect,lastMapSize,mapPan-axis*(600f*Mathf.Min(.05f,input.dt)/lastMapSize));
            }
            if(input.zoomDelta!=0f)ZoomMapAt(mapRect,input.zoomDelta);
        }

        static float MapScaleBarMeters(float size)
        {
            double target=90.0/Math.Max(.0001,size),power=Math.Pow(10,Math.Floor(Math.Log10(target)));
            double fraction=target/power;
            return (float)(power*(fraction>=5?5:fraction>=2?2:1));
        }

        void EnsureNavigationGraph()
        {
            if (navigationGraphBuilt) return;
            navigationGraphBuilt = true;
            for (int i = 0; i < MapRoads.Length; i++)
            {
                var road=MapRoads[i];
                int first=AddNavigationNode(road.a), last=AddNavigationNode(road.b);
                // Surveyed segments already share OSM vertices at junctions.
                if(road.surveyed)AddNavigationEdge(first,last);
            }
            for (int h = 0; h < MapRoads.Length; h++)
            {
                if (MapRoads[h].surveyed || MapRoads[h].vertical) continue;
                for (int v = 0; v < MapRoads.Length; v++)
                {
                    if (MapRoads[v].surveyed || !MapRoads[v].vertical) continue;
                    if (MapRoads[v].coordinate < MapRoads[h].start || MapRoads[v].coordinate > MapRoads[h].end) continue;
                    if (MapRoads[h].coordinate < MapRoads[v].start || MapRoads[h].coordinate > MapRoads[v].end) continue;
                    AddNavigationNode(new Vector2(MapRoads[v].coordinate, MapRoads[h].coordinate));
                }
            }
            for (int i = 0; i < MapRoads.Length; i++)
            {
                if(MapRoads[i].surveyed)continue;
                var onLine = new List<int>();
                for (int n = 0; n < navigationNodes.Count; n++)
                {
                    Vector2 p = navigationNodes[n];
                    bool on = MapRoads[i].vertical
                        ? Mathf.Abs(p.x - MapRoads[i].coordinate) < .2f && p.y >= MapRoads[i].start - .2f && p.y <= MapRoads[i].end + .2f
                        : Mathf.Abs(p.y - MapRoads[i].coordinate) < .2f && p.x >= MapRoads[i].start - .2f && p.x <= MapRoads[i].end + .2f;
                    if (on) onLine.Add(n);
                }
                onLine.Sort((a, b) => MapRoads[i].vertical
                    ? navigationNodes[a].y.CompareTo(navigationNodes[b].y)
                    : navigationNodes[a].x.CompareTo(navigationNodes[b].x));
                for (int n = 1; n < onLine.Count; n++) AddNavigationEdge(onLine[n - 1], onLine[n]);
            }
        }

        int AddNavigationNode(Vector2 point)
        {
            for (int i = 0; i < navigationNodes.Count; i++)
                if ((navigationNodes[i] - point).sqrMagnitude < .04f) return i;
            navigationNodes.Add(point); navigationEdges.Add(new List<int>()); return navigationNodes.Count - 1;
        }

        void AddNavigationEdge(int a, int b)
        {
            if (a == b) return;
            if (!navigationEdges[a].Contains(b)) navigationEdges[a].Add(b);
            if (!navigationEdges[b].Contains(a)) navigationEdges[b].Add(a);
        }

        static bool RoadContains(MapRoad road,Vector2 point)
        {
            if(road.surveyed)
            {
                var edge=road.b-road.a;
                float t=Mathf.Clamp01(Vector2.Dot(point-road.a,edge)/Mathf.Max(edge.sqrMagnitude,.000001f));
                return (point-(road.a+t*edge)).sqrMagnitude<.000004f;
            }
            float cross=road.vertical?point.x:point.y;
            float along=road.vertical?point.y:point.x;
            return Mathf.Abs(cross-road.coordinate)<.2f && along>=road.start-.2f && along<=road.end+.2f;
        }

        static void Connect(List<List<int>> edges,int a,int b)
        {
            if(a==b)return;
            if(!edges[a].Contains(b))edges[a].Add(b);
            if(!edges[b].Contains(a))edges[b].Add(a);
        }

        // A projected point splits the existing road edge. Attach to both
        // bracketing nodes, not just the nearest one; that would force U-turns
        // for routes which need the farther endpoint of the same edge.
        void AttachProjection(List<List<int>> edges,int index,RoadProjection projection)
        {
            var road=MapRoads[projection.line];
            float along=road.vertical?projection.point.y:projection.point.x;
            int before=-1,after=-1;
            float beforeAt=float.NegativeInfinity,afterAt=float.PositiveInfinity;
            for(int i=0;i<navigationNodes.Count;i++)
            {
                Vector2 p=navigationNodes[i];
                if(!RoadContains(road,p))continue;
                float at=road.vertical?p.y:p.x;
                if(at<=along && at>beforeAt){before=i;beforeAt=at;}
                if(at>=along && at<afterAt){after=i;afterAt=at;}
            }
            if(before>=0)Connect(edges,index,before);
            if(after>=0)Connect(edges,index,after);
        }

        static List<Vector2> FindRoute(List<Vector2> nodes,List<List<int>> edges,int start,int goal)
        {
            int count=nodes.Count;
            var distance=new float[count];var previous=new int[count];var open=new bool[count];
            for(int i=0;i<count;i++){distance[i]=float.PositiveInfinity;previous[i]=-1;open[i]=true;}
            distance[start]=0f;
            for(int step=0;step<count;step++)
            {
                int current=-1;float best=float.PositiveInfinity;
                for(int i=0;i<count;i++)if(open[i] && distance[i]<best){best=distance[i];current=i;}
                if(current<0 || current==goal)break;
                open[current]=false;
                foreach(int next in edges[current])
                {
                    float candidate=distance[current]+Vector2.Distance(nodes[current],nodes[next]);
                    if(candidate<distance[next]){distance[next]=candidate;previous[next]=current;}
                }
            }
            if(previous[goal]<0 && goal!=start)return null;
            var route=new List<Vector2>();
            for(int current=goal;current>=0;current=previous[current])
            {
                Vector2 p=nodes[current];
                if(route.Count==0 || (route[route.Count-1]-p).sqrMagnitude>.000001f)route.Add(p);
            }
            route.Reverse();
            return route;
        }

        readonly struct RoadProjection
        {
            internal readonly Vector2 point;
            internal readonly int line;
            internal RoadProjection(Vector2 point, int line) { this.point = point; this.line = line; }
        }

        RoadProjection NearestRoadPoint(Vector2 point)
        {
            float best = float.PositiveInfinity; Vector2 bestPoint = point; int bestLine = -1;
            for (int i = 0; i < MapRoads.Length; i++)
            {
                var road = MapRoads[i];
                Vector2 a=road.a,b=road.b;
                Vector2 delta = b - a;
                float t = delta.sqrMagnitude < .001f ? 0f : Mathf.Clamp01(Vector2.Dot(point - a, delta) / delta.sqrMagnitude);
                Vector2 projected = Vector2.Lerp(a, b, t);
                float distance = (projected - point).sqrMagnitude;
                if (distance < best) { best = distance; bestPoint = projected; bestLine = i; }
            }
            return new RoadProjection(bestPoint, bestLine);
        }

        List<Vector2> BuildNavigationRoute(Vector2 from, Vector2 to)
        {
            EnsureNavigationGraph();
            RoadProjection start=NearestRoadPoint(from),goal=NearestRoadPoint(to);
            if(start.line<0 || goal.line<0)return null;
            // Any common straight road (including overlapping surveyed lines)
            // is already the shortest possible path between the projections.
            foreach(var road in MapRoads)
            {
                if(!RoadContains(road,start.point) || !RoadContains(road,goal.point))continue;
                var direct=new List<Vector2>{start.point};
                if((goal.point-start.point).sqrMagnitude>.000001f)direct.Add(goal.point);
                return direct;
            }
            int startIndex=navigationNodes.Count,goalIndex=startIndex+1;
            var nodes=new List<Vector2>(navigationNodes){start.point,goal.point};
            var edges=new List<List<int>>(nodes.Count);
            foreach(var neighbors in navigationEdges)edges.Add(new List<int>(neighbors));
            edges.Add(new List<int>());edges.Add(new List<int>());
            AttachProjection(edges,startIndex,start);
            AttachProjection(edges,goalIndex,goal);
            return FindRoute(nodes,edges,startIndex,goalIndex);
        }
        Vector2 MapWorldAtMouse(Rect mapRect,bool useMouse)
        {
            Vector3 p=MapPlayerPosition;
            if(!useMouse || lastMapSize<=.001f)return new Vector2(p.x-mapPan.x,p.z+mapPan.y);
            Vector2 local=mouse-new Vector2(mapRect.x,mapRect.y),centre=mapRect.size*.5f;
            return new Vector2(
                p.x-mapPan.x+(local.x-centre.x)/lastMapSize,
                p.z+mapPan.y-(local.y-centre.y)/lastMapSize);
        }
        void ClearMapNavigation()
        {
            selectedPlace=-1;
            navigationHasTarget=false;navigationNoPath=false;navigationArrived=false;
            navigationRoute=null;navigationRawTarget=navigationTarget=Vector2.zero;
            navigationProgressValid=false;navigationProgressDistance=0f;navigationProgressSegment=0;
        }

        void RebuildNavigationRoute(Vector2 current)
        {
            navigationRoute=BuildNavigationRoute(current,navigationRawTarget);
            navigationHasTarget=navigationRoute!=null && navigationRoute.Count>0;
            navigationNoPath=!navigationHasTarget;
            navigationProgressValid=false;navigationProgressDistance=0f;navigationProgressSegment=0;
            navigationProgressPoint=current;navigationProgressLastPosition=current;navigationRouteOrigin=current;
            navigationFurthest=0;
        }

        void SetNavigationDestination(Vector2 current,Vector2 rawTarget)
        {
            viewingMissionRoute=false;
            if(selectedPlace>=0 && MapBuildings[selectedPlace].entry!=rawTarget)selectedPlace=-1;
            navigationRawTarget=rawTarget;
            navigationTarget=NearestRoadPoint(rawTarget).point;
            navigationArrived=false;
            RebuildNavigationRoute(current);
            RefreshNavigationProgress(current);
        }

        // Navigation belongs to the player state, not the HUD Repaint event.
        // The menu calls this even while HUD rendering is switched off.
        void AdvanceMapNavigation()
        {
            if((!navigationHasTarget && !navigationNoPath) || !player)return;
            Vector3 p=MapPlayerPosition;
            if(navigationNoPath)
            {
                var at=new Vector2(p.x,p.z);
                if((at-navigationRouteOrigin).sqrMagnitude<100)return;
                RebuildNavigationRoute(at);
            }
            RefreshNavigationProgress(new Vector2(p.x,p.z));
        }

        void ProjectNavigationProgress(Vector2 current,out float bestDistance,out float progress,out int segment,out Vector2 point)
        {
            bestDistance=float.PositiveInfinity;progress=0f;segment=0;point=current;
            if(navigationRoute==null || navigationRoute.Count==0)return;
            if(navigationRoute.Count==1)
            {
                point=navigationRoute[0];bestDistance=(point-current).sqrMagnitude;return;
            }
            float accumulated=0f;
            for(int i=1;i<navigationRoute.Count;i++)
            {
                Vector2 a=navigationRoute[i-1],delta=navigationRoute[i]-a;
                float length=delta.magnitude;
                float t=delta.sqrMagnitude>.001f?Mathf.Clamp01(Vector2.Dot(current-a,delta)/delta.sqrMagnitude):0f;
                Vector2 projected=a+delta*t;
                float distance=(projected-current).sqrMagnitude;
                float candidate=accumulated+length*t;
                // At a junction prefer the nearby route progress for ties.
                if(distance<bestDistance-.0001f || (Mathf.Abs(distance-bestDistance)<=.0001f &&
                    Mathf.Abs(candidate-navigationProgressDistance)<Mathf.Abs(progress-navigationProgressDistance)))
                {bestDistance=distance;progress=candidate;segment=i-1;point=projected;}
                accumulated+=length;
            }
        }

        void RefreshNavigationProgress(Vector2 current)
        {
            if(!navigationHasTarget)return;
            const float arrivalRadius=3f;
            if((current-navigationRawTarget).sqrMagnitude<=arrivalRadius*arrivalRadius){ClearMapNavigation();return;}
            if(navigationArrived)
            {
                // Keep the off-road marker without pulling a normally walking
                // player back to the carriageway. A distant respawn/teleport
                // is different: the remaining waypoint needs guidance again.
                float jump=(current-navigationProgressLastPosition).sqrMagnitude;
                navigationProgressLastPosition=current;
                float away=(current-navigationTarget).sqrMagnitude;
                float gap=(navigationRawTarget-navigationTarget).magnitude;
                if(jump<=80f*80f && (!MapDriving || away<18*18 || (current-navigationRawTarget).sqrMagnitude<gap*gap))return;
                navigationArrived=false;RebuildNavigationRoute(current);
            }
            float nearRoad=MapDriving?6.5f:arrivalRadius;
            if((current-navigationTarget).sqrMagnitude<=nearRoad*nearRoad)
            {
                navigationArrived=true;navigationRoute=null;navigationProgressValid=false;navigationProgressLastPosition=current;
                return;
            }
            if(navigationRoute==null || navigationRoute.Count==0)return;
            float moved=(current-navigationProgressLastPosition).sqrMagnitude;
            if(navigationProgressValid && moved<.04f)return;
            bool teleported=navigationProgressValid && moved>80f*80f;
            if(teleported)RebuildNavigationRoute(current);
            if(!navigationHasTarget)return;
            ProjectNavigationProgress(current,out float bestDistance,out float progress,out int segment,out Vector2 point);
            // Avoid recomputing every frame in open desert; recalc after real
            // movement away from the last route origin, or a clear backtrack.
            bool offRoute=bestDistance>10f*10f && (current-navigationRouteOrigin).sqrMagnitude>10f*10f;
            bool backtracking=navigationProgressValid && progress+8f<navigationFurthest;
            if(offRoute || backtracking)
            {
                RebuildNavigationRoute(current);
                if(!navigationHasTarget)return;
                ProjectNavigationProgress(current,out bestDistance,out progress,out segment,out point);
            }
            navigationFurthest=Mathf.Max(navigationFurthest,progress);
            navigationProgressValid=true;navigationProgressLastPosition=current;
            navigationProgressDistance=progress;navigationProgressSegment=segment;navigationProgressPoint=point;
        }
        // Geometry is drawn in absolute physical pixels, after leaving the
        // street group and before labels. A GUI transform cannot skew the clip.
        void DrawRouteStroke(Rect r,Vector2 origin,float size,bool large)
        {
            if(!navigationHasTarget)return;
            if(!navigationLineMaterial)
            {
                var shader=Shader.Find("Hidden/Internal-Colored");
                if(!shader)return;
                navigationLineMaterial=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                navigationLineMaterial.SetInt("_SrcBlend",(int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                navigationLineMaterial.SetInt("_DstBlend",(int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                navigationLineMaterial.SetInt("_Cull",(int)UnityEngine.Rendering.CullMode.Off);
                navigationLineMaterial.SetInt("_ZTest",(int)UnityEngine.Rendering.CompareFunction.Always);
                navigationLineMaterial.SetInt("_ZWrite",0);
            }
            Vector3 p=MapPlayerPosition;
            var here=new Vector2(p.x,p.z);
            Rect clip=Pixels(r);
            Vector2 ScreenPoint(Vector2 at)=>clip.position+PlanPoint(origin,at,size)*scale;
            if(!navigationLineMaterial.SetPass(0))return;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0,Screen.width,Screen.height,0);
            GL.Begin(GL.TRIANGLES);
            float width=Mathf.Max(1.35f,(large?3.2f:2.45f)*scale);
            void Trace(float radius,Color colour)
            {
                GL.Color(colour);
                // Inset the centreline by the radius so the entire round cap
                // stays inside, even on an oblique cut through a corner.
                Rect window=Rect.MinMaxRect(clip.xMin+radius,clip.yMin+radius,clip.xMax-radius,clip.yMax-radius);
                void Mark(Vector2 point)
                {
                    Vector2 prev=point+new Vector2(radius,0);
                    for(int i=1;i<=12;i++)
                    {
                        Vector2 next=point+routeDisc[i]*radius;
                        GL.Vertex(point);GL.Vertex(prev);GL.Vertex(next);prev=next;
                    }
                }
                void Part(Vector2 a,Vector2 b,bool dotted)
                {
                    if(!ClipSegment(a,b,window,out var start,out var end))return;
                    Vector2 line=end-start;
                    float length=line.magnitude;
                    if(length<.1f)return;
                    var dir=line/length;
                    if(dotted)
                    {
                        float step=Mathf.Max(7,10*scale);
                        for(float d=0;d<length;d+=step)Mark(start+dir*d);
                        return;
                    }
                    var side=new Vector2(-dir.y,dir.x)*radius;
                    GL.Vertex(start+side);GL.Vertex(start-side);GL.Vertex(end+side);
                    GL.Vertex(end+side);GL.Vertex(start-side);GL.Vertex(end-side);
                    Mark(start);Mark(end);
                }
                Vector2 prev=ScreenPoint(here);
                if(navigationRoute!=null && navigationProgressValid)
                {
                    var current=ScreenPoint(navigationProgressPoint);
                    Part(prev,current,(here-navigationProgressPoint).sqrMagnitude>100);
                    prev=current;
                    for(int i=navigationProgressSegment+1;i<navigationRoute.Count;i++)
                    {
                        var next=ScreenPoint(navigationRoute[i]);Part(prev,next,false);prev=next;
                    }
                }
                Part(prev,ScreenPoint(navigationRawTarget),true);
            }
            Trace(width+Mathf.Max(1,1.65f*scale),new Color32(37,34,24,255));
            Trace(width,new Color32(255,191,62,255));
            GL.End();GL.PopMatrix();
        }

        static readonly Vector2[] routeDisc=DiscDirections();
        static Vector2[] DiscDirections()
        {
            var v=new Vector2[13];
            for(int i=0;i<v.Length;i++)v[i]=new Vector2(Mathf.Cos(i*Mathf.PI/6),Mathf.Sin(i*Mathf.PI/6));
            return v;
        }
        void DrawNavigationOverlay(Rect r,bool large,float size)
        {
            if(!StreetMapFor(large) || !large && !navigationHasTarget)return;
            var p=MapPlayerPosition;
            var origin=r.size*.5f+(new Vector2(-p.x,p.z)+(large?mapPan:Vector2.zero))*size;
            GUI.BeginGroup(Pixels(r));
            if(navigationHasTarget || navigationNoPath)
            {
                var target=PlanPoint(origin,navigationRawTarget,size);
                if(target.x>=0 && target.y>=0 && target.x<r.width && target.y<r.height)
                {
                    MissionDisc(target,10,Ink);MissionDisc(target,8,Gold);MissionDisc(target,4,Ink);
                }
            }
            if(large)
            {
                Vector2 c=r.size*.5f;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    float d=sign>0?7:-18;
                    Box(c.x-2,c.y+d,4,11,Ink);Box(c.x+d,c.y-2,11,4,Ink);
                    Box(c.x-1,c.y+d,2,11,Ivory);Box(c.x+d,c.y-1,11,2,Ivory);
                }
                if(navigationNoPath)
                    Text(22,r.height-70,r.width-44,38,"Дороги не соединены",21,Gold,true,TextAnchor.MiddleCenter);
            }
            GUI.EndGroup();
        }

        int lastTurn=-1,lastTotal=-1;
        string turnText,totalText;
        int NextManeuver(Vector2 here,out float distance,out float total)
        {
            int move=0;
            distance=total=(navigationRawTarget-here).magnitude;
            if(navigationRoute==null || !navigationProgressValid)return move;
            float approach=(navigationProgressPoint-here).magnitude;
            total=approach;
            if(approach>15){move=3;distance=approach;}
            for(int i=navigationProgressSegment+1;i<navigationRoute.Count;i++)
            {
                var b=navigationRoute[i];var a=navigationRoute[i-1];
                total+=(b-(i==navigationProgressSegment+1?navigationProgressPoint:a)).magnitude;
                if(move!=0 || i+1==navigationRoute.Count || total<1.6f)continue;
                float angle=Vector2.SignedAngle(b-a,navigationRoute[i+1]-b);
                if(Mathf.Abs(angle)<36)continue;
                int node=FindJunction(b);
                // The street survey has control points on every bend.
                // Announce junctions only, not the shape of the road.
                if(node<0 || navigationEdges[node].Count<3)continue;
                move=angle<0?1:2;distance=total;
            }
            float walk=(navigationRawTarget-navigationTarget).magnitude;
            total+=walk;
            if(move==0)distance=total;
            return move;
        }
        static int FindJunction(Vector2 at)
        {
            for(int i=0;i<navigationNodes.Count;i++)if((navigationNodes[i]-at).sqrMagnitude<.04f)return i;
            return -1;
        }
        void DrawTurnCue(Rect mini)
        {
            if(!navigationHasTarget || !StreetMap || !MapDriving)return;
            Vector3 p=MapPlayerPosition;
            int type=NextManeuver(new Vector2(p.x,p.z),out float next,out float total);
            int Bucket(float d)=>d>1000?100*Mathf.RoundToInt(d/100):d>100?10*Mathf.RoundToInt(d/10):Mathf.RoundToInt(d);
            int meters=Bucket(next),trip=Bucket(total);
            if(lastTurn!=meters){lastTurn=meters;turnText=MapDistance(meters);}
            if(lastTotal!=trip){lastTotal=trip;totalText=MapDistance(trip);}
            float x=mini.x,y=mini.y-39;
            Box(x,y,mini.width,36,Black);Box(x,y,4,36,Gold);
            string title=type switch {1=>"Направо",2=>"Налево",3=>"До дороги",_=>"До цели"};
            Text(x+13,y,110,36,title,18,Ivory,true);
            Text(x+120,y,80,36,turnText,18,Gold,true);
            if(type!=0)Text(x+200,y,80,36,totalText,16,Muted,false,Right);
        }

        static bool ClipSegment(Vector2 a, Vector2 b, Rect rect, out Vector2 ca, out Vector2 cb)
        {
            ca = a; cb = b;
            float dx = b.x - a.x, dy = b.y - a.y;
            float t0 = 0f, t1 = 1f;
            bool Clip(float p, float q)
            {
                if (Mathf.Abs(p) < .00001f) return q >= 0f;
                float t = q / p;
                if (p < 0f) { if (t > t1) return false; if (t > t0) t0 = t; }
                else { if (t < t0) return false; if (t < t1) t1 = t; }
                return true;
            }
            if (!Clip(-dx, a.x - rect.xMin) || !Clip(dx, rect.xMax - a.x) ||
                !Clip(-dy, a.y - rect.yMin) || !Clip(dy, rect.yMax - a.y)) return false;
            ca = new Vector2(a.x + t0 * dx, a.y + t0 * dy);
            cb = new Vector2(a.x + t1 * dx, a.y + t1 * dy);
            return true;
        }

    }
}
