using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    // Rev2 metre coordinates. The coach, doorway, workbench and cockpit all travel together.
    internal sealed partial class Motorhome : System.IDisposable
    {
        enum State { Outside, Boarding, Aisle, Driver, Leaving }
        readonly Walk walk;
        readonly WalterMotion pose;
        readonly CharacterController body;
        readonly RvArt art;
        readonly RvWorkshop workshop;
        readonly VehicleSeatRig seat;
        readonly Transform actor, root;
        readonly Camera camera;
        readonly Vector3 insideStep=new(.27f,1.035f,1.45f);
        readonly Vector3 centreSeat=new(-.655f,.96f,3.10f);
        internal readonly RvDrive Drive;
        internal Transform Root=>root;
        internal Transform Coach=>art.Body;
        internal bool Inside=>state!=State.Outside;
        internal bool Driving=>state==State.Driver;
        internal bool MovingThroughDoor=>state==State.Boarding || state==State.Leaving;
        internal Vector3 Entrance=>root.TransformPoint(new Vector3(2.06f,0,1.40f));
        internal Vector3 OutsideParking=>root.TransformPoint(new Vector3(7,0,1.4f));
        internal Vector3 Table=>root.TransformPoint(new Vector3(-.84f,1.95f,-1.62f));
        internal Vector3 WorkSpot=>root.TransformPoint(new Vector3(-.12f,1.03f,-1.62f));
        internal Vector3 SeatSpot=>root.TransformPoint(new Vector3(-.02f,.99f,2.52f));
        internal Vector3 DoorSpot=>root.TransformPoint(insideStep);
        Vector3 Local=>root.InverseTransformPoint(actor.position);
        internal bool ByDoor
        {
            get
            {
                if(Driving || MovingThroughDoor)return false;
                Vector3 p=Local;
                return Inside ? p.x>-.23f && Mathf.Abs(p.z-1.455f)<.64f :
                    p.x>1.17f && p.x<2.87f && Mathf.Abs(p.z-1.455f)<1.07f && Mathf.Abs(p.y)<.68f;
            }
        }
        internal bool BySeat=>state==State.Aisle && Local.z>=2.09f && Local.x<.34f;
        internal bool ByTable=>state==State.Aisle && Mathf.Abs(Local.z+1.62f)<.92f && Local.x<.48f;
        internal string Notice=>noticeLeft>0?notice:null;
        internal bool TestUse;
        internal Vector2 TestMove;
        internal void Face(float degrees,float elevation=10)
        {
            yaw=root.eulerAngles.y+degrees;
            pitch=elevation;
        }
        State state;
        string notice;
        float noticeLeft,yaw,pitch,doorTime,footPhase;
        float normalNear,normalFov;
        int normalMask;
        Vector3 landing;
        Vector2 stride;
        const int World=(1<<0)|(1<<9);

        internal Motorhome(Walk owner)
        {
            walk=owner;
            pose=owner.GetComponent<WalterMotion>();
            body=owner.GetComponent<CharacterController>();
            actor=owner.transform;
            camera=owner.view;
            root=new GameObject("Rev2 • rolling workshop").transform;
            root.gameObject.layer=9;
            Vector3 p=new(-2164f,0,-1886f);
            p.y=Street.Height(p);
            root.SetPositionAndRotation(p,Quaternion.Euler(0,-90,0));
            art=new RvArt(root);
            workshop=new RvWorkshop(art.Body);
            // Register only the structural shell with traffic. A continuous floor also
            // keeps the active controller from falling into the step well.
            Solid(root,new(0,.62f,0),new(2.45f,.68f,9.54f));
            Solid(root,new(0,.985f,-1.13f),new(2.34f,.05f,6.94f));
            Solid(root,new(-1.184f,1.99f,0),new(.112f,2.05f,9.22f));
            Solid(root,new( 1.184f,1.99f,0),new(.112f,2.05f,9.22f));
            Solid(root,new(0,2,-4.55f),new(2.38f,2.08f,.13f));
            Solid(root,new(0,2, 4.51f),new(2.38f,2.08f,.14f));
            Solid(root,new(0,3.13f,0),new(2.41f,.25f,9.21f));
            var furniture=new GameObject("Interior contacts").transform;
            furniture.gameObject.layer=9;
            furniture.SetParent(root,false);
            Solid(furniture,new(0,1.53f,4.07f),new(2.28f,1.17f,.81f));
            foreach(float x in new[]{-.655f,.655f})
                Solid(furniture,new(x,1.49f,3.1f),new(.6f,1.08f,.78f));
            Solid(furniture,new(-.875f,1.47f,-1.21f),new(.6f,.92f,4.3f));
            Solid(furniture,new(.92f,1.48f,-3.47f),new(.45f,.94f,1.92f));
            Solid(furniture,new(0,1.50f,-4.21f),new(2.27f,1.02f,.52f));
            Drive=new RvDrive(owner,root,art);
            seat=new VehicleSeatRig
            {
                BodyFrame=art.Body, DoorPullAnchor=art.Body,
                Seat=new(0,.48f,0),Pelvis=new(0,.578f,.066f),
                Wheel=new(.023f,.705f,.435f),WheelAxis=new Vector3(0,-.592f,.806f).normalized,
                GripL=new(-.155f,.733f,.403f),GripR=new(.202f,.733f,.403f),
                WheelOrientation=Quaternion.Euler(33,0,0),
                Gas=new(.115f,.047f,.637f),Brake=new(-.005f,.06f,.586f),FootRest=new(-.12f,0,.587f)
            };
            Physics.SyncTransforms();
        }

        static void Solid(Transform at,Vector3 centre,Vector3 size)
        {
            var box=at.gameObject.AddComponent<BoxCollider>();
            box.center=centre;
            box.size=size;
        }

        void Warn(string message)
        {
            notice=message;
            noticeLeft=2.2f;
        }

        void RestoreLens()
        {
            camera.nearClipPlane=normalNear;
            camera.fieldOfView=normalFov;
            camera.cullingMask=normalMask;
        }

        void CabinLens()
        {
            camera.nearClipPlane=.034f;
            camera.fieldOfView=76;
            camera.cullingMask=~(1<<8);
            HDCamera.GetOrCreate(camera).Reset();
        }

        bool FindExit()
        {
            // Search the side of the door first. Never put the player in a wall
            // or under a car, even after parking next to another vehicle.
            Physics.SyncTransforms();
            for(int i=0;i<5;i++)
            {
                float dz=i==0?0:((i&1)==0?1:-1)*.52f*((i+1)/2);
                var p=Entrance+root.forward*dz;
                if(!Physics.Raycast(p+Vector3.up*1.15f,Vector3.down,out var h,2.15f,1,QueryTriggerInteraction.Ignore) ||
                    h.normal.y<.8f || Mathf.Abs(p.y-h.point.y)>.54f)continue;
                p.y=h.point.y+.025f;
                if(Physics.CheckCapsule(p+Vector3.up*.31f,p+Vector3.up*1.54f,.269f,World,QueryTriggerInteraction.Ignore))continue;
                if(Physics.CheckCapsule(p+Vector3.up*.98f,Entrance-root.right*.44f+Vector3.up*.98f,.23f,World,QueryTriggerInteraction.Ignore))continue;
                landing=p;
                return true;
            }
            return false;
        }

        void OpenDoor(bool enter)
        {
            if(enter)
            {
                normalMask=~0;
                normalNear=camera.nearClipPlane;
                normalFov=camera.fieldOfView;
                walk.ReadyForCabin();
                walk.menu.Wheel.FreeHand();
                walk.Keys.Pocket();
                walk.Cash.Pocket();
                walk.Weapon.Show(false);
                landing=actor.position;
                CabinLens();
            }
            state=enter?State.Boarding:State.Leaving;
            doorTime=0;
            noticeLeft=0;
            stride=Vector2.zero;
            body.enabled=false;
            walk.menu.HandsBusy=true;
            Drive.Door(true);
        }

        void Passage(float dt)
        {
            bool enter=state==State.Boarding;
            float t=Mathf.Clamp01((doorTime+=dt)/1.18f);
            float blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.16f,.86f,t));
            float u=enter?blend:1-blend;
            art.Door(Mathf.SmoothStep(0,1,Mathf.Clamp01(Mathf.Min(t/.27f,(1-t)/.23f))));
            var point=Vector3.Lerp(landing,DoorSpot,u);
            float lift=Mathf.Sin(Mathf.PI*u);
            point.y+=.115f*lift;
            yaw=root.eulerAngles.y+(enter?-90:90);
            pitch=15*lift;
            actor.SetPositionAndRotation(point,Quaternion.Euler(0,yaw,0));
            pose.Crouch=lift*.56f;
            pose.Drive(1.25f*lift,dt);
            if(t<1)return;
            body.enabled=true;
            walk.menu.HandsBusy=false;
            Drive.Door(false);
            if(enter)
            {
                state=State.Aisle;
                yaw=root.eulerAngles.y-118;
                pitch=10;
            }
            else
            {
                state=State.Outside;
                RestoreLens();
                walk.SetOrbit(yaw,11,1.85f);
                HDCamera.GetOrCreate(camera).Reset();
            }
        }

        void TakeWheel()
        {
            stride=Vector2.zero;
            body.enabled=false;
            state=State.Driver;
            walk.menu.HandsBusy=true;
            RestoreLens();
            Drive.Begin();
            DriverPose(0,.016f);
        }

        void DriverPose(float pedal,float dt)
        {
            actor.SetPositionAndRotation(art.Body.TransformPoint(centreSeat),art.Body.rotation);
            pose.Motorist(1,Drive.Steering,pedal,dt,seat);
        }

        void StandUp()
        {
            Drive.End();
            state=State.Aisle;
            walk.menu.HandsBusy=false;
            yaw=root.eulerAngles.y+180;
            pitch=8;
            actor.SetPositionAndRotation(SeatSpot,Quaternion.Euler(0,yaw,0));
            body.enabled=true;
            pose.ResetLocomotion();
            pose.Drive(0,.016f);
            CabinLens();
        }

        void InAisle(float dt,Vector2 axes)
        {
            if(!Probe.Active)
            {
                yaw+=Input.GetAxisRaw("Mouse X")*2.35f*walk.menu.Sensitivity;
                pitch=Mathf.Clamp(pitch-Input.GetAxisRaw("Mouse Y")*1.93f*walk.menu.Sensitivity,-72,74);
            }
            actor.rotation=Quaternion.Euler(0,yaw,0);
            stride=Vector2.MoveTowards(stride,Vector2.ClampMagnitude(axes,1)*(walk.menu.HasCase?.88f:1.55f),dt*8);
            var d=actor.rotation*new Vector3(stride.x,-1.5f,stride.y);
            Vector3 before=actor.position;
            body.Move(d*dt);
            float speed=Vector3.ProjectOnPlane(actor.position-before,Vector3.up).magnitude/Mathf.Max(.001f,dt);
            footPhase+=speed*dt*5.6f;
            pose.Drive(speed,dt);
        }

        internal bool Advance(float dt,bool allowBoard)
        {
            if(dt<=0)return Inside;
            noticeLeft=Mathf.Max(0,noticeLeft-dt);
            workshop.Light(Inside || (actor.position-root.position).sqrMagnitude<35*35);
            bool use=Probe.Active?TestUse:Input.GetKeyDown(KeyCode.E);
            TestUse=false;
            if(state==State.Outside)
            {
                if(!use || Drive.Slide.Active || !ByDoor || !allowBoard)return false;
                if(walk.menu.HasCase){Warn("Положите кейс в багажник Mesa");return false;}
                OpenDoor(true);
            }
            else walk.Health.Advance(dt,false);
            if(MovingThroughDoor){Passage(dt);return true;}
            var axes=Probe.Active?TestMove:new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            if(Driving)
            {
                if(use)
                {
                    if(Drive.CanExit){StandUp();return true;}
                    Warn("Остановите автодом, чтобы встать");
                }
                if(!Probe.Active && Input.GetKeyDown(KeyCode.F))
                {
                    if(Drive.FuelLitres<=0)Warn(Drive.AtPump?"Выйдите к колонке":
                        Drive.RequestFuel()?"Топливо доставлено":"Остановитесь для заправки");
                    else Drive.ToggleEngine();
                }
                if(!Probe.Active && Input.GetKeyDown(KeyCode.L))Drive.ToggleLights();
                bool hand=!Probe.Active && Input.GetKey(KeyCode.Space);
                float pitch=AirControls.ReadPitch();
                float service=Probe.Active?0:DrivePad.Merge(ref axes,ref hand,ref pitch,Drive.Reversing);
                Drive.Tick(dt,axes,hand,!Probe.Active && Input.GetKey(KeyCode.B),pitch,service);
                DriverPose(axes.y,dt);
                return true;
            }
            if(use && ByDoor)
            {
                if(FindExit())OpenDoor(false);
                else Warn("Дверь заблокирована. Переставьте автодом");
            }
            else if(use && BySeat && !walk.menu.HasCase)TakeWheel();
            else InAisle(dt,axes);
            return true;
        }

        internal void View(float dt)
        {
            if(Driving){Drive.View(dt);return;}
            var eye=actor.position+Vector3.up*(1.615f-.43f*pose.Crouch+.012f*Mathf.Sin(footPhase*2)*stride.magnitude);
            camera.transform.SetPositionAndRotation(eye,Quaternion.Euler(pitch,yaw,0));
        }

        internal void Abort()
        {
            if(!Inside)return;
            if(Driving)Drive.End();
            RestoreLens();
            state=State.Outside;
            art.Door(0);
            walk.menu.HandsBusy=false;
            body.enabled=true;
        }

        public void Dispose()
        {
            Drive.Dispose();
            workshop.Dispose();
            art.Dispose();
            if(root)Object.Destroy(root.gameObject);
        }
    }

    public sealed partial class Walk
    {
        internal Motorhome Rv {get;private set;}
        internal void ReadyForCabin()
        {
            ClearGroundMotion();
            quiet=menu.Quiet=false;
            velocity=Vector3.zero;
            vertical=-1.5f;
            turnRate=0;
            motion.Sneak=motion.Crouch=motion.Bump=motion.Land=0;
            motion.Air=-1;
            menu.MovementHint=menu.HatchHint=null;
        }
    }
}
