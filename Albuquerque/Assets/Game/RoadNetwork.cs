using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // A lightweight road skeleton for the open desert. Geometry is split into
    // 2.5 km tiles so distant sections can be culled by Unity's normal bounds.
    // Buildings and authored yard geometry remain holes in this network.
    internal sealed class RoadNetwork : IDisposable
    {
        const float Limit = 12500f;
        const float Tile = 2500f;
        const float Surface = -.045f;
        const float ShoulderExtraWidth = 2.2f;
        const float BlockMinX = -7.0f;
        const float BlockMaxX = 22.2f;
        const float BlockMinZ = -18.0f;
        const float BlockMaxZ = 21.0f;
        const float OldStreetMinX = -55f;
        const float OldStreetMaxX = 60f;
        const float OldStreetMinZ = -29.65f;
        const float OldStreetMaxZ = -17.92f;

        readonly GameObject root = new("Open road network");
        readonly List<GameObject> generated = new();
        // MeshFilter/MeshCollider do not own their sharedMesh. Dispose only
        // these runtime meshes, never the imported street materials.
        readonly List<Mesh> meshes = new();
        readonly Material asphalt;
        readonly Material shoulder;
        readonly Material marking;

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
                Add(-34.506f, 300f, 330f, 10.1f, false); // transition outside the surveyed core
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
            // FtPave is the bright concrete used by the residence paths. It
            // covered most of the new carriageway and made the open-world
            // roads read as white. Keep the same dark tar finish as the
            // authored street for both layers. The second layer still keeps
            // the road edge slightly wider without a material seam.
            shoulder = asphalt;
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
            var edge = new List<Vector3>();
            var edgeIndices = new List<int>();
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
                if (end > start) AddParts(ix, iz, false, line.coordinate, start, end, line, road, roadIndices, edge, edgeIndices, paint, paintIndices, colliders);
            }
            foreach (var line in Vertical)
            {
                if (line.coordinate < x0 || line.coordinate > x1 ||
                    (line.coordinate == x1 && ix != 9)) continue;
                float start = Mathf.Max(z0, line.start), end = Mathf.Min(z1, line.end);
                if (end > start) AddParts(ix, iz, true, line.coordinate, start, end, line, road, roadIndices, edge, edgeIndices, paint, paintIndices, colliders);
            }

            CreateSurface($"Road asphalt {ix},{iz}", road, roadIndices, asphalt, true);
            CreateSurface($"Road shoulders {ix},{iz}", edge, edgeIndices, shoulder, false);
            CreateSurface($"Road markings {ix},{iz}", paint, paintIndices, marking, false);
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
                generated.Add(obj);
            }
        }

        void AddParts(int ix, int iz, bool vertical, float coordinate, float start, float end, Line line,
                      List<Vector3> road, List<int> roadIndices, List<Vector3> edge, List<int> edgeIndices,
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
            foreach (var range in ranges)
            {
                if (range.y - range.x < 2f) continue;
                // Keep physics triangles comfortably below PhysX's 500-unit
                // warning threshold while preserving a single tile collider.
                AddStrip(vertical, coordinate, range.x, range.y, line.width, Surface, road, roadIndices);
                AddStrip(vertical, coordinate, range.x, range.y, line.width + ShoulderExtraWidth, Surface + .002f, edge, edgeIndices);
                colliders.Add((vertical, coordinate, range.x, range.y, line.width));
                if (!line.major) continue;
                float cursor = range.x + 8f;
                while (cursor < range.y - 3f)
                {
                    float dashEnd = Mathf.Min(cursor + 7f, range.y);
                    AddQuad(vertical, coordinate, cursor, dashEnd, .075f, Surface + .006f, paint, paintIndices);
                    cursor += 16f;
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

        void CreateSurface(string name, List<Vector3> vertices, List<int> indices, Material material, bool collider)
        {
            if (vertices.Count == 0 || !material) return;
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
            mesh.RecalculateBounds();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            obj.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider) obj.AddComponent<MeshCollider>().sharedMesh = mesh;
            generated.Add(obj);
        }

        public void Dispose()
        {
            if (root) UnityEngine.Object.Destroy(root);
            foreach (var obj in generated)
                if (obj) UnityEngine.Object.Destroy(obj);
            generated.Clear();
            foreach (var mesh in meshes)
                if (mesh) UnityEngine.Object.Destroy(mesh);
            meshes.Clear();
        }
    }
}
