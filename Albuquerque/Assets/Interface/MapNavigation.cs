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
        Vector2 navigationTarget;
        bool navigationHasTarget;
        bool navigationNoPath;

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

        bool HandleMapNavigationInput(bool mapRectContains, bool submit)
        {
            if (tab != 0 || !StreetMap) return false;
            if (Hit(KeyCode.Backspace) || Hit(KeyCode.Delete)) { navigationHasTarget = false; navigationNoPath = false; navigationRoute = null; cues.Back(); return true; }
            if (!submit) return false;
            Vector3 p = car != null && car.Occupied ? car.Position : player.position;
            Vector2 cursorWorld = new Vector2(p.x - mapPan.x, p.z + mapPan.y);
            int node = NearestNavigationNode(cursorWorld);
            if (node < 0) return true;
            navigationTarget = navigationNodes[node];
            navigationRoute = FindNavigationRoute(new Vector2(p.x, p.z), navigationTarget);
            navigationHasTarget = navigationRoute != null && navigationRoute.Count > 0;
            navigationNoPath = !navigationHasTarget;
            if (navigationHasTarget) cues.Tick();
            return true;
        }

        void DrawNavigationOverlay(Rect r, bool large, float size)
        {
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
            for (int i = 1; i < navigationRoute.Count; i++)
            {
                Vector2 a = origin + new Vector2(navigationRoute[i - 1].x, -navigationRoute[i - 1].y) * size;
                Vector2 b = origin + new Vector2(navigationRoute[i].x, -navigationRoute[i].y) * size;
                Vector2 delta = b - a; float length = delta.magnitude;
                if (length < .1f) continue;
                int steps = Mathf.Clamp(Mathf.CeilToInt(length / 8f), 1, 180);
                for (int s = 0; s <= steps; s++)
                {
                    Vector2 q = Vector2.Lerp(a, b, s / (float)steps);
                    Box(new Rect(q.x - 3.2f, q.y - 3.2f, 6.4f, 6.4f), new Color32(246, 199, 99, 235));
                }
            }
            Vector2 target = origin + new Vector2(navigationTarget.x, -navigationTarget.y) * size;
            Box(new Rect(target.x - 9, target.y - 9, 18, 18), new Color32(246, 199, 99, 255));
            Box(new Rect(target.x - 5, target.y - 5, 10, 10), Ink);
            GUI.EndGroup();
        }
    }
}





