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
        readonly HouseWindows windows;
        readonly SaulOfficeGlass officeGlass = new();
        readonly JesseHouseGlass jesseGlass = new();
        int keyHits, vehicleHits;
        readonly System.Func<Camera,Vector3,bool> keyVisible;
        bool clickedKey;
        Vector3 clickedPoint, clickedPosition, clickedForward;
        Quaternion clickedRotation;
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
        internal int Hits => fx.ImpactCount + keyHits + glass.Broken + windows.Broken + officeGlass.Broken + jesseGlass.Broken + vehicleHits;
        internal string LastSurface { get; private set; }

        internal Revolver(Walk walk, WalterMotion actor)
        {
            this.walk = walk;
            keyVisible = KeyVisible;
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
            windows = new HouseWindows(targets);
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
                queued = clickedKey = false;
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
                    else
                    {
                        queued = true;
                        // Input belongs to the camera frame the player saw, not the
                        // later shoulder pose. Keep only a real, visible loose item.
                        clickedKey = PickKey(walk.view,out clickedPoint);
                        if(clickedKey)
                        {
                            clickedPosition=walk.Keys.Model.position;
                            clickedRotation=walk.Keys.Model.rotation;
                            clickedForward=walk.view.transform.forward;
                        }
                    }
                }
            }
            pose.AimWeight = Mathf.MoveTowards(pose.AimWeight, Aiming ? 1f : 0f, dt * 5);
        }

        struct SceneHit
        {
            internal RaycastHit house;
            internal MesaSurface car;
            internal Car vehicleOwner;
            internal bool vehicle;
            internal Vector3 Point => vehicle ? car.Point : house.point;
            internal Vector3 Normal => vehicle ? car.Normal : house.normal;
            internal float Distance => vehicle ? car.Distance : house.distance;
        }

        // All three segments share the same ordering. An opaque car surface
        // blocks a farther window or world item just like the archived house does.
        bool SceneFirst(Ray ray,float reach,out SceneHit hit)
        {
            hit=default;
            if(reach<=0f)return false;
            bool house=Physics.Raycast(ray,out hit.house,reach,Mask) && windows.ThroughSheer(ray,reach,ref hit.house);
            float limit=house?hit.house.distance:reach;
            foreach(var candidate in walk.Vehicles)
            {
                if(!candidate.TryRaySurface(ray,limit,out var vehicle) || ((house || hit.vehicle) && vehicle.Distance>=limit))continue;
                limit=vehicle.Distance;hit.car=vehicle;hit.vehicle=true;hit.vehicleOwner=candidate;
            }
            return house || hit.vehicle;
        }

        internal string ProbeSurface(Ray ray,float reach) =>
            !SceneFirst(ray,reach,out var hit) ? null : hit.vehicle ? hit.car.Name : hit.house.collider.name;

        bool KeyVisible(Camera view,Vector3 point) => VisiblePoint(view,point,out _);

        bool VisiblePoint(Camera view,Vector3 point,out Vector3 contact)
        {
            contact=default;
            Vector3 screen=view.WorldToViewportPoint(point);
            if(screen.z<=view.nearClipPlane || screen.x<0 || screen.x>1 || screen.y<0 || screen.y>1)return false;
            Ray ray=view.ViewportPointToRay(screen);
            float dist=Vector3.Dot(point-ray.origin,ray.direction);
            // The tolerance is only for solving triangle boundaries. It never
            // extends the visibility check through the nearest scene blocker.
            if(dist<=0 || dist>80 || !walk.Keys.TryRayHit(ray,dist+.0003f,out float d) ||
                (SceneFirst(ray,d,out var wall) && wall.Distance<d))return false;
            contact=ray.GetPoint(d); return true;
        }

        bool PickKey(Camera view,out Vector3 point)
        {
            Ray centre=view.ViewportPointToRay(new Vector3(.5f,.5f));
            if(walk.Keys.TryRayHit(centre,80,out float d) &&
                (!SceneFirst(centre,d,out var wall) || wall.Distance>=d))
            {
                point=centre.GetPoint(d); return true;
            }
            if(walk.Keys.TryReticlePoint(view,keyVisible,out var sample) &&
                VisiblePoint(view,sample,out point))return true;
            point=default; return false;
        }

        // Resolve after the animation and current shoulder camera have updated;
        // the previously clicked key must still be there and clear from both views.
        internal void ResolveShot(Camera view)
        {
            fx.SyncMarks();
            if (!queued || Raised < .99f || !Drawn) return;
            queued=false;
            cooldown=.28f;
            settle=.6f;
            Loaded--;
            walk.Crowd?.Alarm(walk.transform.position,65,true);
            LastSurface=null;
            var barrel=model.transform;
            Vector3 muzzle=barrel.TransformPoint(0,.06765f,.1411f);
            Ray centre=view.ViewportPointToRay(new Vector3(.5f,.5f));
            bool onSurface=SceneFirst(centre,80,out var crosshair);
            bool sameItem=clickedKey && (walk.Keys.Model.position-clickedPosition).sqrMagnitude<.000001f &&
                Quaternion.Angle(walk.Keys.Model.rotation,clickedRotation)<.25f &&
                Vector3.Dot(view.transform.forward,clickedForward)>.996f;
            clickedKey=false;
            Vector3 target=default;
            bool centreKey=sameItem && VisiblePoint(view,clickedPoint,out target);
            if(!centreKey)centreKey=PickKey(view,out target);
            if(!centreKey)target=onSurface?crosshair.Point:centre.GetPoint(80);

            Vector3 shoulder=pose.transform.TransformPoint(.14f,1.44f-.156f*pose.Sneak,0);
            Vector3 arm=muzzle-shoulder, travel=target-muzzle;
            Ray path=new Ray(muzzle,travel.normalized);
            bool blocked=SceneFirst(new Ray(shoulder,arm.normalized),arm.magnitude,out var hit);
            bool intercepted=blocked || SceneFirst(path,travel.magnitude,out hit);
            bool key=false;
            if(!blocked && travel.sqrMagnitude>1e-8f)
            {
                float stop=intercepted?hit.Distance:travel.magnitude;
                if(walk.Keys.TryRayHit(path,stop,out float nearest) && (!intercepted || nearest<hit.Distance))
                    key=walk.Keys.TryImpulse(path.GetPoint(nearest),path.direction);
                else if(!intercepted && centreKey)
                    key=walk.Keys.TryImpulse(target,path.direction); // same triangle, edge-roundoff fallback
            }
            if(key) { LastSurface="HouseKeys"; keyHits++; }
            else if(intercepted || (!centreKey && onSurface))
            {
                if(!intercepted)hit=crosshair;
                if(hit.vehicle)
                {
                    LastSurface=hit.car.Name;
                    hit.vehicleOwner.StrikeSurface(hit.car,blocked?arm.normalized:path.direction);
                    vehicleHits++;
                }
                else
                {
                    LastSurface=hit.house.collider.name;
                    var direction = blocked ? arm.normalized : path.direction;
                    if(StreetDamage.Hand(hit.house.collider,hit.Point,direction,true,false))vehicleHits++;
                    else if(!glass.TryBreak(hit.house))
                    {
                        // The shot proxy has empty bounds once Shatter disables it.
                        var pane=hit.house.collider;
                        var bounds=pane.bounds;
                        if(windows.TryBreak(hit.house,direction) || officeGlass.TryBreak(hit.house,direction) ||
                            jesseGlass.TryBreak(hit.house,direction))walk.RememberWindow(pane,bounds);
                        else fx.Impact(hit.house);
                    }
                }
            }
            fx.Flash(blocked?hit.Point+hit.Normal*.045f:muzzle,barrel.forward);
            audio.Shot(walk.Interior.At(walk.transform.position) != InteriorKind.Outside);
            pose.Kick=1;
        }

        public void Dispose()
        {
            jesseGlass.Dispose();
            officeGlass.Dispose();
            windows.Dispose();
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
