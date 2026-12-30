using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    internal sealed partial class BloodCombat
    {
        bool active;
        CharacterController guardBody;
        WalterMotion gait;
        BloodCombatRagdoll corpse;
        SkinnedMeshRenderer arms;
        int gripShape = -1;
        float attention, glance, idle, scan, pause, memory, recoil, hurtSide;
        float actionDelay, guardPoise, gravity, guardBrace;
        Vector3 spawn, enemyHand, lastSeen, velocity, push;
        int patrol;
        Vector3 StartPoint => yard + new Vector3(3,0,-1);
        static readonly Vector3[] Tour =
        {
            new(3,0,-1),new(6,0,-1),new(6,0,5),new(3,0,5)
        };

        // These are waypoints in the clear lanes on either side of the stacks
        // and workbench. All edges are re-tested against live colliders, so a
        // parked vehicle cannot silently turn an old path into a teleport.
        static readonly Vector3[] Lanes =
        {
            new(-2.2f,0,-.55f),new(2.2f,0,-.55f),new(2.2f,0,2.4f),new(-2.2f,0,2.4f),
            new(-6.3f,0,-.6f),new(6.3f,0,-.6f),new(-6.3f,0,-16.3f),new(6.3f,0,-16.3f),
            new(0,0,-16.3f),new(0,0,-6.5f),new(0,0,-1.25f),new(0,0,4)
        };
        readonly float[] distances = new float[Lanes.Length];
        readonly int[] firstLeg = new int[Lanes.Length];
        readonly bool[] visited = new bool[Lanes.Length];
        float routeAge;
        Vector3 detour;

        internal void SetGuard(bool visible, bool active)
        {
            this.active = visible && active;
            if (!visible)
            {
                if (Guard && Guard.gameObject.activeSelf)
                {
                    if (corpse != null) { corpse.Dispose(); corpse = null; }
                    Guard.gameObject.SetActive(false);
                    ResetWatch();
                }
                return;
            }
            if (!Guard)
            {
                var asset = Resources.Load<GameObject>("NM/Custodian");
                if (!asset)
                {
                    Debug.LogError("Blood Cargo could not load NM/Custodian");
                    return;
                }
                var model = Object.Instantiate(asset,spawn,Quaternion.Euler(0,164,0));
                model.name = "Blood Cargo Enforcer";
                Guard = model.transform;
                foreach (var t in model.GetComponentsInChildren<Transform>(true))
                {
                    t.gameObject.layer = 8;
                    if (t.name.StartsWith("WW_",StringComparison.Ordinal)) t.name = "NPC_" + t.name;
                }
                foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    skin.updateWhenOffscreen = true;
                    if (!skin.sharedMesh) continue;
                    for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++)
                        if (skin.sharedMesh.GetBlendShapeName(i).EndsWith("NPC_Grip",StringComparison.OrdinalIgnoreCase))
                        { arms = skin; gripShape = i; }
                }
                var rig = model.GetComponent<NpcRigDefinition>();
                gait = model.GetComponent<WalterMotion>() ?? model.AddComponent<WalterMotion>();
                gait.ConfigureSandboxRig(rig);
                gait.OnStep += Footstep;
                guardBody = model.AddComponent<CharacterController>();
                guardBody.height = rig.height - .04f;
                guardBody.center = Vector3.up * (guardBody.height * .5f + .012f);
                guardBody.radius = .279f;
                guardBody.stepOffset = .23f;
                guardBody.skinWidth = .024f;
                guardBody.minMoveDistance = 0;
                Place();
            }
            else if (!Guard.gameObject.activeSelf)
            {
                Guard.gameObject.SetActive(true);
                Place();
            }
            if (!this.active && !Dead) { Alert = false; enemy.Cancel(); }
        }

        void Footstep()
        {
            if (!Dead && Guard && velocity.sqrMagnitude > .32f)
                play?.Invoke("Step",Guard.position);
        }

        void Place()
        {
            guardBody.enabled = false;
            Guard.SetPositionAndRotation(spawn,Quaternion.Euler(0,164,0));
            gait.Injury = 1 - Hp * .01f;
            gait.Drive(0,.02f);
            if (arms) arms.SetBlendShapeWeight(gripShape,0);
            if (Dead)
                corpse = new BloodCombatRagdoll(Guard,Guard.forward,Guard.position + Vector3.up,true);
            else guardBody.enabled = true;
        }

        void ResetWatch()
        {
            if (corpse != null) { corpse.Dispose(); corpse = null; }
            enemy.Cancel();
            Alert = false;
            Suspicion = attention = glance = idle = scan = memory = recoil = hurtSide = 0;
            actionDelay = guardPoise = gravity = guardBrace = routeAge = 0;
            pause = 2.45f;
            patrol = 0;
            velocity = push = lastSeen = Vector3.zero;
        }

        bool ClearSight(Vector3 from, Vector3 to)
        {
            var delta = to - from;
            float length = delta.magnitude;
            if (length <= .01f) return true;
            int n = Physics.RaycastNonAlloc(from,delta / length,touches,length,World,QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var t = touches[i].collider.transform;
                if (!t.IsChildOf(actor) && (!Guard || !t.IsChildOf(Guard))) return false;
            }
            return true;
        }

        void Aggro(Vector3 where)
        {
            if (!Alert) actionDelay = .31f;
            Alert = true;
            Suspicion = 1;
            memory = 6.5f;
            lastSeen = where;
        }

        void Hear(Vector3 where,float range)
        {
            var from = Position + Vector3.up * 1.64f;
            if ((where - Position).sqrMagnitude > range * range) return;
            if (!ClearSight(from,where + Vector3.up)) range *= .42f;
            if ((where - Position).sqrMagnitude > range * range) return;
            lastSeen = where;
            memory = Mathf.Max(memory,3.8f);
            Suspicion = Mathf.Max(Suspicion,.38f);
        }

        bool Detect(float dt, Vector3 to, float distance)
        {
            if (!active || distance > 36 || walk.Health.Dead) return false;
            var eye = Position + Vector3.up * 1.70f;
            var gaze = Quaternion.Euler(0,glance,0) * Guard.forward;
            bool crouched = walk.menu.Quiet;
            float radius = Alert ? 32 : crouched ? 11.6f : 17;
            bool inCone = distance < 1.25f || Vector3.Dot(gaze,to.normalized) > (Alert ? -.13f : .52f);
            var torso = actor.position + Vector3.up * (crouched ? .81f : 1.18f);
            bool sees = inCone && distance < radius && (ClearSight(eye,torso) || ClearSight(eye,torso + Vector3.up * .39f));
            float speed = walk.GroundActualVelocity.magnitude;
            if (sees)
            {
                float rate = Mathf.Lerp(4.5f,.77f,Mathf.InverseLerp(2,15,distance));
                if (crouched && distance > 2.4f) rate *= .57f;
                Suspicion = Mathf.Min(1,Suspicion + dt * rate);
                if (Suspicion > .2f || Alert)
                {
                    lastSeen = actor.position;
                    memory = Mathf.Max(memory,2.75f);
                }
                if (Suspicion >= 1 || distance < 1.3f) Aggro(actor.position);
            }
            else if (!Alert) Suspicion = Mathf.Max(0,Suspicion - dt * .34f);
            if (!sees && speed > .6f)
                Hear(actor.position,crouched ? .96f : Mathf.Lerp(2.7f,9.3f,Mathf.InverseLerp(1.6f,6.8f,speed)));
            if (Swinging && fist.Phase > .23f && fist.Phase < .45f) Hear(actor.position,bat ? 5 : 2.5f);
            return sees;
        }

        void Watch(float dt)
        {
            idle += dt;
            actionDelay = Mathf.Max(0,actionDelay - dt);
            recoil = Mathf.Max(0,recoil - dt);
            memory = Mathf.Max(0,memory - dt);
            routeAge -= dt;
            var to = Flat(actor.position - Position);
            float distance = to.magnitude;
            bool reachable = hero.enabled && !walk.Car.Occupied && !walk.DucatiOccupied;
            bool sees = Detect(dt,to,distance);
            if (!active || memory <= 0)
            {
                Alert = false;
                if (memory <= 0 && !sees) Suspicion = Mathf.Min(.76f,Suspicion);
            }

            var goal = Position;
            var face = Guard.forward;
            float speed = 0;
            bool investigating = active && memory > 0;
            if (investigating)
            {
                goal = lastSeen;
                face = Flat(goal - Position).normalized;
                bool nearby = Alert && sees && distance < .9f && reachable;
                bool square = Vector3.Dot(Guard.forward,to.normalized) > .76f;
                if (nearby && square && actionDelay <= 0 && recoil <= 0 && !enemy.Busy)
                {
                    enemy.Start(enemy.Left ? .68f : .595f,false);
                    actionDelay = enemy.Left ? .91f : 1.31f;
                }
                float range = Flat(goal - Position).magnitude;
                if (!nearby && range > (sees ? .73f : .47f) && !enemy.Busy)
                    speed = Alert ? Mathf.Lerp(1.3f,4.35f,Mathf.InverseLerp(.85f,4.9f,range)) : 1.52f;
                if (!sees && range <= .65f)
                    face = Quaternion.Euler(0,dt * 62,0) * Guard.forward;
            }
            else if (active)
            {
                pause -= dt;
                if (pause <= 0)
                {
                    int next = (patrol + 1) % Tour.Length;
                    goal = yard + Tour[next];
                    if (Flat(goal - Position).sqrMagnitude < .072f)
                    {
                        patrol = next;
                        pause = patrol == 2 ? 3.64f : patrol == 3 ? 2.88f : 1.97f;
                    }
                    else speed = 1.16f;
                }
                if (speed == 0)
                    face = Quaternion.Euler(0,patrol == 0 ? 164 : patrol == 1 ? 83 : patrol == 2 ? 12 : -75,0) * Vector3.forward;
            }

            // Head leads the turn. Stops at each corner leave a natural gap
            // for the quiet approach behind the western stack of vehicles.
            scan = Mathf.MoveTowards(scan,investigating ? 0 : speed > 0 ? .33f : 1,dt * 3);
            float survey = Mathf.Sin(idle * 1.57f) * 22 + Mathf.Sin(idle * .91f) * 12;
            glance = Mathf.MoveTowards(glance,scan * survey,dt * 82);
            if (speed > 0)
            {
                var path = NextPoint(goal);
                face = Flat(path - Position).normalized;
                speed *= Mathf.Clamp01((Vector3.Dot(face,Guard.forward) + .1f) * 1.32f);
            }
            if (recoil > 0 || !active) speed = 0;
            if (face.sqrMagnitude > .5f && recoil <= 0 && (!enemy.Busy || enemy.Phase < .31f))
                Guard.rotation = Quaternion.RotateTowards(Guard.rotation,Quaternion.LookRotation(face),
                    dt * (Alert ? 402 : 142));
            velocity = Vector3.MoveTowards(velocity,face * speed,dt * (speed > 0 ? 9 : 18));
            gravity = guardBody.isGrounded ? -1.5f : Mathf.Max(-18,gravity - 22 * dt);
            var start = Position;
            guardBody.Move((velocity + push + Vector3.up * gravity) * dt);
            push = Vector3.MoveTowards(push,Vector3.zero,dt * 6.5f);
            float actualSpeed = Flat(Position - start).magnitude / dt;

            if (enemy.Tick(dt)) play?.Invoke("FistSwing",Position + Vector3.up);
            bool ready = Alert && distance < 3.2f;
            guardPoise = Mathf.MoveTowards(guardPoise,ready || enemy.Busy ? 1 : 0,dt * 6.5f);
            bool cover = ready && !enemy.Busy && recoil <= 0 && actionDelay > .09f && actionDelay < .38f;
            guardBrace = Mathf.MoveTowards(guardBrace,cover ? 1 : 0,dt * 8);
            attention = Mathf.Lerp(attention,Suspicion,1 - Mathf.Exp(-8 * dt));
            gait.Injury = (1 - Hp * .01f) * .68f;
            gait.Drive(actualSpeed,dt);
            enemyHand = gait.BrawlPose(guardPoise,guardBrace,enemy.Phase,enemy.Left,null,
                Mathf.SmoothStep(0,1,recoil / .32f),hurtSide,glance * (1 - attention));
            if (arms) arms.SetBlendShapeWeight(gripShape,guardPoise * 100);
        }

        bool OpenLane(Vector3 from, Vector3 to)
        {
            var delta = Flat(to - from);
            float length = delta.magnitude;
            if (length < .05f) return true;
            int count = Physics.CapsuleCastNonAlloc(from + Vector3.up * .41f,from + Vector3.up * 1.53f,
                .305f,delta / length,touches,length,World,QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var t = touches[i].collider.transform;
                if (!t.IsChildOf(actor) && !t.IsChildOf(Guard) && touches[i].normal.y < .65f) return false;
            }
            return true;
        }

        Vector3 NextPoint(Vector3 goal)
        {
            if (OpenLane(Position,goal)) { routeAge = 0; return goal; }
            if (routeAge > 0 && Flat(detour - Position).sqrMagnitude > .22f) return detour;
            routeAge = .56f;
            detour = goal;
            for (int i = 0; i < Lanes.Length; i++)
            {
                var p = yard + Lanes[i];
                float d = Flat(p - Position).magnitude;
                distances[i] = d > .39f && OpenLane(Position,p) ? d : float.PositiveInfinity;
                visited[i] = false;
                firstLeg[i] = i;
            }
            float best = float.PositiveInfinity;
            for (int step = 0; step < Lanes.Length; step++)
            {
                int k = -1;
                float min = best;
                for (int i = 0; i < Lanes.Length; i++)
                    if (!visited[i] && distances[i] < min) { min = distances[i]; k = i; }
                if (k < 0) break;
                visited[k] = true;
                var origin = yard + Lanes[k];
                float cost = min + Flat(goal - origin).magnitude;
                if (cost >= best) continue;
                if (OpenLane(origin,goal))
                {
                    detour = yard + Lanes[firstLeg[k]];
                    best = cost;
                    continue;
                }
                for (int i = 0; i < Lanes.Length; i++)
                {
                    if (visited[i]) continue;
                    float candidate = min + (Lanes[i] - Lanes[k]).magnitude;
                    if (candidate >= distances[i] || !OpenLane(origin,yard + Lanes[i])) continue;
                    distances[i] = candidate;
                    firstLeg[i] = firstLeg[k];
                }
            }
            return detour;
        }

        void Hurt(float damage, Vector3 direction, Vector3 point, bool weapon)
        {
            bool covered = guardBrace > .66f && Vector3.Dot(Guard.forward,direction) < -.3f;
            Aggro(actor.position);
            hurtSide = Vector3.Dot(Guard.right,direction) > 0 ? 1 : -1;
            Hp = Mathf.Max(0,Hp - (covered ? Mathf.Ceil(damage * .4f) : damage));
            if (!Dead)
            {
                enemy.Cancel();
                recoil = covered ? .14f : weapon ? .38f : .225f;
                actionDelay = recoil + .045f;
                push = direction * (covered ? .47f : weapon ? 1.55f : .73f);
                return;
            }
            Alert = false;
            Suspicion = memory = 0;
            enemy.Cancel();
            guardBody.enabled = false;
            if (arms) arms.SetBlendShapeWeight(gripShape,0);
            corpse = new BloodCombatRagdoll(Guard,direction * (weapon ? 1 : .6f),point,false);
            play?.Invoke("Fall",point);
            killed?.Invoke();
        }
    }
}
