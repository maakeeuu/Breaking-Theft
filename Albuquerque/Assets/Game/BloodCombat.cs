using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    internal sealed partial class VitalSigns
    {
        internal void BrawlHit(float damage) => Damage(damage,false);
    }

    internal sealed partial class BloodCombat : IDisposable
    {
        readonly Walk walk;
        readonly Transform actor;
        readonly WalterMotion motion;
        readonly CharacterController hero;
        readonly BloodCombatPose late;
        readonly Vector3 yard;
        readonly Action killed;
        readonly Action<string,Vector3> play;
        readonly Strike fist = new(), enemy = new();
        readonly RaycastHit[] touches = new RaycastHit[24];
        readonly Collider[] overlaps = new Collider[24];
        int frame = -1;
        float elapsed, buffer, hold, poise, block, stun, side;
        bool canMove, enhanced;
        Transform bat;
        const int World = 1 | (1 << 9);
        const int Contact = World | (1 << 8);

        internal bool Dead => Hp <= 0;
        internal bool Alert { get; private set; }
        internal bool Swinging => fist.Busy;
        internal bool Stunned => stun > 0;
        internal float Hp { get; private set; } = 100;
        internal float Suspicion { get; private set; }
        internal Vector3 Position => Guard ? Guard.position : spawn;
        internal Transform Guard { get; private set; }

        internal BloodCombat(Walk walk, Vector3 yard, Action onKilled, Action<string,Vector3> play)
        {
            this.walk = walk;
            this.yard = yard;
            this.play = play;
            killed = onKilled;
            actor = walk.transform;
            motion = walk.GetComponent<WalterMotion>();
            hero = walk.GetComponent<CharacterController>();
            late = walk.gameObject.AddComponent<BloodCombatPose>();
            late.owner = this;
            spawn = StartPoint;
        }

        internal void Restore(bool dead, float hp, Vector3 position)
        {
            spawn = position == Vector3.zero ? StartPoint : position;
            Hp = dead ? 0 : Mathf.Clamp(hp > 0 ? hp : 100,1,100);
            frame = -1;
            ResetPlayer();
            ResetWatch();
            if (Guard && Guard.gameObject.activeSelf) Place();
        }

        internal void Advance(float dt, bool allowPlayer, bool attack, Transform equippedBat, bool modified)
        {
            if (dt <= 0 || !walk || walk.Health == null || walk.Health.Dead) return;
            elapsed = Mathf.Min(.1f,dt);
            frame = Time.frameCount;
            canMove = allowPlayer && hero && hero.enabled && !walk.Jumping && !walk.SwitchInputLocked &&
                !walk.Car.Occupied && !walk.DucatiOccupied && !walk.Fall.Active && !walk.menu.HasCase;
            if (bat != equippedBat || !canMove)
            {
                fist.Cancel();
                buffer = 0;
            }
            bat = canMove ? equippedBat : null;
            enhanced = modified;
            stun = Mathf.Max(0,stun - elapsed);
            hold = Mathf.Max(0,hold - elapsed);
            buffer = canMove && attack ? .195f : Mathf.Max(0,buffer - elapsed);
            if (buffer > 0 && !fist.Busy && !Stunned)
            {
                buffer = 0;
                hold = 1.65f;
                fist.Start(bat ? .885f : fist.Left ? .56f : .48f,bat);
                walk.Crowd?.Alarm(actor.position,bat?15:9,false);
            }
            if (fist.Tick(elapsed)) play?.Invoke(bat ? "BatSwing" : "FistSwing",actor.position + Vector3.up);
            bool cover = canMove && !Stunned && !fist.Busy && !Probe.Active && Input.GetMouseButton(1);
            block = Mathf.MoveTowards(block,cover ? 1 : 0,elapsed * (cover ? 7.6f : 11));
            bool close = active && !Dead && Alert && (actor.position - Position).sqrMagnitude < 10;
            bool ready = canMove && (hold > 0 || cover || close);
            poise = Mathf.MoveTowards(poise,ready ? 1 : 0,elapsed * (ready ? 11 : 4));
            if (Guard && Guard.gameObject.activeSelf && !Dead) Watch(elapsed);
        }

        void ResetPlayer()
        {
            fist.Cancel();
            bat = null;
            canMove = false;
            buffer = hold = poise = block = stun = side = 0;
        }

        static Vector3 Flat(Vector3 value) { value.y = 0; return value; }

        void Face()
        {
            if (block < .02f && (!Swinging || fist.Phase > .44f)) return;
            Vector3 look = Flat(walk.view.transform.forward).normalized;
            if (active && !Dead)
            {
                Vector3 to = Flat(Position - actor.position);
                float max = bat ? 2.45f : 1.85f;
                if (to.sqrMagnitude < max * max && Vector3.Dot(to.normalized,look) > .27f &&
                    ClearSight(Position + Vector3.up * 1.28f,actor.position + Vector3.up * 1.25f))
                    look = to.normalized;
            }
            if (look.sqrMagnitude > .98f)
                actor.rotation = Quaternion.RotateTowards(actor.rotation,Quaternion.LookRotation(look),elapsed * 680);
        }

        internal void Pose()
        {
            if (corpse != null && Guard && Guard.gameObject.activeSelf) corpse.Display();
            if (frame != Time.frameCount || !walk || walk.Health.Dead) return;
            frame = -1;
            bool defending = canMove && hero.enabled && !walk.Jumping && !walk.Fall.Active &&
                !walk.SwitchInputLocked && !walk.Car.Occupied && !walk.DucatiOccupied && !walk.menu.HasCase;
            if (defending && (poise > 0 || bat || Swinging || Stunned))
            {
                Face();
                var tip = motion.BrawlPose(poise,block,fist.Phase,fist.Left,bat,
                    Mathf.SmoothStep(0,1,stun / .27f),side,0);
                if (Swinging) ContactPass(fist,tip,bat,true);
            }
            if (active && !Dead && enemy.Busy && hero.enabled && !walk.Car.Occupied && !walk.DucatiOccupied)
                ContactPass(enemy,enemyHand,null,false);
        }

        // A single accepted contact per stroke. Air sound, contact, and recovery
        // all run on the animation clock; input never directly changes health.
        sealed class Strike
        {
            internal bool Left, Hit, Sound, Previous;
            internal Vector3 Grip, Tip;
            internal float Phase;
            float duration;
            internal bool Busy => duration > 0;

            internal void Start(float length, bool weapon)
            {
                Left = !weapon && !Left;
                duration = length;
                Phase = 0;
                Hit = Sound = Previous = false;
            }
            internal bool Tick(float dt)
            {
                if (!Busy) return false;
                Phase += dt / duration;
                if (Phase >= 1) { Cancel(); return false; }
                if (Sound || Phase < .235f) return false;
                Sound = true;
                return true;
            }
            internal void Cancel()
            {
                Phase = duration = 0;
                Hit = Sound = Previous = false;
            }
        }

        void ContactPass(Strike swing, Vector3 tip, Transform weapon, bool player)
        {
            if (swing.Hit) return;
            var grip = weapon ? weapon.position : tip;
            if (!swing.Previous || swing.Phase < .285f)
            {
                swing.Tip = tip;
                swing.Grip = grip;
                swing.Previous = true;
                if (swing.Phase < .285f) return;
            }
            if (swing.Phase > (weapon ? .70f : .665f)) return;

            // Sweep adjacent overlapping spheres along the real barrel, never
            // from the camera or through an intervening wall. Include resting
            // overlaps at close quarters (SphereCast skips initial penetration).
            Transform self = player ? actor : Guard;
            Transform target = player ? Guard : actor;
            float radius = weapon ? .054f : .084f;
            float earliest = float.PositiveInfinity;
            Collider touched = null;
            Vector3 point = tip;
            int samples = weapon ? 8 : 1;
            for (int i = 0; i < samples; i++)
            {
                float t = weapon ? 1 - i * .12f : 1;
                Vector3 from = Vector3.Lerp(swing.Grip,swing.Tip,t);
                Vector3 to = Vector3.Lerp(grip,tip,t);
                var delta = to - from;
                float length = delta.magnitude;
                if (length > .0001f)
                {
                    int count = Physics.SphereCastNonAlloc(from,radius,delta / length,touches,length,Contact,QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < count; k++)
                    {
                        var hit = touches[k];
                        if (hit.distance >= earliest * length || hit.collider.transform.IsChildOf(self)) continue;
                        earliest = hit.distance / length;
                        touched = hit.collider;
                        point = hit.point;
                    }
                }
                int near = Physics.OverlapSphereNonAlloc(from,radius,overlaps,Contact,QueryTriggerInteraction.Ignore);
                for (int k = 0; k < near; k++)
                {
                    var c = overlaps[k];
                    if (c.transform.IsChildOf(self)) continue;
                    earliest = 0;
                    touched = c;
                    point = from;
                    break;
                }
                if (earliest == 0) break;
            }
            Vector3 impulse = tip - swing.Tip;
            swing.Grip = grip;
            swing.Tip = tip;
            if (!touched) return;
            swing.Hit = true;
            bool body = target && touched.transform.IsChildOf(target);
            if (body && !ClearSight(self.position + Vector3.up * 1.31f,point)) body = false;
            if (!body)
            {
                if(player)StreetDamage.Hand(touched,point,impulse.sqrMagnitude>.000001f?impulse.normalized:self.forward,false,weapon);
                play?.Invoke(weapon ? "BatObject" : "FistObject",point);
                if (player && active && !Dead) Hear(actor.position,weapon ? 14 : 8);
                return;
            }
            play?.Invoke(weapon ? "BatBody" : "FistBody",point);
            if (player)
            {
                if (active && !Dead)
                {
                    var shove = (actor.forward + Flat(impulse.normalized) * .46f).normalized;
                    Hurt(weapon ? (enhanced ? 38 : 28) : swing.Left ? 12 : 16,shove,point,weapon);
                }
                return;
            }

            // Blocking has a facing requirement. A strike from behind still
            // connects even when the player is holding the guard button.
            bool blocked = block > .62f && Vector3.Dot(actor.forward,Flat(Position - actor.position).normalized) > .32f;
            walk.Health.BrawlHit(blocked ? 2 : swing.Left ? 14 : 20);
            if (blocked || walk.Health.Dead) return;
            side = swing.Left ? 1 : -1;
            stun = .29f;
            fist.Cancel();
            buffer = 0;
        }

        public void Dispose()
        {
            if (late) { late.owner = null; Object.Destroy(late); }
            corpse?.Dispose();
            corpse = null;
            if (Guard) Object.Destroy(Guard.gameObject);
        }
    }
}
