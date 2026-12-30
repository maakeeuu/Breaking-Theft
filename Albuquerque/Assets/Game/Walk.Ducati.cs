using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    public sealed partial class Walk
    {
        enum DucatiRideState { Outside, Lifting, Boarding, Riding, Leaving }
        DucatiRideState ducatiRideState;
        internal Ducati848Vehicle Ducati {get;private set;}
        internal bool DucatiOccupied=>ducatiRideState!=DucatiRideState.Outside;
        internal bool DucatiRiding=>ducatiRideState==DucatiRideState.Riding;
        internal Ducati848Vehicle.Controls DucatiProbeControl;
        internal bool DucatiProbeManual;
        internal string DucatiProbeView;
        internal static bool DucatiProbeRequested=>Probe.Active && System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-abqDucati")>=0;
        Pose ducatiTransferStart,ducatiExit;
        float ducatiPhase,ducatiYaw,ducatiPitch,ducatiBoom,ducatiFov,ducatiNear,ducatiNotice;
        bool ducatiManual,ducatiCloseView;
        DriveCamera ducatiCamera;
        float ducatiFollow,ducatiLookDelay;
        Pose ducatiViewStart;
        internal DriveCamera DucatiCameraState=>ducatiCamera;
        internal FuelTank.Offer DucatiFuelOffer{get;private set;}
        internal float DucatiFuelProgress{get;private set;}
        int ducatiSide=-1;
        string ducatiText;
        internal static readonly Vector3 DucatiParking=new(12.1f,0,-27.55f);
        void SpawnDucati()
        {
            if(Probe.Active&&!DucatiProbeRequested)return;
            var prefab=Resources.Load<GameObject>("Vehicles/Ducati848");
            if(!prefab)return; // Existing builds without new art retain their exact behavior.
            var go=Instantiate(prefab);go.name="Ducati 848 • 2008";
            Ducati=go.GetComponent<Ducati848Vehicle>();
            if(!Ducati){Debug.LogError("Ducati prefab missing vehicle controller");Destroy(go);return;}
            var p=DucatiParking;p.y=Street.Height(p)+.015f;
            Ducati.Park(p,90);
            MesaCar.World.RegisterVehicle(Ducati.transform);
        }
        void DisposeDucati(){if(Ducati)Destroy(Ducati.gameObject);Ducati=null;}
        readonly Collider[] ducatiClearance=new Collider[12];
        bool FindDucatiFooting(int side,out Pose landing)
        {
            landing=default;
            var dir=Ducati.FlatForward;var right=Vector3.Cross(Vector3.up,dir);
            for(int i=0;i<6;i++)
            {
                float offset=i==0?0:((i&1)==0?1:-1)*.23f*((i+1)/2);
                var p=Ducati.transform.position+right*side*(.83f+(i==5?.27f:0))+dir*(-.23f+offset);
                if(!Physics.Raycast(p+Vector3.up*1.35f,Vector3.down,out var h,2.1f,1,QueryTriggerInteraction.Ignore)||
                    h.normal.y<.8f)continue;
                p.y=h.point.y+.021f;
                int count=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*(body.radius+.01f),p+Vector3.up*(body.height-body.radius-.015f),
                    body.radius-.018f,ducatiClearance,World,QueryTriggerInteraction.Ignore);
                bool blocked=count==ducatiClearance.Length;
                for(int j=0;j<count;j++)
                    if(ducatiClearance[j]!=body && (!Ducati.Fallen || ducatiClearance[j].attachedRigidbody!=Ducati.Body))
                        blocked=true;
                if(blocked)continue;
                landing=new Pose(p,Quaternion.LookRotation(dir,Vector3.up));return true;
            }
            return false;
        }
        bool ApproachDucati(bool use)
        {
            if(!Ducati||DucatiOccupied||Ducati.Autonomous||menu.OnDucatiBlocked())return false;
            // The local axes of a fallen bike point sideways into the ground.
            var d=Quaternion.Inverse(Quaternion.LookRotation(Ducati.FlatForward))*
                (transform.position-Ducati.transform.position);
            if(Mathf.Abs(d.x)>1.65f||Mathf.Abs(d.z+.22f)>1.10f||Mathf.Abs(d.y)>(Ducati.Fallen?1.18f:.65f))return false;
            if(DucatiDown(KeyCode.U))Ducati.ToggleLock();
            menu.MovementHint=Ducati.Fallen?"E — поднять Ducati 848":Ducati.Locked?"U — разблокировать Ducati 848":"E — сесть на Ducati 848";
            if(!use||Ducati.Locked)return false;
            int side=d.x<0?-1:1;
            if(!FindDucatiFooting(side,out var landing))return false;
            // Do not jump the player across unrelated props; only short approach.
            if(Vector3.Distance(transform.position,landing.position)>1.32f)return false;
            bool lifting=Ducati.Fallen;
            if(lifting && !Ducati.BeginRecovery())return false;
            Keys.Pocket();Cash.Pocket();Weapon.Show(false);ClearGroundMotion();velocity=Vector3.zero;vertical=turnRate=0;
            quiet=false;menu.Quiet=false;motion.Crouch=motion.Sneak=motion.Land=motion.Bump=0;
            motion.Air=-1;menu.HandsBusy=true;menu.MovementHint=null;
            ducatiSide=side;ducatiTransferStart=new Pose(transform.position,transform.rotation);
            ducatiExit=landing;ducatiRideState=lifting?DucatiRideState.Lifting:DucatiRideState.Boarding;ducatiPhase=0;
            ducatiFov=view.fieldOfView;ducatiNear=view.nearClipPlane;
            ducatiCamera=default;ducatiLookDelay=0;
            ducatiFollow=Quaternion.LookRotation(Ducati.FlatForward).eulerAngles.y;
            ducatiViewStart=new Pose(view.transform.position,view.transform.rotation);
            ducatiYaw=0;ducatiPitch=13;ducatiBoom=3.45f;ducatiCloseView=false;DucatiFuelProgress=0;DucatiFuelOffer=default;
            body.enabled=false;
            return true;
        }
        bool ReadDucatiExit()=>Probe.Active?Probe.UseHatch:Input.GetKeyDown(KeyCode.E);
        bool DucatiHeld(KeyCode key)=>!Probe.Active&&Input.GetKey(key);
        bool DucatiDown(KeyCode key)=>!Probe.Active&&Input.GetKeyDown(key);
        Ducati848Vehicle.Controls ReadDucatiControl()
        {
            if(Probe.Active)
            {
                var c=DucatiProbeControl;c.Manual=DucatiProbeManual;
                DucatiProbeControl.ShiftUp=DucatiProbeControl.ShiftDown=DucatiProbeControl.Neutral=DucatiProbeControl.Ignition=
                    DucatiProbeControl.SignalLeft=DucatiProbeControl.SignalRight=DucatiProbeControl.Hazards=DucatiProbeControl.HighBeam=false;
                return c;
            }
            bool up=DucatiDown(KeyCode.PageUp),down=DucatiDown(KeyCode.PageDown),neutral=DucatiDown(KeyCode.N);
            bool flying=Ducati.InFlight;
            if(up||down||neutral)ducatiManual=true;
            if(!flying&&DucatiDown(KeyCode.RightShift))ducatiManual=!ducatiManual;
            bool clutch=ducatiManual && !flying && DucatiHeld(KeyCode.LeftShift);
            float pitch=(!clutch && DucatiHeld(KeyCode.LeftShift)?1:0)-
                (DucatiHeld(KeyCode.LeftControl)||DucatiHeld(KeyCode.RightControl)?1:0);
            return new Ducati848Vehicle.Controls
            {
                Throttle=DucatiHeld(KeyCode.W)?1:0,Brake=DucatiHeld(KeyCode.S)?1:0,RearBrake=DucatiHeld(KeyCode.Space)?1:0,
                Steer=(DucatiHeld(KeyCode.D)?1:0)-(DucatiHeld(KeyCode.A)?1:0),
                Manual=ducatiManual,Clutch=clutch,Pitch=pitch,
                ShiftUp=up,ShiftDown=down,Neutral=neutral,Ignition=DucatiDown(KeyCode.F),
                SignalLeft=DucatiDown(KeyCode.Q),SignalRight=DucatiDown(KeyCode.R),Hazards=DucatiDown(KeyCode.X),
                HighBeam=DucatiDown(KeyCode.L),Horn=DucatiHeld(KeyCode.B)
            };
        }
        bool AdvanceDucati(float dt)
        {
            if(!DucatiOccupied||!Ducati)return false;
            if(menu.Paused||menu.Choosing||dt<=0)return true;
            Health.Advance(dt,false);ducatiNotice=Mathf.Max(0,ducatiNotice-dt);
            if(ducatiRideState==DucatiRideState.Lifting)
            {
                ducatiPhase+=dt/1.49f;
                float p=Mathf.Clamp01(ducatiPhase);
                Ducati.RecoverPose(p);
                float approach=Mathf.SmoothStep(0,1,p/.28f);
                float face=approach*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.69f,1,p)));
                var facing=ducatiExit.rotation*Quaternion.Euler(0,-ducatiSide*73*face,0);
                transform.SetPositionAndRotation(Vector3.Lerp(ducatiTransferStart.position,ducatiExit.position,approach),
                    Quaternion.Slerp(ducatiTransferStart.rotation,facing,approach));
                motion.LiftDucati(Ducati,p,ducatiSide,dt);
                if(p>=1)
                {
                    ducatiRideState=DucatiRideState.Boarding;ducatiPhase=0;
                    ducatiTransferStart=ducatiExit;
                    ducatiViewStart=new Pose(view.transform.position,view.transform.rotation);
                }
                return true;
            }
            if(Ducati.Fallen)
            {
                float crash=Ducati.TakeCrash(out Vector3 launch);
                if(crash<=0){AbortDucati();return true;}
                ducatiRideState=DucatiRideState.Outside;if(menu)menu.HandsBusy=false;
                view.fieldOfView=ducatiFov;view.nearClipPlane=ducatiNear;
                motion.DucatiRider(Ducati,1,ducatiSide,ducatiExit.position,dt);
                if(crash>0)
                {
                    Health.VehicleTraumaDose(Mathf.Clamp(crash*.78f,2,38));
                    body.enabled=false;
                    Fall.StartGround(launch+Vector3.up*.35f,Ducati.Body.angularVelocity,null);
                }
                return true;
            }
            if(ducatiRideState==DucatiRideState.Boarding)
            {
                ducatiPhase+=dt/1.05f;float p=Mathf.Clamp01(ducatiPhase);
                if(Ducati.StandDown || p>.36f && Ducati.StandTravel>0)
                    Ducati.SetTransferParkBlend(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.91f,p)));
                var b=Ducati.transform;
                float alignment=Mathf.SmoothStep(0,1,Mathf.Clamp01(p/.34f));
                var aligned=Vector3.Lerp(ducatiTransferStart.position,ducatiExit.position,alignment);
                float settle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.21f,.91f,p));
                transform.SetPositionAndRotation(Vector3.Lerp(aligned,b.position,settle),Quaternion.Slerp(ducatiTransferStart.rotation,b.rotation,Mathf.SmoothStep(0,1,p/.53f)));
                motion.DucatiRider(Ducati,Mathf.SmoothStep(0,1,p),ducatiSide,ducatiExit.position,dt);
                if(p>=1)
                {
                    Ducati.StartRide(actorCast.IsJesse?68.4f:74.5f);
                    ducatiRideState=DucatiRideState.Riding;ducatiManual=false;
                }
                return true;
            }
            if(ducatiRideState==DucatiRideState.Leaving)
            {
                ducatiPhase+=dt/.87f;float p=Mathf.Clamp01(ducatiPhase);
                Ducati.SetTransferParkBlend(Mathf.SmoothStep(0,1,Mathf.InverseLerp(.08f,.82f,p)));
                var b=Ducati.transform;float step=Mathf.SmoothStep(0,1,p);
                transform.SetPositionAndRotation(Vector3.Lerp(b.position,ducatiExit.position,step),Quaternion.Slerp(b.rotation,ducatiExit.rotation,step));
                motion.DucatiRider(Ducati,1-step,ducatiSide,ducatiExit.position,dt);
                if(p>=1)
                {
                    transform.SetPositionAndRotation(ducatiExit.position,ducatiExit.rotation);
                    body.enabled=true;Physics.SyncTransforms();ClearGroundMotion();motion.Drive(0,dt);
                    view.fieldOfView=ducatiFov;view.nearClipPlane=ducatiNear;SetOrbit(transform.eulerAngles.y,10,2.1f);
                    ducatiRideState=DucatiRideState.Outside;if(menu)menu.HandsBusy=false;
                }
                return true;
            }
            var control=ReadDucatiControl();Ducati.SetControl(control);Ducati.ConsumeEdges();
            if(DucatiDown(KeyCode.C)){ducatiCloseView=!ducatiCloseView;HDCamera.GetOrCreate(view).Reset();}
            AdvanceDucatiFuel(dt,control.Throttle>.01f);
            Ducati.RefreshVisual(0); // anchor steering transforms reflect current physics before the IK sample
            transform.SetPositionAndRotation(Ducati.transform.position,Ducati.transform.rotation);
            motion.DucatiRider(Ducati,1,ducatiSide,ducatiExit.position,dt);
            if(ReadDucatiExit())
            {
                if(Ducati.InFlight || Ducati.PlanarSpeed>1.25f){ducatiText="Останови мотоцикл перед выходом";ducatiNotice=2;}
                else if(!FindDucatiFooting(ducatiSide,out ducatiExit)&&!FindDucatiFooting(-ducatiSide,out ducatiExit))
                {ducatiText="Нет места для выхода";ducatiNotice=2;}
                else if(Ducati.StopRide())
                {Ducati.SetTransferParkBlend(0);ducatiRideState=DucatiRideState.Leaving;ducatiPhase=0;}
            }
            return true;
        }
        void AbortDucati()
        {
            if(!DucatiOccupied)return;
            ducatiRideState=DucatiRideState.Outside;if(menu)menu.HandsBusy=false;
            if(Ducati){Ducati.AbortRide();if(FindDucatiFooting(ducatiSide,out Pose p))transform.SetPositionAndRotation(p.position,p.rotation);}
            if(motion!=null)motion.Crouch=0;
            if(body)body.enabled=true;if(view){view.fieldOfView=ducatiFov;view.nearClipPlane=ducatiNear;}
            ClearGroundMotion();
        }
        void AdvanceDucatiFuel(float dt,bool throttle)
        {
            var prior=DucatiFuelOffer;DucatiFuelOffer=default;
            if(Probe.Active||throttle||Mathf.Abs(Ducati.Speed)>.09f||Ducati.Running||Ducati.Cranking){DucatiFuelProgress=0;return;}
            bool pump=FuelStations.NearPump(Ducati.transform.position);
            var offer=Ducati.QuoteFuel(menu.Ledger.For(actorCast.IsJesse),pump);
            DucatiFuelOffer=offer;
            if(offer.Volume<=0||Mathf.Abs((float)(prior.Volume-offer.Volume))>.00001f||prior.Total!=offer.Total||!DucatiHeld(KeyCode.Y))
            {DucatiFuelProgress=0;return;}
            DucatiFuelProgress=Mathf.Min(1,DucatiFuelProgress+dt/3f);
            if(DucatiFuelProgress>=1){DucatiFuelProgress=0;DucatiFuelOffer=default;if(Ducati.PurchaseFuel(menu.Ledger,actorCast.IsJesse,offer)){ducatiText=$"+{offer.Volume:0.00} л     ${offer.Total}";ducatiNotice=2.3f;}}
        }
        internal string DucatiNotice=>ducatiNotice>0?ducatiText:null;
        internal bool DucatiManual=>ducatiManual;
        void ViewDucati(float dt)
        {
            if(!Ducati)return;
            var b=Ducati.transform;float speed=Mathf.Abs(Ducati.Speed);
            if(DucatiProbeRequested && !string.IsNullOrEmpty(DucatiProbeView))
            {
                ducatiCamera=default;
                var f=Ducati.FlatForward;var r=Vector3.Cross(Vector3.up,f);Vector3 focus=b.position+Vector3.up*.92f;
                Vector3 offset=DucatiProbeView switch {"FRONT"=>f*2.7f+r*1.72f+Vector3.up*.62f,"REAR"=>-f*2.55f+r*1.75f+Vector3.up*.62f,"OVERHEAD"=>r*1.8f+Vector3.up*2.6f-f*.35f,"DETAIL"=>r*1.42f+Vector3.up*.39f+f*.23f,_=>-r*3.1f+Vector3.up*.40f};
                view.transform.SetPositionAndRotation(focus+offset,Quaternion.LookRotation(-offset));
                view.fieldOfView=DucatiProbeView=="DETAIL"?44:42;view.nearClipPlane=ducatiNear;return;
            }
            float mx=Probe.Active?0:Input.GetAxisRaw("Mouse X")*2.35f*menu.Sensitivity;
            float my=Probe.Active?0:Input.GetAxisRaw("Mouse Y")*1.93f*menu.Sensitivity;
            ducatiLookDelay=Mathf.Abs(mx)+Mathf.Abs(my)>.01f?1.25f:ducatiLookDelay-dt;
            ducatiYaw=Mathf.DeltaAngle(0,ducatiYaw+mx);
            ducatiPitch=Mathf.Clamp(ducatiPitch-my,-4,49);
            bool rear=DucatiRiding&&!Probe.Active&&Input.GetMouseButton(2);
            if(ducatiCamera.ChangeRear(rear))HDCamera.GetOrCreate(view).Reset();
            if(ducatiLookDelay<0 && speed>.6f)
            {
                float settle=1-Mathf.Exp(-3.2f*dt);
                ducatiYaw=Mathf.LerpAngle(ducatiYaw,0,settle);
                ducatiPitch=Mathf.Lerp(ducatiPitch,13,settle);
            }
            var forward=Ducati.FlatForward;
            var right=Vector3.Cross(Vector3.up,forward);
            float slip=Mathf.Atan2(Vector3.Dot(Ducati.Body.linearVelocity,right),Mathf.Max(.1f,speed))*Mathf.Rad2Deg;
            bool flying=!Ducati.FrontGround&&!Ducati.RearGround;
            ducatiCamera.Step(Ducati.PlanarSpeed,slip,Ducati.Body.angularVelocity.y*speed,flying,
                !DucatiRiding||ducatiLookDelay>0||rear,dt);
            float heading=Quaternion.LookRotation(forward).eulerAngles.y;
            ducatiFollow=ducatiCamera.Follow(ducatiFollow,heading+ducatiCamera.Chase,false,dt);
            float yaw=ducatiFollow+ducatiYaw+ducatiCamera.Yaw+(rear?180:0);
            float pitch=ducatiPitch+ducatiCamera.Pitch;
            var rot=Quaternion.Euler(pitch,yaw,ducatiCamera.Roll);
            var pivot=b.position+Vector3.up*(ducatiCloseView?1.42f:1.13f)+right*ducatiCamera.Side;
            float target=Car.ClearBoom(pivot,rot*Vector3.back,ducatiCloseView?1.38f:3.85f+ducatiCamera.Pullback);
            ducatiBoom=Mathf.Min(target,Mathf.MoveTowards(ducatiBoom,target,dt*4.8f));
            var point=pivot+rot*Vector3.back*ducatiBoom;
            float blend=ducatiRideState is DucatiRideState.Boarding or DucatiRideState.Lifting?
                Mathf.SmoothStep(0,1,ducatiPhase):1;
            if(blend<1)
            {
                var ray=Vector3.Lerp(ducatiViewStart.position,point,blend)-pivot;
                if(ray.sqrMagnitude>.004f)point=pivot+ray.normalized*Car.ClearBoom(pivot,ray.normalized,ray.magnitude);
                rot=Quaternion.Slerp(ducatiViewStart.rotation,rot,blend);
            }
            view.transform.SetPositionAndRotation(point,rot);
            view.fieldOfView=Mathf.Lerp(ducatiFov,ducatiCamera.Fov,blend);
            view.nearClipPlane=ducatiNear;
        }
        internal void DucatiTestRelocate(Vector3 position,Quaternion rotation)
        {
            if(!DucatiProbeRequested)return;
            body.enabled=false;transform.SetPositionAndRotation(position,rotation);body.enabled=true;Physics.SyncTransforms();
            ClearGroundMotion();motion.Drive(0,.01f);
        }
    }
}
