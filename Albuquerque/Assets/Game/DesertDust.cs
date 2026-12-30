using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object = UnityEngine.Object;

namespace ABQ
{
    // Pooled billboards shared by loose dust, tyre smoke and wash spray.
    internal sealed class DesertDust : IDisposable
    {
        const int Capacity = 160;
        internal const int MaxQuads = Capacity + DynamicEnvironment.MaxQuads;
        const float WheelTrack = .794f, WheelBaseHalf = 1.375f;
        readonly Transform actor, view;
        readonly float wheelTrack,wheelBaseHalf;
        readonly GameObject root;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly Material material;
        internal DynamicEnvironment Weather;
        readonly Puff[] puffs = new Puff[Capacity];
        readonly float[] wheelBudget = new float[4];
        readonly List<Vector3> vertices = new(MaxQuads * 4);
        readonly List<Color> colors = new(MaxQuads * 4);
        readonly List<Vector2> uv = new(MaxQuads * 4);
        readonly System.Random random = new();
        int count;
        float rinseBudget;

        struct Puff
        {
            public Vector3 point, velocity;
            public Color color;
            public float size, age, lifetime, angle, angular;
            public bool water;
        }

        static float Roll(System.Random random, float low, float high)
            => Mathf.Lerp(low, high, (float)random.NextDouble());

        internal DesertDust(Transform actor, Transform view,float wheelTrack=WheelTrack,float wheelBaseHalf=WheelBaseHalf)
        {
            this.actor = actor;
            this.view = view;
            this.wheelTrack=wheelTrack;this.wheelBaseHalf=wheelBaseHalf;
            root = new GameObject("Desert dust", typeof(MeshFilter), typeof(MeshRenderer));
            mesh = new Mesh { name = "Desert dust billboards" };
            mesh.MarkDynamic();
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            renderer = root.GetComponent<MeshRenderer>();
            material = Resources.Load<Material>("ABQ/DesertDustShared");
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.rayTracingMode = UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            renderer.enabled = false;
        }

        // Called from WalterMotion's real foot-strike event. A small puff gives
        // the player feedback without a continuous fog cloud around the actor.
        internal void Step()
        {
            if (!actor || !Street.IsDustSurface(actor.position)) return;
            Emit(actor.position + Vector3.up * .018f, Vector3.zero,
                Roll(random,.08f, .13f), Roll(random,.46f, .78f));
            Emit(actor.position + Vector3.up * .022f,
                new Vector3(Roll(random,-.12f, .12f), Roll(random,.10f, .26f), Roll(random,-.12f, .12f)),
                Roll(random,.055f, .095f), Roll(random,.32f, .58f));
        }

        // Select the emission type per loaded wheel. A wheel over an edge
        // leaves neither an airborne puff nor a dark band across the gap.
        internal void Vehicle(float speed, float slip, in WheelContact road, bool handbrake, bool braking, float dt)
        {
            if (!actor || dt <= 0f) return;
            float motion = Mathf.InverseLerp(.75f, 3.8f, Mathf.Abs(speed));
            if ((motion <= 0f && road.Spin<.75f) || road.Down==0)
            {
                // Parked vehicles have no tyre events. Keep old dust and rinse spray alive.
                Array.Clear(wheelBudget, 0, wheelBudget.Length);
                Advance(dt);
                return;
            }
            float stress = Mathf.Clamp01(Mathf.Abs(slip) * .34f + (handbrake ? .65f : 0f) + (braking ? .16f : 0f));
            for (int i = 0; i < 4; i++)
            {
                bool dirt=(road.Dust & 1<<i)!=0;
                float smoke=road.Smoke(i,speed);
                float spin=Mathf.InverseLerp(.75f,6,road.Spin)*road.Stress[i];
                float target=dirt?Mathf.Max(motion,spin)*(4.8f+16*Mathf.Max(stress,spin)+8.2f*motion)*
                    (i<2?.90f:1.15f):smoke*20;
                if(target<=0f)
                {
                    wheelBudget[i]=0f;
                    continue;
                }
                // The rate is particles/second, not a target particle budget.
                // Keep only the fractional remainder and never accumulate a
                // backlog while the bounded pool is already full.
                wheelBudget[i] += dt * target;
                if(wheelBudget[i]<1f)continue;
                Vector3 local = new(i % 2 == 0 ? -wheelTrack : wheelTrack, .018f,
                    i < 2 ? wheelBaseHalf : -wheelBaseHalf);
                Vector3 point = actor.TransformPoint(local);
                while (wheelBudget[i] >= 1f && count < Capacity)
                {
                    wheelBudget[i] -= 1f;
                    if(dirt)EmitWheel(point,speed,slip,Mathf.Max(stress,spin));
                    else EmitSmoke(point,speed,slip,smoke);
                }
                if(count==Capacity)wheelBudget[i]=Mathf.Repeat(wheelBudget[i],1f);
            }
            Advance(dt);
        }

        void EmitSmoke(Vector3 point,float speed,float slip,float strength)
        {
            float tone=Roll(random,.65f,.82f);
            puffs[count++]=new Puff {
                point=point+Vector3.up*.055f,
                velocity=-actor.forward*Mathf.Clamp(speed*.076f,-1.7f,1.7f)
                    +actor.right*(Roll(random,-.22f,.22f)-Mathf.Clamp(slip*.05f,-.5f,.5f))
                    +Vector3.up*Roll(random,.38f,.76f),
                color=new Color(tone*.94f,tone*.97f,tone,Roll(random,.14f,.29f)*strength),
                size=Roll(random,.18f,.31f),lifetime=Roll(random,.72f,1.46f),
                angle=Roll(random,-Mathf.PI,Mathf.PI),angular=Roll(random,-1.2f,1.2f)
            };
        }

        void EmitWheel(Vector3 point, float speed, float slip, float stress)
        {
            float sign = speed < 0f ? 1f : -1f;
            Vector3 backward = actor.forward * sign;
            Vector3 lateral = actor.right * Mathf.Clamp(slip * .42f, -.8f, .8f);
            Vector3 velocity = backward * Roll(random,.45f, 1.35f) + lateral * 1.12f
                + Vector3.up * Roll(random,.22f, .76f + stress * .55f)
                + actor.right * Roll(random,-.18f, .18f);
            Emit(point + Vector3.up * Roll(random,.012f, .04f), velocity,
                Roll(random,.14f + stress * .045f, .28f + stress * .14f), Roll(random,.31f, .62f));
        }

        void Emit(Vector3 point, Vector3 velocity, float size, float alpha)
        {
            if (count == Capacity) return;
            float tone = Roll(random, .92f, 1.08f);
            puffs[count++] = new Puff {
                point = point,
                velocity = velocity,
                color = new Color(.64f * tone, .50f * tone, .33f * tone, alpha),
                size = size,
                age = 0f,
                lifetime = Roll(random,1.20f, 2.05f),
                angle = Roll(random,-Mathf.PI, Mathf.PI),
                angular = Roll(random,-2.4f, 2.4f)
            };
        }

        // Reuse the vehicle's bounded billboard pool and draw call. Only
        // live nozzles at the four water portals get a short, cool spray.
        internal void Rinse(float dt)
        {
            var centre=CityBuildings.CarWashCentre;
            var car=actor.position-centre;
            foreach(float x in VehicleGrime.Portals)
            {
                if(Mathf.Abs(car.x-x)>3.1f)continue;
                rinseBudget+=Mathf.Min(.1f,dt)*230;
                while(rinseBudget>=1)
                {
                    rinseBudget--;
                    if(count==Capacity)continue;
                    int side=random.Next(-1,2);
                    float z=VehicleGrime.Lane+(side==0?random.Next(-3,4)*.42f:side*2.11f);
                    float y=side==0?3.09f:.64f+random.Next(3)*.6f;
                    var origin=centre+new Vector3(x+(random.Next(2)==0?-.24f:.24f),y,z);
                    puffs[count++]=new Puff {
                        water=true,point=origin,
                        velocity=new Vector3(Roll(random,-.65f,.65f),side==0?-7f:-1.55f,-side*5f+Roll(random,-.4f,.4f)),
                        size=Roll(random,.032f,.082f),lifetime=Roll(random,.21f,.31f),
                        color=new Color(.64f,.83f,.96f,.55f)
                    };
                }
            }
        }

        void Advance(float dt)
        {
            if (count == 0 && Weather?.Visible != true)
            {
                if (renderer.enabled) renderer.enabled = false;
                return;
            }
            float damping = Mathf.Exp(-dt * .92f);
            var wind = DynamicEnvironment.WindVector;
            for (int i = count - 1; i >= 0; i--)
            {
                ref Puff p = ref puffs[i];
                p.age += dt;
                if (p.age >= p.lifetime)
                {
                    p = puffs[--count];
                    continue;
                }
                if(p.water)
                {
                    p.velocity.y-=9.81f*dt;
                    p.point+=p.velocity*dt;
                    continue;
                }
                p.velocity *= damping;
                float swirl = p.age * 4.1f + p.angle;
                float c = Mathf.Cos(swirl);
                p.velocity += new Vector3(Mathf.Sin(swirl), .18f * c, c) * (dt * .16f);
                p.velocity += wind * (dt * (.22f + .18f * Mathf.Clamp01(p.age / p.lifetime)));
                p.velocity.y += dt * .24f;
                p.point += p.velocity * dt;
                p.angle += p.angular * dt;
            }
            Rebuild();
        }

        // Walkers call this from LateUpdate so foot puffs decay while normal
        // vehicle updates use Vehicle(), avoiding an extra per-frame allocation.
        internal void Tick(float dt)
        {
            if (dt > 0f) Advance(dt);
        }

        void Rebuild()
        {
            vertices.Clear(); colors.Clear(); uv.Clear();
            if ((count == 0 && Weather?.Visible != true) || !material || !view)
            {
                renderer.enabled = false;
                return;
            }
            view.GetPositionAndRotation(out var eye, out var rotation);
            Vector3 side = rotation * Vector3.right, up = rotation * Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Puff p = puffs[i];
                float t = Mathf.Clamp01(p.age / p.lifetime);
                float radius = p.size * Mathf.Lerp(.62f, 2.05f, t);
                float fade = (1f - Mathf.SmoothStep(.46f, 1f, t)) * (1f - .14f * t);
                float c = Mathf.Cos(p.angle), s = Mathf.Sin(p.angle);
                Vector3 x = (side * c + up * s) * radius;
                Vector3 y = (side * -s + up * c) * radius;
                Color tint = p.color;
                tint.a *= fade;
                Quad(p.point,x,y,tint);
            }
            Weather?.Draw(this, eye, side, up);
            if(vertices.Count==0)
            {
                renderer.enabled=false;
                return;
            }
            BillboardBatch.Upload(mesh, vertices, colors);
            mesh.SetUVs(0, uv);
            renderer.enabled = true;
        }

        internal void Quad(Vector3 centre,Vector3 x,Vector3 y,Color tint,float u=0,float width=1)
        {
            vertices.Add(centre-x-y);
            vertices.Add(centre-x+y);
            vertices.Add(centre+x+y);
            vertices.Add(centre+x-y);
            for(int j=0;j<4;j++)colors.Add(tint);
            // The second UV island selects printed paper in the pooled shader.
            uv.Add(new Vector2(u,0));uv.Add(new Vector2(u,1));
            uv.Add(new Vector2(u+width,1));uv.Add(new Vector2(u+width,0));
        }

        public void Dispose()
        {
            if (mesh) Object.Destroy(mesh);
            if (root) Object.Destroy(root);
        }
    }
}

