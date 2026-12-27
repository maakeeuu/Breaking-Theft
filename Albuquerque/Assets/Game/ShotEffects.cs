using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace ABQ
{
    // Same winding for smoke, muzzle flashes, marks, dust and folded paper.
    // Keep the index buffer when the live count stays constant. Only bounds
    // and vertex data change as those particles move.
    internal static class BillboardBatch
    {
        static readonly ushort[] indices = CreateIndices(Mathf.Max(DesertDust.MaxQuads,
            Mathf.Max(ShotEffects.MaxQuads, CarExhaustVfx.MaxQuads)));

        static ushort[] CreateIndices(int count)
        {
            var data = new ushort[count * 6];
            for (int i = 0, v = 0; i < data.Length; i += 6, v += 4)
            {
                data[i] = data[i + 3] = (ushort)v;
                data[i + 1] = (ushort)(v + 1);
                data[i + 2] = data[i + 4] = (ushort)(v + 2);
                data[i + 5] = (ushort)(v + 3);
            }
            return data;
        }

        internal static void Upload(Mesh mesh, List<Vector3> vertices, List<Color> colors)
        {
            int previous = mesh.vertexCount;
            if (previous > vertices.Count) mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            if (previous != vertices.Count)
                mesh.SetIndices(indices, 0, vertices.Count / 4 * 6, MeshTopology.Triangles, 0, true);
            else mesh.RecalculateBounds();
        }
    }

    // One world-space mesh for all marks and particles. A burst never creates
    // individual objects, colliders or lights, and old marks are recycled.
    internal sealed class ShotEffects : System.IDisposable
    {
        const int MarkLimit = 64, PoolSize = 96;
        internal const int MaxQuads = MarkLimit + PoolSize;
        const int Capacity = 4 * MaxQuads;
        enum Shape { Mark, Mist, Chip, Spark, Flame }

        struct Quad
        {
            public Shape shape;
            public Vector3 point, axis, velocity;
            public Color color;
            public float size, age, lifetime, angle;
        }

        readonly GameObject root;
        readonly Transform view;
        readonly Light light;
        readonly Material material;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Quad[] marks = new Quad[MarkLimit], particles = new Quad[PoolSize];
        readonly Transform[] anchors = new Transform[MarkLimit];
        readonly List<Vector3> vertices = new(Capacity);
        readonly List<Color> colors = new(Capacity);
        readonly List<Vector4> uv = new(Capacity);
        readonly System.Random random = new();
        int markHead, retained, moving, count;
        float flashAge = 1;
        internal int ImpactCount { get; private set; }

        public ShotEffects(Transform actor)
        {
            view = actor.GetComponent<Walk>().view.transform;
            root = new GameObject("Shot effects", typeof(MeshFilter), typeof(MeshRenderer));
            mesh = new Mesh { name = "LCR transients" };
            mesh.MarkDynamic();
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.GetComponent<MeshRenderer>();
            material = new Material(Resources.Load<Shader>("NM/ShotFx"));
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.rayTracingMode = UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            renderer.enabled = false;

            var source = new GameObject("Muzzle light");
            source.transform.SetParent(root.transform, false);
            light = source.AddComponent<Light>();
            var hd = source.AddComponent<HDAdditionalLightData>();
            light.type = LightType.Point;
            light.lightUnit = LightUnit.Candela;
            light.shapeRadius = .035f;
            light.range = 2.85f;
            light.color = new Color(1f, .68f, .34f);
            hd.EnableShadows(false);
            light.enabled = false;
        }

        float Roll(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

        void Emit(Shape type, Vector3 start, Vector3 speed, Color tint, float radius, float life)
        {
            if (count == PoolSize) particles[0] = particles[--count];
            particles[count++] = new Quad {
                shape = type, point = start, velocity = speed, color = tint,
                size = radius, lifetime = life, angle = Roll(-3.14f, 3.14f)
            };
        }

        public void Flash(Vector3 muzzle, Vector3 forward)
        {
            flashAge = 0;
            light.transform.position = muzzle + forward * .065f;
            light.intensity = 165f;
            light.enabled = true;
            Emit(Shape.Flame, muzzle + forward * .047f, forward * .74f,
                new Color(1f, .51f, .13f), Roll(.085f, .12f), .082f);
            for (int i = 0; i < 6; i++)
            {
                var drift = new Vector3(Roll(-.13f,.13f), Roll(.13f,.31f), Roll(-.14f,.14f));
                Emit(Shape.Mist, muzzle + forward * .022f, drift + forward * Roll(.07f, .44f),
                    new Color(.53f, .50f, .46f, .23f), Roll(.06f,.12f), Roll(.34f,.78f));
            }
            Rebuild();
        }

        public void Impact(RaycastHit hit)
        {
            string key = hit.collider.name;
            bool mobile = key.StartsWith("EntryLeaf__") || key.StartsWith("Slider__")
                || key.StartsWith("GarageLeaf__") || key.StartsWith("UtilityLeaf__")
                || key.StartsWith("Hatch__") || key.StartsWith("Springboard__");
            int split = key.LastIndexOf("__", System.StringComparison.Ordinal);
            if (split >= 0) key = key.Substring(split + 2);
            ImpactCount++;
            if (key == "YWater")
            {
                for (int i = 0; i < 9; i++)
                {
                    var spray = new Vector3(Roll(-.46f,.46f), Roll(.7f,1.9f), Roll(-.46f,.46f));
                    Emit(Shape.Chip, hit.point, spray, new Color(.65f,.87f,1f,.79f),
                        Roll(.006f,.014f), Roll(.13f,.31f));
                }
                Rebuild();
                return;
            }
            bool metal = key is "Tin" or "Brass" or "Cast" or "GTrack" or "GCorrugated" or "Enamel"
                or "LnSterling" or "LnLead" || key.StartsWith("LnBrass");
            bool wood = key is "Walnut" or "Pecan" or "Oak" or "Cherry" or "Mahogany" or "Cane"
                or "LnChestnut" or "LnCane" || key.StartsWith("LnWalnut");
            bool fabric = key is "Flax" or "Runner" or "Woven" or "Cotton" or "GMat" or "BedLinen"
                or "QuiltBlue" or "QuiltRose" or "Denim" or "Coverlet" or "JuniorDrape" or "TealWeave";
            Color tint = metal ? new Color(.54f, .55f, .57f)
                : wood ? new Color(.49f, .27f, .11f)
                : key.StartsWith("Brick") ? new Color(.53f, .19f, .09f)
                : fabric ? new Color(.25f,.19f,.17f)
                : new Color(.64f, .56f, .45f);
            var normal = hit.normal.normalized;
            var point = hit.point + normal * .0014f;
            if (anchors[markHead]) moving--;
            Transform anchor = anchors[markHead] = mobile ? hit.collider.transform : null;
            if (anchor) moving++;
            marks[markHead] = new Quad {
                shape = Shape.Mark, color = tint,
                point = anchor ? anchor.InverseTransformPoint(point) : point,
                axis = anchor ? anchor.InverseTransformDirection(normal) : normal,
                size = Roll(.016f, .024f) * (metal || fabric ? .79f : 1f),
                angle = Roll(-3.14f, 3.14f)
            };
            markHead = (markHead + 1) % MarkLimit;
            retained = Mathf.Min(retained + 1, MarkLimit);

            var u = Vector3.Cross(normal, Mathf.Abs(normal.y) > .9f ? Vector3.right : Vector3.up).normalized;
            var v = Vector3.Cross(normal, u);
            for (int i = 0; i < (fabric ? 3 : 12); i++)
            {
                var dir = (normal * Roll(.36f, 1f) + u * Roll(-1f,1f) + v * Roll(-1f,1f)).normalized;
                if (i < (metal ? 2 : 5))
                {
                    Color dust = tint;
                    dust.a = fabric ? .14f : .31f;
                    Emit(Shape.Mist, point + normal * .012f, dir * Roll(.17f,.52f),
                        dust, Roll(.07f,.145f), Roll(.25f,.55f));
                }
                else if (metal)
                    Emit(Shape.Spark, point, dir * Roll(1f, 3f),
                        new Color(1f, Roll(.34f, .73f), .07f), Roll(.013f,.047f), Roll(.08f,.23f));
                else
                    Emit(Shape.Chip, point, dir * Roll(.65f,1.9f),
                        tint, Roll(.003f, wood ? .013f : .008f), Roll(.13f,.44f));
            }
            Rebuild();
        }

        public void Tick(float dt)
        {
            if (dt <= 0f || !root) return;
            if (light.enabled)
            {
                flashAge += dt;
                float fade = Mathf.Clamp01(1f - flashAge / .095f);
                light.intensity = 165f * fade * fade;
                light.enabled = fade > 0;
            }
            if (count == 0) return;
            for (int i = count - 1; i >= 0; i--)
            {
                ref var p = ref particles[i];
                p.age += dt;
                if (p.age >= p.lifetime) { p = particles[--count]; continue; }
                if (p.shape == Shape.Mist)
                {
                    p.velocity *= Mathf.Exp(-dt * 2.6f);
                    p.velocity.y += dt * .34f;
                }
                else if (p.shape != Shape.Flame)
                {
                    p.velocity.y -= dt * 7.5f;
                    p.angle += dt * 9f;
                }
                p.point += p.velocity * dt;
            }
            Rebuild();
        }

        // Called after the doors, board and hatch have moved. These transforms
        // belong to the dedicated hit proxies, never to the visible door panels.
        public void SyncMarks()
        {
            if (moving == 0) return;
            for (int i = 0; i < retained; i++)
                if (anchors[i] && anchors[i].hasChanged) { Rebuild(); break; }
        }

        void Rebuild()
        {
            renderer.enabled = retained + count > 0;
            if (!renderer.enabled) return;
            vertices.Clear(); colors.Clear(); uv.Clear();
            for (int i = 0; i < retained; i++) Draw(marks[i], anchors[i], default, default);
            var rotation = view.rotation;
            var forward = rotation * Vector3.forward;
            var right = rotation * Vector3.right;
            for (int i = 0; i < count; i++) Draw(particles[i], null, forward, right);
            BillboardBatch.Upload(mesh, vertices, colors);
            mesh.SetUVs(0, uv);
        }

        void Draw(Quad p, Transform anchor, Vector3 forward, Vector3 right)
        {
            bool fixedMark = p.shape == Shape.Mark;
            float t = fixedMark ? 0f : p.age / p.lifetime;
            float r = p.size;
            if (p.shape == Shape.Mist) r *= .23f + 1.28f * t;
            if (p.shape == Shape.Flame) r *= 1f - .74f * t;
            var axis = fixedMark ? p.axis : forward;
            var side = fixedMark
                ? Vector3.Cross(axis, Mathf.Abs(axis.y) > .9f ? Vector3.right : Vector3.up).normalized
                : right;
            var up = Vector3.Cross(axis, side);
            var x = (side * Mathf.Cos(p.angle) + up * Mathf.Sin(p.angle)) * r;
            if (p.shape == Shape.Spark)
                x = Vector3.ProjectOnPlane(p.velocity, axis).normalized * r;
            var y = Vector3.Cross(axis, x);
            if (anchor)
            {
                p.point = anchor.TransformPoint(p.point);
                x = anchor.TransformDirection(x);
                y = anchor.TransformDirection(y);
                anchor.hasChanged = false;
            }
            if (p.shape == Shape.Spark) y *= .067f;
            if (p.shape == Shape.Chip) y *= .46f;
            vertices.Add(p.point - x - y);
            vertices.Add(p.point + x - y);
            vertices.Add(p.point + x + y);
            vertices.Add(p.point - x + y);
            for (int i = 0; i < 4; i++)
            {
                colors.Add(p.color);
                uv.Add(new Vector4(i == 1 || i == 2 ? 1f : -1f, i >= 2 ? 1f : -1f, (float)p.shape, t));
            }
        }

        public void Dispose()
        {
            Object.Destroy(root);
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
