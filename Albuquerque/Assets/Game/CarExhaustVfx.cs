using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ABQ
{
    // Runtime exhaust made from a single pooled billboard mesh. The Mesa archive
    // has two chrome outlet tubes in Body__Steel (local x +/- .59, y .20,
    // z -2.22), so the emitters are anchored to those authored rear outlets,
    // not to a guessed vehicle centre or a detached bumper.
    internal sealed partial class CarExhaustVfx : IDisposable
    {
        const int Capacity = 64;
        static readonly Vector3[] Outlet =
        {
            new(-.59f, .20f, -2.235f),
            new(.59f, .20f, -2.235f)
        };

        readonly Transform body, view;
        readonly Camera observer;
        Quaternion drawnRotation;
        bool dirty;
        readonly Vector3[] outlets,hoodOutlets;
        readonly string vehicleLabel;
        readonly GameObject root;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Material material;
        readonly Puff[] puffs = new Puff[Capacity];
        readonly float[] budget;
        float startup;
        bool lastRunning;
        readonly List<Vector3> vertices = new(Capacity * 4);
        readonly List<Color> colors = new(Capacity * 4);
        readonly List<Vector4> uv = new(Capacity * 4);
        readonly List<int> indices = new(Capacity * 6);
        readonly System.Random random = new();
        int count;

        struct Puff
        {
            public Vector3 point, velocity;
            public Color color;
            public float size, age, lifetime, angle, angular;
        }

        static float Roll(System.Random random, float low, float high)
            => Mathf.Lerp(low, high, (float)random.NextDouble());

        internal CarExhaustVfx(Transform body, Transform camera = null,Vector3[] outlets=null,
            Vector3[] hoodOutlets=null,string vehicleLabel="Mesa")
        {
            this.body = body;
            this.outlets=outlets??Outlet;this.hoodOutlets=hoodOutlets;this.vehicleLabel=vehicleLabel;
            budget=new float[this.outlets.Length];
            view = camera ? camera : (Camera.main ? Camera.main.transform : body);
            root = new GameObject(vehicleLabel+" exhaust gas", typeof(MeshFilter), typeof(MeshRenderer));
            root.layer = body.gameObject.layer;
            mesh = new Mesh { name = vehicleLabel+" exhaust gas billboards" };
            mesh.MarkDynamic();
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.GetComponent<MeshRenderer>();
            // ShotFx is the project's existing HDRP transparent billboard shader.
            // Style 1 is the soft wisp branch; no texture or extra material asset
            // is required and the renderer never writes depth or casts shadows.
            var shader = Resources.Load<Shader>("NM/ShotFx") ?? Shader.Find("Hidden/ABQ/ShotFx");
            material = shader ? new Material(shader) : null;
            if (material) material.name = vehicleLabel+" exhaust gas";
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.rayTracingMode = UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            renderer.enabled = false;
            observer = view.GetComponent<Camera>();
            if (observer) RenderPipelineManager.beginCameraRendering += Prepare;
        }

        // rpm > 0 is the car's existing running signal (Rpm is zero whenever
        // Power(false) is active). Emission remains a small idle trickle and
        // scales with revs and road speed, while the pool caps worst-case cost.
        internal void Tick(float speed, float rpm, bool running, float dt)
        {
            if (!body || dt <= 0f) return;
            if (running && !lastRunning) startup = .48f;
            lastRunning = running;
            startup = Mathf.MoveTowards(startup, 0f, dt);
            if (running)
            {
                // Emit from the first running frame, including the 0.43s starter spin-up.
                // A short startup lift makes the engine state readable while idling stays restrained.
                float revs = Mathf.InverseLerp(760f, 5800f, Mathf.Max(760f, rpm));
                float road = Mathf.InverseLerp(1.5f, 50f, Mathf.Abs(speed));
                float rate = 2.45f + revs * 4.1f + road * 3.1f + startup * 11f;
                for (int i = 0; i < outlets.Length; i++)
                {
                    budget[i] += dt * rate * (i == 0 ? .98f : 1.02f);
                    while (budget[i] >= 1f && count < Capacity)
                    {
                        budget[i] -= 1f;
                        Emit(i, speed, revs);
                    }
                    if (count == Capacity) budget[i] = Mathf.Repeat(budget[i], 1f);
                }
            }
            else
            {
                for(int i=0;i<budget.Length;i++)budget[i]=Mathf.MoveTowards(budget[i],0f,dt*5f);
            }
            Advance(dt);
        }

        void Emit(int outlet, float speed, float revs)
        {
            if (count == Capacity) return;
            Vector3 back = -body.forward;
            Vector3 side = body.right;
            Vector3 point = body.TransformPoint(outlets[outlet]) + back * .12f + body.up * .015f;
            float drift = Mathf.Clamp(Mathf.Abs(speed) * .012f, 0f, .55f);
            Vector3 velocity = back * Roll(random, .42f + drift, 1.20f + drift)
                + body.up * Roll(random, .16f, .42f + .16f * revs)
                + side * Roll(random, -.20f, .20f);
            puffs[count++] = new Puff {
                point = point,
                velocity = velocity,
                // ShotFx style 1 is intentionally soft; this neutral gray-brown
                // tint keeps exhaust readable without blooming like a muzzle flash.
                color = new Color(.29f, .295f, .285f, Roll(random, .20f, .30f) * (1f + .35f * (startup / .48f))),
                size = Roll(random, .16f, .29f) * (1f + .25f * revs),
                age = 0f,
                lifetime = Roll(random, .95f, 1.55f),
                angle = Roll(random, -Mathf.PI, Mathf.PI),
                angular = Roll(random, -1.6f, 1.6f)
            };
        }

        void Advance(float dt)
        {
            if (count == 0) return;
            float drag = Mathf.Exp(-dt * 1.28f);
            for (int i = count - 1; i >= 0; i--)
            {
                ref Puff p = ref puffs[i];
                p.age += dt;
                if (p.age >= p.lifetime)
                {
                    p = puffs[--count];
                    continue;
                }
                p.velocity *= drag;
                float swirl = p.age * 3.2f + p.angle;
                float c = Mathf.Cos(swirl);
                p.velocity += new Vector3(Mathf.Sin(swirl), .25f * c, c) * (dt * .075f);
                p.velocity.y += dt * .34f;
                p.point += p.velocity * dt;
                p.angle += p.angular * dt;
            }
            dirty = true;
            if (count == 0) renderer.enabled = false;
            else if (!observer) Rebuild();
        }

        // Camera cuts and orbit happen after simulation in Walk.LateUpdate.
        // Use the final eye pose before HDRP culls this frame, never last
        // frame's visibility. Both exhaust and steam still age out of sight.
        void Prepare(ScriptableRenderContext context, Camera camera)
        {
            if (count == 0 || camera != observer || !view || !renderer) return;
            view.GetPositionAndRotation(out var eye, out var rotation);
            var forward = rotation * Vector3.forward;
            for (int i = 0; i < count; i++)
            {
                // Furthest possible corner is size * 2.10 * sqrt(2).
                if (Vector3.Dot(puffs[i].point - eye, forward) < -3f * puffs[i].size) continue;
                if (dirty || !drawnRotation.Equals(rotation))
                {
                    drawnRotation = rotation;
                    Rebuild();
                    dirty = false;
                }
                return;
            }
            if (renderer.enabled) renderer.enabled = false;
            dirty = true;
        }

        void Rebuild()
        {
            vertices.Clear(); colors.Clear(); uv.Clear(); indices.Clear();
            if (count == 0 || !material || !view)
            {
                renderer.enabled = false;
                return;
            }
            Vector3 side = view.right, up = view.up;
            for (int i = 0; i < count; i++)
            {
                Puff p = puffs[i];
                float t = Mathf.Clamp01(p.age / p.lifetime);
                float radius = p.size * Mathf.Lerp(.65f, 2.10f, t);
                float fade = 1f - Mathf.SmoothStep(.50f, 1f, t);
                float c = Mathf.Cos(p.angle), s = Mathf.Sin(p.angle);
                Vector3 x = (side * c + up * s) * radius;
                Vector3 y = (side * -s + up * c) * radius;
                int at = vertices.Count;
                vertices.Add(p.point - x - y);
                vertices.Add(p.point - x + y);
                vertices.Add(p.point + x + y);
                vertices.Add(p.point + x - y);
                Color tint = p.color;
                tint.a *= fade;
                for (int j = 0; j < 4; j++) colors.Add(tint);
                // Existing ShotFx interprets z=1 as soft wisp and w as age.
                uv.Add(new Vector4(-1, -1, 1, t));
                uv.Add(new Vector4(-1, 1, 1, t));
                uv.Add(new Vector4(1, 1, 1, t));
                uv.Add(new Vector4(1, -1, 1, t));
                indices.Add(at); indices.Add(at + 1); indices.Add(at + 2);
                indices.Add(at); indices.Add(at + 2); indices.Add(at + 3);
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0, true);
            renderer.enabled = true;
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Prepare;
            if (material) Object.Destroy(material);
            if (mesh) Object.Destroy(mesh);
            if (root) Object.Destroy(root);
        }
    }
}


