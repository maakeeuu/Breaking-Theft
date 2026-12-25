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
        int navigationProgressSegment;
        Vector2 navigationProgressPoint;
        Vector2 navigationProgressLastPosition;
        bool navigationProgressValid;
        float navigationProgressDistance;
        Vector3[] navigationScreenPoints = new Vector3[64];
        Material navigationLineMaterial;
        int navigationScreenPointCount;
        // Extents of the projected RoadNetwork/CityBuildings atlas. The old
        // -12200 value was an X coordinate from a horizontal road, exposing
        // a large empty southern strip while zooming or dragging.
        const float MapMinX=-12450f,MapMaxX=520f,MapMinZ=-11150f,MapMaxZ=520f;

        Vector2 ClampMapPan(Rect mapRect,float size,Vector2 pan)
        {
            if(size<=.001f || !StreetMap)return pan;
            Vector3 p=car!=null && car.Occupied?car.Position:player.position;
            float halfX=mapRect.width/(2f*size),halfZ=mapRect.height/(2f*size);
            float spanX=(MapMaxX-MapMinX)*size,spanZ=(MapMaxZ-MapMinZ)*size;
            if(spanX<=mapRect.width)pan.x=p.x-(MapMinX+MapMaxX)*.5f;
            else pan.x=Mathf.Clamp(pan.x,p.x+halfX-MapMaxX,p.x-halfX-MapMinX);
            if(spanZ<=mapRect.height)pan.y=(MapMinZ+MapMaxZ)*.5f-p.z;
            else pan.y=Mathf.Clamp(pan.y,MapMinZ-p.z+halfZ,MapMaxZ-p.z-halfZ);
            return pan;
        }

        void ZoomMapAt(Rect mapRect, float delta)
        {
            // Allow a genuine district view. 35% was the old hard floor and
            // made the atlas look "broken" when the user tried to see more
            // than the immediate block. Keep a safe lower bound so road
            // strokes and markers remain numerically stable.
            float next=Mathf.Clamp(zoom+delta*.22f,.10f,2.4f);
            if(Mathf.Abs(next-zoom)<.00001f){zoom=next;return;}
            // The yellow crosshair is fixed at the viewport center. Preserve
            // the world under that center while changing scale; recentering
            // mapPan here would incorrectly jump back to the player.
            float nextSize=Mathf.Min(mapRect.width/101f,mapRect.height/52f)*next;
            mapPan=ClampMapPan(mapRect,nextSize,mapPan);
            zoom=next;
        }

        void EnsureNavigationGraph()
        {
            if (navigationGraphBuilt) return;
            navigationGraphBuilt = true;
            for (int i = 0; i < MapRoads.Length; i++)
            {
                AddNavigationNode(MapRoads[i].vertical
                    ? new Vector2(MapRoads[i].coordinate, MapRoads[i].start)
                    : new Vector2(MapRoads[i].start, MapRoads[i].coordinate));
                AddNavigationNode(MapRoads[i].vertical
                    ? new Vector2(MapRoads[i].coordinate, MapRoads[i].end)
                    : new Vector2(MapRoads[i].end, MapRoads[i].coordinate));
            }
            for (int h = 0; h < MapRoads.Length; h++)
            {
                if (MapRoads[h].vertical) continue;
                for (int v = 0; v < MapRoads.Length; v++)
                {
                    if (!MapRoads[v].vertical) continue;
                    if (MapRoads[v].coordinate < MapRoads[h].start || MapRoads[v].coordinate > MapRoads[h].end) continue;
                    if (MapRoads[h].coordinate < MapRoads[v].start || MapRoads[h].coordinate > MapRoads[v].end) continue;
                    AddNavigationNode(new Vector2(MapRoads[v].coordinate, MapRoads[h].coordinate));
                }
            }
            for (int i = 0; i < MapRoads.Length; i++)
            {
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

        int NearestNavigationNode(Vector2 point)
        {
            EnsureNavigationGraph();
            int best = -1; float distance = float.PositiveInfinity;
            for (int i = 0; i < navigationNodes.Count; i++)
            {
                float d = (navigationNodes[i] - point).sqrMagnitude;
                if (d < distance) { distance = d; best = i; }
            }
            return best;
        }

        List<Vector2> FindNavigationRoute(Vector2 from, Vector2 to)
        {
            EnsureNavigationGraph();
            int start = NearestNavigationNode(from), goal = NearestNavigationNode(to);
            if (start < 0 || goal < 0) return null;
            int count = navigationNodes.Count;
            var distance = new float[count]; var previous = new int[count]; var open = new bool[count];
            for (int i = 0; i < count; i++) { distance[i] = float.PositiveInfinity; previous[i] = -1; open[i] = true; }
            distance[start] = 0;
            for (int step = 0; step < count; step++)
            {
                int current = -1; float best = float.PositiveInfinity;
                for (int i = 0; i < count; i++) if (open[i] && distance[i] < best) { best = distance[i]; current = i; }
                if (current < 0 || current == goal) break;
                open[current] = false;
                foreach (int next in navigationEdges[current])
                {
                    float candidate = distance[current] + Vector2.Distance(navigationNodes[current], navigationNodes[next]);
                    if (candidate < distance[next]) { distance[next] = candidate; previous[next] = current; }
                }
            }
            if (previous[goal] < 0 && goal != start) return null;
            var result = new List<Vector2>();
            for (int current = goal; current >= 0; current = previous[current]) result.Add(navigationNodes[current]);
            result.Reverse();
            return result;
        }

        int NearestNodeOnRoadLine(int line, Vector2 point)
        {
            if (line < 0 || line >= MapRoads.Length) return -1;
            var road = MapRoads[line]; int best = -1; float distance = float.PositiveInfinity;
            for (int i = 0; i < navigationNodes.Count; i++)
            {
                Vector2 p = navigationNodes[i];
                bool on = road.vertical ? Mathf.Abs(p.x - road.coordinate) < .2f && p.y >= road.start - .2f && p.y <= road.end + .2f : Mathf.Abs(p.y - road.coordinate) < .2f && p.x >= road.start - .2f && p.x <= road.end + .2f;
                if (!on) continue;
                float d = (p - point).sqrMagnitude;
                if (d < distance) { distance = d; best = i; }
            }
            return best;
        }

        List<Vector2> FindNavigationRouteByNode(int start, int goal)
        {
            EnsureNavigationGraph();
            if (start < 0 || goal < 0) return null;
            int count = navigationNodes.Count;
            var distance = new float[count]; var previous = new int[count]; var open = new bool[count];
            for (int i = 0; i < count; i++) { distance[i] = float.PositiveInfinity; previous[i] = -1; open[i] = true; }
            distance[start] = 0f;
            for (int step = 0; step < count; step++)
            {
                int current = -1; float best = float.PositiveInfinity;
                for (int i = 0; i < count; i++) if (open[i] && distance[i] < best) { best = distance[i]; current = i; }
                if (current < 0 || current == goal) break;
                open[current] = false;
                foreach (int next in navigationEdges[current])
                {
                    float candidate = distance[current] + Vector2.Distance(navigationNodes[current], navigationNodes[next]);
                    if (candidate < distance[next]) { distance[next] = candidate; previous[next] = current; }
                }
            }
            if (previous[goal] < 0 && goal != start) return null;
            var result = new List<Vector2>();
            for (int current = goal; current >= 0; current = previous[current]) result.Add(navigationNodes[current]);
            result.Reverse();
            return result;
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
                Vector2 a = road.vertical ? new Vector2(road.coordinate, road.start) : new Vector2(road.start, road.coordinate);
                Vector2 b = road.vertical ? new Vector2(road.coordinate, road.end) : new Vector2(road.end, road.coordinate);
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
            RoadProjection start = NearestRoadPoint(from);
            RoadProjection goal = NearestRoadPoint(to);
            if (start.line < 0 || goal.line < 0) return null;
            if (start.line == goal.line)
            {
                var direct = new List<Vector2> { start.point };
                if ((goal.point - start.point).sqrMagnitude > .04f) direct.Add(goal.point);
                return direct;
            }
            int startNode = NearestNodeOnRoadLine(start.line, start.point);
            int goalNode = NearestNodeOnRoadLine(goal.line, goal.point);
            List<Vector2> graph = FindNavigationRouteByNode(startNode, goalNode);
            if (graph == null || graph.Count == 0) return null;
            var route = new List<Vector2> { start.point };
            route.AddRange(graph);
            if ((route[route.Count - 1] - goal.point).sqrMagnitude > .04f) route.Add(goal.point);
            return route;
        }
        Vector2 MapWorldAtMouse(Rect mapRect,bool useMouse)
        {
            Vector3 p=car!=null && car.Occupied?car.Position:player.position;
            if(!useMouse || lastMapSize<=.001f)return new Vector2(p.x-mapPan.x,p.z+mapPan.y);
            Vector2 local=mouse-new Vector2(mapRect.x,mapRect.y),centre=mapRect.size*.5f;
            return new Vector2(
                p.x-mapPan.x+(local.x-centre.x)/lastMapSize,
                p.z+mapPan.y-(local.y-centre.y)/lastMapSize);
        }
        bool HandleMapNavigationInput(bool mapRectContains, bool submit)
        {
            if (tab != 0 || !StreetMap) return false;
            if (Hit(KeyCode.Backspace) || Hit(KeyCode.Delete)) { navigationHasTarget = false; navigationNoPath = false; navigationRoute = null; navigationRawTarget = Vector2.zero; navigationProgressValid = false; navigationProgressDistance = 0f; cues.Back(); return true; }
            if (!submit) return false;
            Vector3 p = car != null && car.Occupied ? car.Position : player.position;
            Vector2 cursorWorld = MapWorldAtMouse(new Rect(left,top+180,span-5,651),mapRectContains);
            navigationRawTarget = cursorWorld;
            navigationTarget = NearestRoadPoint(cursorWorld).point;
            navigationRoute = BuildNavigationRoute(new Vector2(p.x, p.z), navigationTarget);
            navigationProgressValid = false; navigationProgressDistance = 0f;
            navigationHasTarget = navigationRoute != null && navigationRoute.Count > 0;
            navigationNoPath = !navigationHasTarget;
            if (navigationHasTarget) cues.Tick();
            return true;
        }
        void RefreshNavigationProgress(Vector2 current)
        {
            if (navigationProgressValid && (current - navigationProgressLastPosition).sqrMagnitude < .04f) return;
            navigationProgressValid = true;
            navigationProgressLastPosition = current;
            if (navigationRoute == null || navigationRoute.Count < 2) { navigationProgressSegment = 0; navigationProgressPoint = current; return; }
            float bestDistance = float.PositiveInfinity, candidateProgress = navigationProgressDistance;
            int candidateSegment = navigationProgressSegment;
            Vector2 candidatePoint = navigationProgressPoint;
            float accumulated = 0f;
            for (int i = 1; i < navigationRoute.Count; i++)
            {
                Vector2 a = navigationRoute[i - 1], b = navigationRoute[i], delta = b - a;
                float length = delta.magnitude;
                float t = delta.sqrMagnitude > .001f ? Mathf.Clamp01(Vector2.Dot(current - a, delta) / delta.sqrMagnitude) : 0f;
                Vector2 projected = a + delta * t;
                float distance = (projected - current).sqrMagnitude;
                float progress = accumulated + length * t;
                if (distance < bestDistance) { bestDistance = distance; candidateProgress = progress; candidateSegment = i - 1; candidatePoint = projected; }
                accumulated += length;
            }
            if (candidateProgress + .001f >= navigationProgressDistance)
            {
                navigationProgressDistance = candidateProgress;
                navigationProgressSegment = candidateSegment;
                navigationProgressPoint = candidatePoint;
            }
        }
        void DrawNavigationOverlay(Rect r, bool large, float size)
        {
            // Route/cursor are map-screen affordances. Do not leak them into
            // the normal gameplay HUD after the map is closed.
            if (!StreetMap) return;
            if (!large && !navigationHasTarget) return;
            Vector3 p = car != null && car.Occupied ? car.Position : player.position;
            Vector2 origin = r.size * .5f + new Vector2(-p.x + mapPan.x, p.z + mapPan.y) * size;
            GUI.BeginGroup(Pixels(r));
            if (large)
            {
                Vector2 c = r.size * .5f;
                Color cursor = new Color32(246, 199, 99, 235);
                Box(new Rect(c.x - 1, c.y - 17, 2, 34), cursor);
                Box(new Rect(c.x - 17, c.y - 1, 34, 2), cursor);
            }
            if (navigationNoPath && large)
                Text(22, r.height - 70, r.width - 44, 38, "No road route", 21, Gold, true, TextAnchor.MiddleCenter);
            if (!navigationHasTarget || navigationRoute == null || navigationRoute.Count == 0) { GUI.EndGroup(); return; }
            Vector2 current=new Vector2(p.x,p.z);
            RefreshNavigationProgress(current);
            Vector2 progressPoint=navigationProgressPoint;
            int progressSegment=navigationProgressSegment;

            // Keep the user's actual destination marker where they placed it;
            // the route itself still ends at the snapped road point.
            Vector2 markerWorld = navigationRawTarget;
            if (markerWorld == Vector2.zero) markerWorld = navigationTarget;
            Vector2 target = origin + new Vector2(markerWorld.x, -markerWorld.y) * size;
            Box(new Rect(target.x - 9, target.y - 9, 18, 18), new Color32(246, 199, 99, 255));
            Box(new Rect(target.x - 5, target.y - 5, 10, 10), Ink);
            GUI.EndGroup();
            DrawNavigationPolyline(r, origin, size, current, progressPoint, progressSegment);
        }

        void DrawNavigationPolyline(Rect r, Vector2 origin, float size, Vector2 current, Vector2 progressPoint, int progressSegment)
        {
            if (navigationLineMaterial == null)
            {
                Shader shader = Shader.Find("Hidden/Internal-Colored");
                if (!shader) return;
                navigationLineMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                navigationLineMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                navigationLineMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                navigationLineMaterial.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                navigationLineMaterial.SetInt("_ZWrite", 0);
            }
            navigationScreenPointCount = 0;
            AddNavigationScreenPoint(r, origin, size, current);
            AddNavigationScreenPoint(r, origin, size, progressPoint);
            for (int i = progressSegment + 1; i < navigationRoute.Count; i++)
                AddNavigationScreenPoint(r, origin, size, navigationRoute[i]);
            if (navigationScreenPointCount < 2) return;
            navigationLineMaterial.SetPass(0);
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, Screen.width, Screen.height, 0);
            GL.Begin(GL.LINES);
            GL.Color(new Color32(246, 199, 99, 235));
            Rect clip = new Rect(r.x * scale, r.y * scale, r.width * scale, r.height * scale);
            for (int i = 1; i < navigationScreenPointCount; i++)
            {
                Vector2 a = navigationScreenPoints[i - 1], b = navigationScreenPoints[i];
                if (!ClipSegment(a, b, clip, out Vector2 ca, out Vector2 cb)) continue;
                GL.Vertex(ca); GL.Vertex(cb);
            }
            GL.End();
            GL.PopMatrix();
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

        void AddNavigationScreenPoint(Rect r, Vector2 origin, float size, Vector2 world)
        {
            if (navigationScreenPointCount >= navigationScreenPoints.Length) return;
            Vector2 local = origin + new Vector2(world.x, -world.y) * size;
            navigationScreenPoints[navigationScreenPointCount++] = new Vector3(r.x * scale + local.x * scale, r.y * scale + local.y * scale, 0f);
        }
    }
}

