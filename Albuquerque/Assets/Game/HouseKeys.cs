using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // One physical ring. An inventory entry exists only while a hero owns it.
    internal sealed partial class HouseKeys : System.IDisposable
    {
        enum State { Resting, Held, Pocket, Flying, Lost, Ignition }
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
        readonly HitPart[] hitParts;
        bool struck;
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
        internal bool WithOtherHero => (InHand || state == State.Pocket) && ownerIsJesse != cast.IsJesse;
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
            var filters = model.GetComponentsInChildren<MeshFilter>();
            hitParts = new HitPart[filters.Length];
            for (int i=0;i<filters.Length;i++) hitParts[i] = new HitPart(filters[i]);
            // The camera sometimes hides the avatar layer near walls. Loose keys
            // belong to the scenery and must still be visible there.
            foreach (var r in renderers) r.gameObject.layer = 0;
            audio = new KeyAudio(model.gameObject);
            Rest(Home,HomeAngle);
        }

        // A ray test only when the player acts. These four tiny meshes already
        // exist on the single ring. No extra physics objects, scene layers,
        // per-shot allocations, or writes to the renderer or asset.
        readonly struct HitPart
        {
            readonly Transform frame;
            readonly Bounds bounds;
            readonly Vector3[] vertices;
            readonly int[] triangles;
            // Reused projection scratch: x/y in pixels relative to the reticle, z = clip W.
            readonly Vector3[] projected;
            internal HitPart(MeshFilter filter)
            {
                frame = filter.transform;
                var mesh = filter.sharedMesh;
                bounds = mesh.bounds;
                // Current .abq imports are readable. A future stripped mesh
                // still has a tight per-material box and must not break Awake.
                vertices = mesh.isReadable ? mesh.vertices : null;
                triangles = mesh.isReadable ? mesh.triangles : null;
                projected = vertices==null ? null : new Vector3[vertices.Length];
            }
            // Return a point on real item geometry inside the visible reticle, not an
            // enlarged world collider. Only consider mesh edges when the centre ray misses.
            internal bool NearReticle(Camera view, Ray centre, float limitSq, out Vector3 point, out float score)
            {
                point=default; score=limitSq;
                if(projected==null)return false;
                var inv=frame.worldToLocalMatrix;
                var d=inv.MultiplyVector(centre.direction);
                if(d.sqrMagnitude<1e-12f)return false;
                var expanded=bounds;
                const float diameter=.038f; // max 19 mm to actual metal, even at long range
                Vector3 scale=frame.lossyScale;
                expanded.Expand(new Vector3(diameter/Mathf.Max(.0001f,Mathf.Abs(scale.x)),
                    diameter/Mathf.Max(.0001f,Mathf.Abs(scale.y)),diameter/Mathf.Max(.0001f,Mathf.Abs(scale.z))));
                if(!expanded.IntersectRay(new Ray(inv.MultiplyPoint3x4(centre.origin),d.normalized)))return false;
                var world=frame.localToWorldMatrix;
                var clip=view.nonJitteredProjectionMatrix*view.worldToCameraMatrix*world;
                float hw=view.pixelWidth*.5f, hh=view.pixelHeight*.5f;
                for(int i=0;i<vertices.Length;i++)
                {
                    Vector3 v=vertices[i];
                    Vector4 h=clip*new Vector4(v.x,v.y,v.z,1);
                    projected[i]=h.w>.0001f?new Vector3(hw*h.x/h.w,hh*h.y/h.w,h.w):new Vector3(0,0,-1);
                }
                bool found=false;
                for(int i=0;i<triangles.Length;i+=3)
                {
                    int a=triangles[i], b=triangles[i+1], c=triangles[i+2];
                    if(projected[a].z<=0 || projected[b].z<=0 || projected[c].z<=0)continue;
                    found |= NearEdge(projected[a],projected[b],vertices[a],vertices[b],vertices[c],world,centre,ref score,ref point);
                    found |= NearEdge(projected[b],projected[c],vertices[b],vertices[c],vertices[a],world,centre,ref score,ref point);
                    found |= NearEdge(projected[c],projected[a],vertices[c],vertices[a],vertices[b],world,centre,ref score,ref point);
                }
                return found;
            }

            static bool NearEdge(Vector3 sa,Vector3 sb,Vector3 a,Vector3 b,Vector3 c,Matrix4x4 world,
                                 Ray centre,ref float score,ref Vector3 point)
            {
                float dx=sb.x-sa.x,dy=sb.y-sa.y,den=dx*dx+dy*dy;
                float t=den>1e-10f?Mathf.Clamp01(-(sa.x*dx+sa.y*dy)/den):0f;
                float x=sa.x+t*dx,y=sa.y+t*dy,s=x*x+y*y;
                if(s>=score)return false;
                // Perspective-correct interpolation; nudge into the triangle to avoid
                // classifying a shared edge differently during the subsequent LOS test.
                float u=t*sa.z/((1-t)*sb.z+t*sa.z);
                Vector3 q=world.MultiplyPoint3x4(Vector3.Lerp(Vector3.Lerp(a,b,u),(a+b+c)/3f,.001f));
                float along=Vector3.Dot(q-centre.origin,centre.direction);
                if(along<=0 || along>80f || (centre.GetPoint(along)-q).sqrMagnitude>.019f*.019f)return false;
                score=s; point=q; return true;
            }

            internal bool RayHit(Ray ray, ref float nearest)
            {
                var matrix = frame.worldToLocalMatrix;
                var direction = matrix.MultiplyVector(ray.direction);
                float scale = direction.magnitude;
                if (scale < 1e-6f) return false;
                var local = new Ray(matrix.MultiplyPoint3x4(ray.origin),direction/scale);
                if (!bounds.IntersectRay(local,out float enter) || enter > nearest*scale) return false;
                if (vertices == null) { nearest = Mathf.Max(0,enter)/scale; return true; }
                bool found = false;
                for (int i=0;i<triangles.Length;i+=3)
                {
                    var a = vertices[triangles[i]];
                    var e = vertices[triangles[i+1]]-a;
                    var f = vertices[triangles[i+2]]-a;
                    var p = Vector3.Cross(local.direction,f);
                    float det = Vector3.Dot(e,p);
                    if (Mathf.Abs(det) < 1e-10f) continue;
                    var t = local.origin-a;
                    float u = Vector3.Dot(t,p)/det;
                    if (u<0 || u>1) continue;
                    var q = Vector3.Cross(t,e);
                    float v = Vector3.Dot(local.direction,q)/det;
                    if (v<0 || u+v>1) continue;
                    float distance = Vector3.Dot(f,q)/(det*scale);
                    if (distance<0 || distance>nearest) continue;
                    nearest = distance;
                    found = true;
                }
                return found;
            }
        }

        bool CanBeStruck => !Busy && (state == State.Resting || state == State.Flying);

        // Query and apply are separate: only the nearest unoccluded receiver on
        // the final segment gets an impulse, never the first cursor candidate.
        internal bool TryRayHit(Ray ray, float maxDistance, out float distance)
        {
            distance = maxDistance;
            if (!CanBeStruck || !(maxDistance>0)) return false;
            bool found = false;
            foreach (var part in hitParts)
                if (part.RayHit(ray, ref distance)) found = true;
            return found;
        }

        internal bool TryReticlePoint(Camera view, System.Func<Camera,Vector3,bool> visible, out Vector3 point)
        {
            point=default;
            if(!CanBeStruck)return false;
            Ray centre=view.ViewportPointToRay(new Vector3(.5f,.5f));
            // Match the HUD's central gap in its reference resolution; don't pick
            // a distant item simply because it has become smaller than the reticle.
            float radius=7f*Mathf.Max(.1f,Mathf.Min(view.pixelWidth/1420f,view.pixelHeight/1080f));
            float best=radius*radius;
            bool found=false;
            foreach(var part in hitParts)
            {
                if(!part.NearReticle(view,centre,best,out var sample,out float score) || !visible(view,sample))continue;
                found=true; best=score; point=sample;
            }
            return found;
        }

        internal bool TryImpulse(Vector3 point, Vector3 direction)
        {
            if (!CanBeStruck || !(direction.sqrMagnitude>1e-8f)) return false;
            bool resting = state == State.Resting;
            var up = resting ? model.up : Vector3.up;
            var centre = model.TransformPoint(Centre);
            var offset = Vector3.ProjectOnPlane(point-centre,up);
            var along = Vector3.ProjectOnPlane(direction.normalized,up);
            if (along.sqrMagnitude < .01f)
                along = offset.sqrMagnitude > .000001f ? offset : Vector3.ProjectOnPlane(model.forward,up);
            if (along.sqrMagnitude < .000001f) along = Vector3.Cross(up,Vector3.right);
            along.Normalize();
            // The ring lies flat on its support, below its flight sweep radius.
            // Raise only the virtual sphere centre to the support tangent plane;
            // otherwise the first sweep would begin inside the table/floor.
            if (resting) flightCentre = centre+up*(Radius-Centre.y+.001f);
            velocity = Vector3.ClampMagnitude((resting?Vector3.zero:velocity*.35f)
                + along*2.7f + up*1.35f,4f);
            float twist = Mathf.Clamp(Vector3.Dot(Vector3.Cross(offset,along),up)*4200f,-180f,180f);
            spin = Vector3.ClampMagnitude((resting?Vector3.zero:spin*.25f)
                + Vector3.Cross(up,along)*460f + up*twist,650f);
            age = 0;
            state = State.Flying;
            struck = true;
            ShowMarker = CanTake = CanPlace = returningHome = false;
            audio.Impact(2.7f,"Keys");
            return true;
        }

        void Rest(Vector3 point, Quaternion rotation)
        {
            model.SetPositionAndRotation(point,rotation);
            state = State.Resting;
            struck = false;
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

        internal bool InIgnition => state == State.Ignition;

        // This is the original ring from the table. The dashboard belongs to the
        // sprung cabin (not the rotating steering wheel or the avatar skeleton).
        internal bool InsertIntoIgnition(Transform cabin)
        {
            if (!Owned || Busy) return false;
            state = State.Ignition;
            pose.HasKeys = false;
            CanTake = CanPlace = ShowMarker = returningHome = false;
            model.SetParent(cabin,false);
            var tilt = Quaternion.Euler(-38,-82,0);
            var slot = new Vector3(-.327f,1.008f,.685f);
            var bladeTip = new Vector3(-.031f,.003f,.072f);
            model.SetLocalPositionAndRotation(slot - tilt*bladeTip,tilt);
            foreach (var r in renderers) r.enabled = true;
            audio.Pocket(); // existing quiet metal contact on the same ring
            return true;
        }

        internal bool RemoveFromIgnition()
        {
            if (!InIgnition) return false;
            model.SetParent(null,true);
            ownerIsJesse = cast.IsJesse;
            state = State.Pocket;
            pose.HasKeys = false;
            foreach (var r in renderers) r.enabled = false;
            audio.Lift();
            return true;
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

        // The original house uses grouped static query surfaces. Authored landmarks
        // use their own query collider as a child of the matching physical collider.
        // Keep moving leaves and dynamic objects out of the placement system.
        bool StableSurface(Collider surface)
        {
            if(!surface || surface.isTrigger || surface.attachedRigidbody)return false;
            if(walk.Weapon.FixedSurface(surface))return true;
            var parent=surface.transform.parent;
            if(surface.gameObject.layer!=Revolver.TargetLayer || !parent ||
                !parent.TryGetComponent<Collider>(out var physical) ||
                physical.gameObject.layer!=0 || !physical.enabled ||
                physical.isTrigger || physical.attachedRigidbody)return false;
            for(var t=surface.transform;t;t=t.parent)
            {
                if(t.GetComponent<SaulOfficeDoor>() || t.GetComponent<JesseGarageDoor>())return false;
                if(t.name=="Albuquerque landmarks")return true;
            }
            return false;
        }

        // Test a small footprint so a ring cannot be placed on an edge, inside a
        // vase, on water or on a moving door. Raycasts use the visible geometry.
        internal bool Support(Vector3 point, Quaternion rotation, Vector3 offset, Vector3[] footprint,
                              bool floor, out RaycastHit hit)
        {
            // The baked shot surfaces remain authoritative indoors and on props.
            // New desert/sidewalk ground is static layer 0, not a shot proxy.
            bool Sample(Vector3 from,float range,bool centreSample,out RaycastHit sample)
            {
                if(Physics.Raycast(from,Vector3.down,out sample,range,Mask))
                    return !centreSample || StableSurface(sample.collider);
                return floor && Street.TryOpenGround(from,out float y) &&
                    Physics.Raycast(from,Vector3.down,out sample,range,1,QueryTriggerInteraction.Ignore) &&
                    !sample.collider.attachedRigidbody && Mathf.Abs(sample.point.y-y)<.008f;
            }
            float height=floor?.24f:1.25f;
            if (!Sample(point+Vector3.up*height,floor?.49f:1.12f,true,out hit) ||
                hit.normal.y<.97f || !Reachable(hit.point) ||
                hit.collider.name.EndsWith("YWater",System.StringComparison.Ordinal))return false;
            Vector3 centre = hit.point + rotation*offset;
            foreach (var corner in footprint)
            {
                var from = centre + rotation*corner + Vector3.up*.1f;
                if (!Sample(from,.12f,false,out var foot) ||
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

        // A released ring continues to fly or return while the hero changes state.
        internal void AdvanceWorld(float dt)
        {
            if(dt<=0)return;
            notice = Mathf.Max(0,notice-dt);
            if (state == State.Flying) Fly(dt);
            else if (state == State.Lost && (age += dt) > 1f)
            {
                Rest(Home,HomeAngle);
                foreach (var r in renderers) r.enabled = true;
                notice = 3;
            }
        }

        // Hands are locked only for the short reach or throw gesture.
        internal void Advance(float dt, bool available,bool edges=true)
        {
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
                if (!CanTake || !edges || !(Probe.Active ? Probe.TakeKeys : Input.GetKeyDown(KeyCode.F))) return;
                destination = point;
                orientation = model.rotation;
                Begin(Gesture.Take);
            }
            else if (InHand)
            {
                var camera = walk.view.transform;
                Vector3 direction = Vector3.ProjectOnPlane(camera.forward,Vector3.up).normalized;
                CanPlace = ShowMarker = FindSurface(direction);
                if (!edges) return;
                if (Probe.Active)
                {
                    if (Probe.DropKeys) Release(false);
                    return;
                }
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
            struck = false;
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

        static Vector3 GroundNormal(Vector3 p, float y)
        {
            // Read only near a contact; use a one-sided slope at the map edge.
            const float d = .12f;
            float Slope(Vector3 step)
            {
                if (Street.TryOpenGround(p+step,out var next)) return (next-y)/d;
                return Street.TryOpenGround(p-step,out var prev) ? (y-prev)/d : 0;
            }
            return new Vector3(-Slope(Vector3.right*d),1,-Slope(Vector3.forward*d)).normalized;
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
                bool native = Physics.SphereCast(flightCentre,Radius,travel.normalized,out var hit,travel.magnitude,Mask);
                var end = flightCentre+travel;
                bool open = Street.TryOpenGround(end,out float floorY);
                bool ground = false;
                float fraction = 1, groundHeight = floorY;
                // Additional walkable terrain need not have shot-target proxies.
                // Compare TOIs instead of landing on virtual ground through a
                // nearer wall or other real collider. Normal thrown keys on the
                // original plot still run the original sphere sweep.
                if (open && end.y-Radius <= floorY && flightCentre.y+Radius >= floorY)
                {
                    float fromY = Street.TryOpenGround(flightCentre,out var previousY) ? previousY : floorY;
                    float before = flightCentre.y-Radius-fromY, after = end.y-Radius-floorY;
                    if (after < before)
                    {
                        fraction = Mathf.Clamp01(before/(before-after));
                        ground = !native || fraction*travel.magnitude < hit.distance;
                        groundHeight = Mathf.Lerp(fromY,floorY,fraction);
                    }
                }
                if (ground || native)
                {
                    var contactPoint = ground ? Vector3.Lerp(flightCentre,end,fraction) : hit.point;
                    if (ground) contactPoint.y = groundHeight;
                    var n = ground ? GroundNormal(contactPoint,groundHeight) : hit.normal;
                    float speed = Mathf.Max(0,-Vector3.Dot(velocity,n));
                    var surface = ground ? "YSand" : hit.collider.name;
                    audio.Impact(speed,surface);
                    if (surface.EndsWith("YWater",System.StringComparison.Ordinal)) { Lost(); break; }
                    flightCentre = contactPoint+n*(Radius+.001f);
                    var slide = Vector3.ProjectOnPlane(velocity,n);
                    bool rolling = struck && n.y > .72f && speed < .7f;
                    if (rolling)
                    {
                        // Only a struck loose ring rolls out after its bounces.
                        // Preserve collision sweeps and damp both slide and spin.
                        velocity = Vector3.MoveTowards(slide,Vector3.zero,.075f);
                        spin = Vector3.ClampMagnitude(Vector3.Cross(n,velocity)*(Mathf.Rad2Deg/Radius),500f);
                    }
                    else
                    {
                        velocity = slide*.51f + n*(speed*.24f);
                        spin *= .53f;
                    }
                    if (n.y > .72f && velocity.sqrMagnitude < (struck?.035f:.32f))
                    {
                        var flat = Quaternion.FromToRotation(Vector3.up,n)*Quaternion.Euler(0,model.eulerAngles.y,0);
                        var contact = contactPoint - flat*new Vector3(Centre.x,0,Centre.z) + n*.001f;
                        if (contact.y-actor.position.y > 1.28f || (!ground && !StableSurface(hit.collider)))
                            Lost();
                        else Rest(contact,flat);
                        break;
                    }
                }
                else flightCentre += travel;
                model.position = flightCentre - model.rotation*Centre;
                // A missing virtual terrain slab may be a real authored excavation.
                // Keep sweeping its actual colliders; only lose the ring at a world
                // limit, below the supported playable depth, or after the usual timeout.
                bool inWorld=Mathf.Abs(flightCentre.x)<=Street.Limit && Mathf.Abs(flightCentre.z)<=Street.Limit;
                if (age > 4f || !inWorld || (open ? flightCentre.y < floorY-2.35f : flightCentre.y < -2.35f)) Lost();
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
