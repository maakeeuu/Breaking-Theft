using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // A single prop and ammo pool follow ownership across both actors and the world.
    public sealed partial class Revolver : System.IDisposable
    {
        public const int TargetLayer = 30;
        const int Mask = 1 << TargetLayer;
        const float ReloadDuration = 2.15f;
        const int Capacity = 5;
        readonly Walk walk;
        readonly WalterMotion pose;
        readonly PatioGlass glass;
        int keyHits;
        readonly GameObject model, targets;
        readonly System.Collections.Generic.List<Transform> movingTargets = new();
        readonly ShotEffects fx;
        readonly RevolverAudio audio;
        float cooldown, reloadTime, settle;
        bool queued;
        internal int Loaded { get; private set; } = Capacity;
        internal int Reserve { get; private set; } = 20;
        internal bool Drawn => !InWorld && model.activeSelf;
        internal bool Reloading => reloadTime > 0;
        internal float ReloadProgress => 1f - reloadTime / ReloadDuration;
        internal float Recoil => pose.Kick;
        internal float Raised => pose.AimWeight;
        internal bool Aiming => Drawn && !Reloading && (settle > 0 || queued);
        internal int Hits => fx.ImpactCount + keyHits + glass.Broken;
        internal string LastSurface { get; private set; }

        internal Revolver(Walk walk, WalterMotion actor)
        {
            this.walk = walk;
            pose = actor;
            model = Object.Instantiate(Resources.Load<GameObject>("NM/Revolver"), actor.transform, false);
            model.SetActive(false);
            pose.Revolver = model.transform;
            BindWorldItem();
            targets = Object.Instantiate(Resources.Load<GameObject>("NM/ShotTargets"));
            // The archive stores closed panels in world space. Bind only the matching
            // proxies to the pivots already used by the scene before any panel moves.
            foreach (string name in new[] { "Front hinge", "Garage hinge", "Utility hinge",
                        "Patio slider", "Floor hatch", "Springboard" })
            {
                var pivot = GameObject.Find(name).transform;
                for (int i = pivot.childCount - 1; i >= 0; --i)
                {
                    var proxy = targets.transform.Find(pivot.GetChild(i).name);
                    if (!proxy) continue;
                    proxy.SetParent(pivot, true);
                    movingTargets.Add(proxy);
                }
            }
            glass = new PatioGlass(targets);
            fx = new ShotEffects(actor.transform);
            audio = new RevolverAudio(actor.gameObject);
        }

        internal bool FixedSurface(Collider surface) => surface.transform.parent == targets.transform;

        internal void Show(bool draw)
        {
            if (InWorld || Drawn == draw) return;
            model.SetActive(draw);
            if (!draw)
            {
                audio.CancelReload();
                pose.AimWeight = pose.Kick = pose.ReloadWeight = 0;
                queued = false;
                reloadTime = settle = 0;
            }
        }

        internal void Advance(float dt, float pitch, bool aim, bool trigger, bool reload)
        {
            fx.Tick(dt);
            glass.Tick(dt);
            cooldown = Mathf.Max(0, cooldown - dt);
            if (!Drawn || interactionFrame == Time.frameCount) return;
            pose.AimPitch = pitch;
            pose.Kick = Mathf.MoveTowards(pose.Kick, 0, dt * 5.2f);
            settle = Mathf.Max(0, settle - dt);
            if (!Reloading && reload && Loaded < Capacity && Reserve > 0 && !queued)
            {
                reloadTime = ReloadDuration;
                audio.Reload();
            }
            if (Reloading)
            {
                settle = 0;
                reloadTime = Mathf.Max(0, reloadTime - dt);
                pose.ReloadWeight = Mathf.SmoothStep(0, 1, Mathf.Min(ReloadDuration - reloadTime, reloadTime) * 3.5f);
                if (!Reloading)
                {
                    int take = Mathf.Min(Capacity - Loaded, Reserve);
                    Loaded += take;
                    Reserve -= take;
                }
            }
            else
            {
                if (aim) settle = .05f;
                if (trigger && cooldown <= 0 && !queued)
                {
                    if (Loaded == 0) { audio.Click(); cooldown = .2f; }
                    else queued = true;
                }
            }
            pose.AimWeight = Mathf.MoveTowards(pose.AimWeight, Aiming ? 1f : 0f, dt * 5);
        }

        // Resolve after the arm animation and the shoulder camera have both updated.
        internal void ResolveShot(Camera view)
        {
            fx.SyncMarks();
            if (!queued || Raised < .99f || !Drawn) return;
            queued = false;
            cooldown = .28f;
            settle = .6f;
            Loaded--;
            LastSurface = null;
            var barrel = model.transform;
            Vector3 muzzle = barrel.TransformPoint(0, .06765f, .1411f);
            var centre = view.ViewportPointToRay(new Vector3(.5f,.5f));
            bool onSurface = Physics.Raycast(centre, out var crosshair, 80, Mask);
            bool centreKey = walk.Keys.TryRayHit(centre, onSurface ? crosshair.distance : 80f, out float keyDistance);
            var target = centreKey ? centre.GetPoint(keyDistance) : onSurface ? crosshair.point : centre.GetPoint(80);
            // A nearby edge can stand between the hand and the crosshair. Also
            // check the reach of the extended arm so it cannot fire through a wall.
            Vector3 shoulder = pose.transform.TransformPoint(.14f,1.44f-.156f*pose.Sneak,0);
            bool blocked = Physics.Linecast(shoulder, muzzle, out var hit, Mask);
            // Preserve a confirmed surface even if the second ray ends on a triangle seam.
            bool intercepted = blocked || Physics.Linecast(muzzle, target, out hit, Mask);
            bool hitKey = false;
            if (!blocked)
            {
                var travel = target - muzzle;
                float length = travel.magnitude;
                if (length > .0001f)
                {
                    var path = new Ray(muzzle, travel / length);
                    if (walk.Keys.TryRayHit(path, intercepted ? hit.distance : length, out float nearest))
                        hitKey = walk.Keys.TryImpulse(path.GetPoint(nearest), path.direction);
                    else if (!intercepted && centreKey)
                        hitKey = walk.Keys.TryImpulse(target, path.direction);
                }
            }
            if (hitKey)
            {
                LastSurface = "HouseKeys";
                keyHits++;
            }
            else if (intercepted || (!centreKey && onSurface))
            {
                if (!intercepted) hit = crosshair;
                LastSurface = hit.collider.name;
                if (!glass.TryBreak(hit)) fx.Impact(hit);
            }
            fx.Flash(blocked ? hit.point + hit.normal * .045f : muzzle, barrel.forward);
            audio.Shot();
            pose.Kick = 1;
        }

        public void Dispose()
        {
            glass.Dispose();
            audio.Dispose();
            fx.Dispose();
            if (model) Object.Destroy(model);
            foreach (var proxy in movingTargets)
                if (proxy) Object.Destroy(proxy.gameObject);
            if (targets) Object.Destroy(targets);
        }
    }
}
