using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // One physical ring. An inventory entry exists only while a hero owns it.
    internal sealed class HouseKeys : System.IDisposable
    {
        enum State { Resting, Held, Pocket, Flying, Lost }
        enum Gesture { None, Take, Place, Toss }
        const int Mask = 1 << Revolver.TargetLayer;
        const float Radius = .023f;
        static readonly Vector3 Centre = new(.0074f,.0041f,.029f);
        static readonly Vector3 Grip = new(0,.0011f,-.015f);
        static readonly Vector3 Home = new(-.412f,.425f,-.562f);
        static readonly Quaternion HomeAngle = Quaternion.Euler(0,-38,0);

        readonly Walk walk;
        readonly WalterMotion pose;
        readonly Cast cast;
        readonly Transform actor, model;
        readonly KeyAudio audio;
        readonly Renderer[] renderers;
        State state;
        Gesture gesture;
        bool ownerIsJesse, released, returningHome;
        float phase, age, swing, notice;
        Vector3 destination, velocity, spin, flightCentre, aim;
        Quaternion orientation;
        string placementSound;
        internal bool InHand => state == State.Held;
        internal bool Busy => gesture != Gesture.None;
        internal bool Owned => (InHand || state == State.Pocket) && ownerIsJesse == cast.IsJesse;
        internal bool CanTake { get; private set; }
        internal bool CanPlace { get; private set; }
        internal bool AtTable => returningHome;
        internal bool Returned => notice > 0;
        internal bool ShowMarker { get; private set; }
        internal Vector3 Marker => walk.view.WorldToViewportPoint(
            (InHand ? destination : model.position) + Vector3.up*.067f);

        internal HouseKeys(Walk walk, WalterMotion pose)
        {
            this.walk = walk;
            this.pose = pose;
            cast = walk.GetComponent<Cast>();
            actor = walk.transform;
            model = Object.Instantiate(Resources.Load<GameObject>("NM/HouseKeys")).transform;
            renderers = model.GetComponentsInChildren<Renderer>();
            // The camera sometimes hides the avatar layer near walls. Loose keys
            // belong to the scenery and must still be visible there.
            foreach (var r in renderers) r.gameObject.layer = 0;
            audio = new KeyAudio(model.gameObject);
            Rest(Home,HomeAngle);
        }

        void Rest(Vector3 point, Quaternion rotation)
        {
            model.SetPositionAndRotation(point,rotation);
            state = State.Resting;
            pose.HasKeys = false;
            ShowMarker = CanTake = CanPlace = false;
        }

        void Carry()
        {
            ownerIsJesse = cast.IsJesse;
            state = State.Held;
            pose.HasKeys = true;
            foreach (var r in renderers) r.enabled = true;
            audio.Lift();
        }

        internal void Pocket()
        {
            if (!InHand || Busy) return;
            state = State.Pocket;
            pose.HasKeys = false;
            audio.Pocket();
            foreach (var r in renderers) r.enabled = false;
            ShowMarker = CanTake = CanPlace = false;
        }

        internal void Toggle()
        {
            if (!Owned || Busy) return;
            if (InHand) Pocket();
            else
            {
                walk.menu.Wheel.FreeHand();
                Carry();
                FollowHand();
            }
        }

        Vector3 Chest => actor.position + Vector3.up*(1.26f - .54f*pose.Crouch - .14f*pose.Sneak);

        bool ClearPath(Vector3 point) =>
            !Physics.Linecast(Chest, point + Vector3.up*.028f, Mask, QueryTriggerInteraction.Ignore);

        internal Transform Model => model;
        internal bool NearRing(Vector3 point) => state==State.Resting && (model.position-point).sqrMagnitude<.14f*.14f;
        internal float PickupDistance => state==State.Resting && Reachable(model.position)
            ? (model.position-actor.position).sqrMagnitude : float.PositiveInfinity;

        static bool WithinReach(Vector3 delta)
        {
            if (delta.y < -.26f || delta.y > 1.28f) return false;
            delta.y = 0;
            return delta.sqrMagnitude <= .90f*.90f;
        }

        internal bool Reachable(Vector3 point) => WithinReach(point - actor.position) && ClearPath(point);

        // Test a small footprint so a ring cannot be placed on an edge, inside a
        // vase, on water or on a moving door. Raycasts use the visible geometry.
        internal bool Support(Vector3 point, Quaternion rotation, Vector3 offset, Vector3[] footprint,
                              bool floor, out RaycastHit hit)
        {
            float height=floor?.24f:1.25f;
            if (!Physics.Raycast(point + Vector3.up*height,Vector3.down,out hit,floor?.49f:1.12f,Mask)
                || hit.normal.y < .97f || !walk.Weapon.FixedSurface(hit.collider) || !Reachable(hit.point)
                || hit.collider.name.EndsWith("YWater",System.StringComparison.Ordinal))
                return false;
            Vector3 centre = hit.point + rotation*offset;
            foreach (var corner in footprint)
            {
                var from = centre + rotation*corner + Vector3.up*.1f;
                if (!Physics.Raycast(from,Vector3.down,out var foot,.12f,Mask) ||
                    Mathf.Abs(foot.point.y-hit.point.y)>.006f || foot.normal.y < .95f) return false;
            }
            return true;
        }

        bool Spot(Vector3 point, Quaternion rotation)
        {
            if (!Support(point,rotation,Centre,corners,false,out var hit) || !walk.Cash.Clear(hit.point))
                return false;
            destination = hit.point + Vector3.up*.001f;
            orientation = rotation;
            placementSound = hit.collider.name;
            return true;
        }

        static readonly Vector3[] corners =
        {
            new(-.038f,0,-.041f),new(.038f,0,-.041f),new(.038f,0,.041f),new(-.038f,0,.041f)
        };

        bool FindSurface(Vector3 direction)
        {
            returningHome = Reachable(Home) && walk.Cash.Clear(Home);
            if (returningHome)
            {
                destination = Home;
                orientation = HomeAngle;
                placementSound = "LnFern";
                return true;
            }
            var rotation = Quaternion.LookRotation(direction);
            Vector3 origin = actor.position + actor.right*.10f;
            return Spot(origin+direction*.56f,rotation) || Spot(origin+direction*.72f,rotation)
                || Spot(origin+direction*.39f,rotation);
        }

        void Begin(Gesture action)
        {
            gesture = action;
            phase = 0;
            released = false;
            ShowMarker = CanTake = CanPlace = false;
            pose.KeyTarget = destination + orientation * Grip;
            walk.menu.Wheel.FreeHand();
            walk.Weapon.Show(false);
        }

        // Run before moving the body. Hands are locked only for the short reach
        // or throw gesture. Walking with the keys in hand remains unrestricted.
        internal void Advance(float dt, bool available)
        {
            notice = Mathf.Max(0,notice-dt);
            if (state == State.Flying) Fly(dt);
            else if (state == State.Lost && (age += dt) > 1f)
            {
                Rest(Home,HomeAngle);
                foreach (var r in renderers) r.enabled = true;
                notice = 3;
            }

            CanTake = CanPlace = ShowMarker = false;
            if (!available) { Pocket(); return; }
            if (Busy) { Animate(dt); return; }
            if (state == State.Pocket) return;
            if (state == State.Resting)
            {
                var point = model.position;
                var delta = point - actor.position;
                float distanceSq = delta.sqrMagnitude;
                if (distanceSq > 3.4f*3.4f) return;
                bool inReach = WithinReach(delta);
                bool clear = (inReach || distanceSq < 8f) && ClearPath(point);
                CanTake = inReach && clear;
                ShowMarker = CanTake || (distanceSq < 8f && clear &&
                    !Physics.Linecast(walk.view.transform.position,point+Vector3.up*.05f,Mask));
                if (!CanTake || !(Probe.Active ? Probe.TakeKeys : Input.GetKeyDown(KeyCode.F))) return;
                destination = point;
                orientation = model.rotation;
                Begin(Gesture.Take);
            }
            else if (InHand)
            {
                var camera = walk.view.transform;
                Vector3 direction = Vector3.ProjectOnPlane(camera.forward,Vector3.up).normalized;
                CanPlace = ShowMarker = FindSurface(direction);
                if (Probe.Active) return;
                if (Input.GetKeyDown(KeyCode.F) && CanPlace) Begin(Gesture.Place);
                else if (Input.GetKeyDown(KeyCode.R)) Pocket();
                else if (Input.GetKeyDown(KeyCode.G)) Release(false);
                else if (Input.GetMouseButtonDown(0))
                {
                    aim = camera.forward;
                    Begin(Gesture.Toss);
                }
            }
            if (Busy) Animate(dt);
        }

        void Animate(float dt)
        {
            bool toss = gesture == Gesture.Toss;
            phase = Mathf.MoveTowards(phase,1,dt/(toss?.58f:.79f));
            var face = toss ? aim : destination-actor.position;
            face.y = 0;
            if (face.sqrMagnitude > .0001f)
                actor.rotation = Quaternion.RotateTowards(actor.rotation, Quaternion.LookRotation(face),dt*740);
            pose.KeyThrow = toss ? phase : 0;
            pose.KeyReach = toss ? 0 : Mathf.SmoothStep(0,1,1-Mathf.Abs(phase*2-1));
        }

        void FollowHand()
        {
            float sway = Mathf.Sin(swing)*8;
            var rotation = actor.rotation*Quaternion.Euler(89+sway,30,10+sway);
            var position = pose.KeyAnchor - rotation*Grip;
            if (pose.KeyReach > 0)
            {
                float contact = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,1,pose.KeyReach));
                rotation = Quaternion.Slerp(rotation,orientation,contact);
                position = Vector3.Lerp(position,destination,contact);
            }
            model.SetPositionAndRotation(position,rotation);
        }

        internal void AfterPose()
        {
            if (InHand)
            {
                swing += Time.deltaTime*6.8f;
                FollowHand();
            }
            if (!Busy) return;
            if (!released && phase >= (gesture == Gesture.Toss ? .75f : .5f))
            {
                released = true;
                if (gesture == Gesture.Take) Carry();
                else if (gesture == Gesture.Place)
                {
                    Rest(destination,orientation);
                    audio.Impact(.69f,placementSound);
                }
                else Release(true);
            }
            if (phase < 1) return;
            pose.KeyThrow = pose.KeyReach = 0;
            gesture = Gesture.None;
        }

        void Release(bool throwing)
        {
            state = State.Flying;
            pose.HasKeys = false;
            ShowMarker = CanPlace = false;
            age = 0;
            flightCentre = model.TransformPoint(Centre);
            velocity = throwing ? aim*6.6f + Vector3.up*1.35f : Vector3.zero;
            spin = throwing ? new Vector3(730,400,310) : new Vector3(125,75,0);
            // Do not start a throw on the far side of a wall if the animated
            // wrist has reached through it. A drop uses the same collision rule.
            var travel = flightCentre - Chest;
            if (Physics.SphereCast(Chest,Radius,travel.normalized,out var wall,travel.magnitude,Mask))
                flightCentre = Chest + travel.normalized*Mathf.Max(0,wall.distance-.005f);
        }

        // Sweep instead of relying on the broad movement boxes. At rest there
        // is no physics work. Small time steps keep deflections stable on hitches.
        void Fly(float dt)
        {
            age += dt;
            while (dt > 0 && state == State.Flying)
            {
                float h = Mathf.Min(.012f,dt);
                dt -= h;
                velocity += Physics.gravity*h;
                var travel = velocity*h;
                model.rotation = Quaternion.Euler(spin*h)*model.rotation;
                if (Physics.SphereCast(flightCentre,Radius,travel.normalized,out var hit,travel.magnitude,Mask))
                {
                    var n = hit.normal;
                    float speed = Mathf.Max(0,-Vector3.Dot(velocity,n));
                    var surface = hit.collider.name;
                    audio.Impact(speed,surface);
                    if (surface.EndsWith("YWater",System.StringComparison.Ordinal)) { Lost(); break; }
                    flightCentre = hit.point+n*(Radius+.001f);
                    velocity = Vector3.ProjectOnPlane(velocity,n)*.51f + n*(speed*.24f);
                    spin *= .53f;
                    if (n.y > .72f && velocity.sqrMagnitude < .32f)
                    {
                        var flat = Quaternion.FromToRotation(Vector3.up,n)*Quaternion.Euler(0,model.eulerAngles.y,0);
                        var contact = hit.point - flat*new Vector3(Centre.x,0,Centre.z) + n*.001f;
                        if (contact.y-actor.position.y > 1.28f || !walk.Weapon.FixedSurface(hit.collider))
                            Lost();
                        else Rest(contact,flat);
                        break;
                    }
                }
                else flightCentre += travel;
                model.position = flightCentre - model.rotation*Centre;
                // Match the playable side of the barriers in exterior.py and yard.py.
                if (age > 4f || flightCentre.y < -2.35f || flightCentre.x < -5.84f ||
                    flightCentre.x > 21.39f || flightCentre.z < -17.49f || flightCentre.z > 20.32f) Lost();
            }
        }

        void Lost()
        {
            state = State.Lost;
            age = 0;
            foreach (var r in renderers) r.enabled = false;
        }

        public void Dispose()
        {
            audio.Dispose();
            if (model) Object.Destroy(model.gameObject);
        }
    }
}
