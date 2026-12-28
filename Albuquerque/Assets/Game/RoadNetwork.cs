using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // Keep continuous asphalt in coarse 2.5 km tiles. Subpixel paint uses
    // finer sectors, independent of the physical road and camera clip limit.
    internal sealed class RoadNetwork : IDisposable
    {
        const float Limit = 12500f;
        const float Tile = 2500f;
        const float Surface = -.045f;
        const float ShoulderExtraWidth = 2.2f;
        const float PaintWidth = .075f;
        const int DashesPerSector = 32; // 512 m along one road
        const float BlockMinX = -7.0f;
        const float BlockMaxX = 22.2f;
        const float BlockMinZ = -18.0f;
        const float BlockMaxZ = 21.0f;
        const float OldStreetMinX = -55f;
        const float OldStreetMaxX = 60f;
        const float OldStreetMinZ = -29.65f;
        const float OldStreetMaxZ = -17.92f;

        readonly GameObject root = new("Open road network");
        // MeshFilters do not own their sharedMesh. Dispose only
        // these runtime meshes, never the imported street materials.
        readonly List<Mesh> meshes = new();
        readonly Material asphalt;
        readonly Material marking;
        readonly List<(MeshRenderer renderer, Bounds bounds)> paintSectors = new();
        Vector3 lastEye;
        float lastReach = -1;

        internal void UpdateVisibility(Camera view)
        {
            // Use output pixels rather than the dynamic render resolution.
            // A corner can be considerably farther than the centre at wide FOV.
            var eye = view.transform.position;
            float slope = Mathf.Tan(view.fieldOfView * (.5f * Mathf.Deg2Rad));
            float depth = PaintWidth * view.pixelHeight / (2 * slope * .25f);
            float reach = Mathf.Min(depth, view.farClipPlane) *
                Mathf.Sqrt(1 + slope * slope * (1 + view.aspect * view.aspect)) + 16f;
            if (Mathf.Abs(lastReach - reach) < 4f && (eye - lastEye).sqrMagnitude < 64f) return;
            lastEye = eye;
            lastReach = reach;
            float enter = reach * reach, leave = (reach + 48f) * (reach + 48f);
            foreach (var (renderer, bounds) in paintSectors)
            {
                float distance = bounds.SqrDistance(eye);
                if (distance > leave && renderer.enabled) renderer.enabled = false;
                else if (distance < enter && !renderer.enabled) renderer.enabled = true;
            }
        }

        readonly struct Line
        {
            internal readonly float coordinate;
            internal readonly float start;
            internal readonly float end;
            internal readonly float width;
            internal readonly bool major;
            internal Line(float coordinate, float start, float end, float width, bool major)
            {
                this.coordinate = coordinate;
                this.start = start;
                this.end = end;
                this.width = width;
                this.major = major;
            }
        }

        static readonly Line[] Horizontal = BuildLines(false);
        static readonly Line[] Vertical = BuildLines(true);

        static Line[] BuildLines(bool vertical)
        {
            var result = new List<Line>();
            void Add(float coordinate, float start, float end, float width, bool major)
                => result.Add(new Line(coordinate, Mathf.Min(start, end), Mathf.Max(start, end), width, major));

            // Coordinates use a 0.9 scale of the verified Albuquerque routes.
            // This keeps the 25 km square inclusive of the north-east and south
            // valley clusters while retaining the existing house scale.
            if (!vertical)
            {
                // Piermont / Comanche / Menaul style east-west collectors.
                Add(-22.7f, 60f, 330f, 8f, false);       // connect the test street to Eubank
                Add(-1800f, -2500f, 330f, 14f, true);    // Menaul approach to A1A
                Add(-3855f, -12200f, -2500f, 14f, true); // south valley approach
                Add(-11150f, -12450f, -11900f, 8f, false); // Los Pollos frontage
                Add(-3855f, -10850f, -10200f, 8f, false);  // Jesse frontage
                Add(320f, 170f, 520f, 8f, false);        // Saul office frontage
            }
            else
            {
                // Eubank is the north-east spine. Its short branches preserve
                // the real separation between the home, A1A and Saul clusters.
                Add(330f, -1800f, 430f, 14f, true);
                Add(-2500f, -3855f, -1800f, 14f, true);
                Add(-10200f, -10550f, -3855f, 14f, true);
                Add(-12200f, -11150f, -3855f, 14f, true);
                Add(75f, -2080f, -1650f, 8f, true);     // A1A access loop
                Add(330f, 120f, 520f, 8f, false);       // Saul access loop
                Add(-10550f, -4050f, -3650f, 8f, false); // Jesse access loop
            }
            return result.ToArray();
        }

        // Return value copies so HUD/navigation can share the same surveyed
        // road segments without being able to reorder or mutate our arrays.
        internal static IEnumerable<(bool vertical, float coordinate, float start, float end, float width, bool major)> Segments()
        {
            foreach (var line in Horizontal)
                yield return (false, line.coordinate, line.start, line.end, line.width, line.major);
            foreach (var line in Vertical)
                yield return (true, line.coordinate, line.start, line.end, line.width, line.major);
        }

        static Material FindMaterial(string name)
        {
            var renderer = GameObject.Find(name)?.GetComponent<Renderer>();
            return renderer ? renderer.sharedMaterial : null;
        }

        internal static bool IsBlocked(Vector3 point)
        {
            // The authored residence, garage and pool already own this space.
            // The public road immediately south of the property remains open.
            if (point.x >= BlockMinX && point.x <= BlockMaxX &&
                point.z >= BlockMinZ && point.z <= BlockMaxZ) return true;
            return point.x >= OldStreetMinX && point.x <= OldStreetMaxX &&
                   point.z >= OldStreetMinZ && point.z <= OldStreetMaxZ;
        }

        internal static bool TryHeight(Vector3 point, out float height)
        {
            height = Surface;
            return Covers(point, 0f);
        }

        // Visual pavement includes the slightly wider asphalt shoulder. This
        // query affects surface effects, not the existing road height/collider.
        internal static bool IsPaved(Vector3 point) => Covers(point, ShoulderExtraWidth);

        // The visible strip is wider than the collider. Loose gravel only
        // begins beyond its outer edge, for two metres on either side.
        internal static bool WithinVerge(Vector3 point) => Covers(point, ShoulderExtraWidth + 4f);

        static bool Covers(Vector3 point, float extraWidth)
        {
            if (IsBlocked(point)) return false;
            foreach (var line in Horizontal)
                if (point.x >= line.start && point.x <= line.end &&
                    Mathf.Abs(point.z - line.coordinate) <= (line.width + extraWidth) * .5f) return true;
            foreach (var line in Vertical)
                if (point.z >= line.start && point.z <= line.end &&
                    Mathf.Abs(point.x - line.coordinate) <= (line.width + extraWidth) * .5f) return true;
            return false;
        }

        internal RoadNetwork()
        {
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            asphalt = FindMaterial("Street__FtTar");
            marking = FindMaterial("Street__FtCement");
            for (int ix = 0; ix < 10; ix++)
                for (int iz = 0; iz < 10; iz++) BuildTile(ix, iz);
        }

        void BuildTile(int ix, int iz)
        {
            float x0 = ix * Tile - Limit;
            float x1 = x0 + Tile;
            float z0 = iz * Tile - Limit;
            float z1 = z0 + Tile;
            var road = new List<Vector3>();
            var roadIndices = new List<int>();
            var paint = new List<Vector3>();
            var paintIndices = new List<int>();
            var colliders = new List<(bool vertical, float coordinate, float start, float end, float width)>();

            foreach (var line in Horizontal)
            {
                // Own shared tile borders once to avoid duplicate meshes and
                // colliders at every 2.5 km seam.
                if (line.coordinate < z0 || line.coordinate > z1 ||
                    (line.coordinate == z1 && iz != 9)) continue;
                float start = Mathf.Max(x0, line.start), end = Mathf.Min(x1, line.end);
                if (end > start) AddParts(false, line.coordinate, start, end, line, road, roadIndices, paint, paintIndices, colliders);
            }
            foreach (var line in Vertical)
            {
                if (line.coordinate < x0 || line.coordinate > x1 ||
                    (line.coordinate == x1 && ix != 9)) continue;
                float start = Mathf.Max(z0, line.start), end = Mathf.Min(z1, line.end);
                if (end > start) AddParts(true, line.coordinate, start, end, line, road, roadIndices, paint, paintIndices, colliders);
            }

            CreateSurface($"Road asphalt {ix},{iz}", road, roadIndices, asphalt);
            foreach (var segment in colliders)
            {
                var obj = new GameObject("Road collision");
                obj.transform.SetParent(root.transform, false);
                var box = obj.AddComponent<BoxCollider>();
                box.center = segment.vertical
                    ? new Vector3(segment.coordinate, Surface - .25f, (segment.start + segment.end) * .5f)
                    : new Vector3((segment.start + segment.end) * .5f, Surface - .25f, segment.coordinate);
                box.size = segment.vertical
                    ? new Vector3(segment.width, .5f, segment.end - segment.start)
                    : new Vector3(segment.end - segment.start, .5f, segment.width);
            }
        }

        void AddParts(bool vertical, float coordinate, float start, float end, Line line,
                      List<Vector3> road, List<int> roadIndices,
                      List<Vector3> paint, List<int> paintIndices,
                      List<(bool vertical, float coordinate, float start, float end, float width)> colliders)
        {
            var ranges = new List<Vector2> { new(start, end) };
            // The authored street owns this strip. Leave it intact so its
            // curb, slope and collision remain the single source of truth.
            if (!vertical && coordinate >= OldStreetMinZ && coordinate <= OldStreetMaxZ)
                Split(ranges, OldStreetMinX, OldStreetMaxX);
            if (vertical && coordinate >= OldStreetMinX && coordinate <= OldStreetMaxX)
                Split(ranges, OldStreetMinZ, OldStreetMaxZ);
            if (!vertical && coordinate >= BlockMinZ && coordinate <= BlockMaxZ)
                Split(ranges, BlockMinX, BlockMaxX);
            if (vertical && coordinate >= BlockMinX && coordinate <= BlockMaxX)
                Split(ranges, BlockMinZ, BlockMaxZ);
            // Road shoulders have the same material and world-space UVs.
            // The Jesse and Saul access lanes partly overlap wider roads.
            // Omit their covered asphalt while retaining all gameplay boxes.
            var visible = new List<Vector2>(ranges);
            foreach (var prior in colliders)
                if (prior.vertical == vertical && prior.coordinate == coordinate && prior.width >= line.width)
                    Split(visible, prior.start, prior.end);
            foreach (var piece in visible)
                AddStrip(vertical, coordinate, piece.x, piece.y, line.width + ShoulderExtraWidth, Surface + .002f, road, roadIndices);

            foreach (var range in ranges)
            {
                if (range.y - range.x < 2f) continue;
                colliders.Add((vertical, coordinate, range.x, range.y, line.width));
                if (!line.major || !marking) continue;
                float cursor = range.x + 8f;
                while (cursor < range.y - 3f)
                {
                    float dashEnd = Mathf.Min(cursor + 7f, range.y);
                    AddQuad(vertical, coordinate, cursor, dashEnd, PaintWidth, Surface + .006f, paint, paintIndices);
                    cursor += 16f;
                    if (paint.Count < 4 * DashesPerSector && cursor < range.y - 3f) continue;
                    var renderer = CreateSurface($"Road markings {paintSectors.Count}", paint, paintIndices, marking);
                    renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    paintSectors.Add((renderer, renderer.bounds));
                    paint.Clear();
                    paintIndices.Clear();
                }
            }
        }

        static void Split(List<Vector2> ranges, float blockStart, float blockEnd)
        {
            for (int i = ranges.Count - 1; i >= 0; i--)
            {
                var r = ranges[i];
                if (r.y <= blockStart || r.x >= blockEnd) continue;
                ranges.RemoveAt(i);
                if (r.x < blockStart) ranges.Add(new Vector2(r.x, blockStart));
                if (r.y > blockEnd) ranges.Add(new Vector2(blockEnd, r.y));
            }
        }

        static void AddQuad(bool vertical, float coordinate, float start, float end, float width, float y,
                            List<Vector3> vertices, List<int> indices)
        {
            int first = vertices.Count;
            float half = width * .5f;
            if (vertical)
            {
                vertices.Add(new Vector3(coordinate - half, y, start));
                vertices.Add(new Vector3(coordinate + half, y, start));
                vertices.Add(new Vector3(coordinate + half, y, end));
                vertices.Add(new Vector3(coordinate - half, y, end));
            }
            else
            {
                vertices.Add(new Vector3(start, y, coordinate - half));
                vertices.Add(new Vector3(end, y, coordinate - half));
                vertices.Add(new Vector3(end, y, coordinate + half));
                vertices.Add(new Vector3(start, y, coordinate + half));
            }
            indices.Add(first); indices.Add(first + 2); indices.Add(first + 1);
            indices.Add(first); indices.Add(first + 3); indices.Add(first + 2);
        }

        static void AddStrip(bool vertical, float coordinate, float start, float end, float width, float y,
                             List<Vector3> vertices, List<int> indices)
        {
            const float MaxSegment = 200f;
            for (float cursor = start; cursor < end - .01f; cursor += MaxSegment)
                AddQuad(vertical, coordinate, cursor, Mathf.Min(cursor + MaxSegment, end), width, y, vertices, indices);
        }

        MeshRenderer CreateSurface(string name, List<Vector3> vertices, List<int> indices, Material material)
        {
            if (vertices.Count == 0 || !material) return null;
            var obj = new GameObject(name);
            obj.transform.SetParent(root.transform, false);
            var mesh = new Mesh { name = name };
            meshes.Add(mesh);
            mesh.indexFormat = vertices.Count > 65534 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            // Continue the authored Street__FtTar projection in world metres.
            // These offsets come from the mesh's UV0, not the material tiling.
            // Each tile and shoulder samples the same phase at shared positions.
            var uv = new List<Vector2>(vertices.Count);
            foreach (var v in vertices)
                uv.Add(new Vector2((float)(v.x / .89 - 3.12172656), (float)(v.z / .89 + 26.29775416)));
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0, true);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = obj.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            mesh.UploadMeshData(true);
            return renderer;
        }

        public void Dispose()
        {
            if (root) UnityEngine.Object.Destroy(root);
            foreach (var mesh in meshes)
                if (mesh) UnityEngine.Object.Destroy(mesh);
            meshes.Clear();
            paintSectors.Clear();
        }
    }
}
