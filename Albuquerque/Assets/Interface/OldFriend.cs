using UnityEngine;
using Shot = ABQ.OldFriendFilm.Shot;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        enum Job { Bill, Dial, Parking, Inspect, Trailer, Load, Deliver, Carry, Home, Done }
        const string JobTitle = "Старый знакомый";
        static readonly Vector3 Stall = CityBuildings.CarWashCentre + new Vector3(-2.04f,0,-10.65f);
        static readonly Vector3 Doorstep = new(-1394f,-.015f,-1765f);
        static readonly Vector3 Pallet = CityBuildings.SaulOfficeCentre + new Vector3(11.25f,.08f,-7.15f);
        static readonly Vector3 ParkingSpace = Stall + new Vector3(-6,0,-3);
        static readonly Vector3 TrailerSpace = Doorstep + new Vector3(-1,0,-8);
        static readonly Vector3 DeliverySpace = Pallet + new Vector3(0,0,-6.8f);
        static readonly Vector3 OutsideHome = new(0,0,-18);
        OldFriendProps props;
        OldFriendFilm film;
        OldFriendTrailer trailer;
        Job job, checkpoint;
        Shot? scene;
        int line, releaseFrame=-1, roadLine;
        float filmTime, lineTime, roadTime, sceneOut, sceneReturn, bannerTime, leaveTime, awayTime;
        bool sentText, parkedTruck, rewardPaid, suspended, sealedOrder, storyTable;
        Pose parkedAt;
        string interruption;
        Vector2? priorRoute, jobRoute;
        bool manualRoute;
        static readonly bool StoryTest = Probe.Active &&
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-abqOldFriend")>=0;
        bool OnJob => (job!=Job.Bill && job!=Job.Done) || scene.HasValue;
        internal bool HasCase => job is Job.Carry or Job.Load && !scene.HasValue;
        internal bool FilmPlaying => scene.HasValue;
        internal bool FilmReleased => releaseFrame==Time.frameCount;
        bool StoryVisible => props!=null && !cast.IsJesse && (OnJob || bannerTime>0 || job==Job.Bill && Near(props.BillStand,12));
        bool Standing => !car.Occupied && !walker.WorldTraversalActive && !walker.WorldSeatActive &&
            !walker.Jumping && !walker.Pool.Wet && !walker.Fall.Active && !walker.Fuel.Active &&
            !UsingHatch && !HandsBusy && !Cash.Busy && !Keys.Busy && !gun.Reloading && !gun.Aiming;
        bool Ready => Standing && walker.CanSwitchHero &&
            (Phone.Comms.State==Mobile.Line.Idle || HasCase && Phone.Comms.State==Mobile.Line.Ringing);
        Car Mesa => walker.MesaCar;
        Car Camino => walker.JesseCar;
        Vector3 Trunk => Mesa.Root.TransformPoint(new Vector3(0,0,-2.84f));
        Vector3 Tailgate => Camino.Root.TransformPoint(new Vector3(-.23f,0,-3.14f));
        Vector3 Greeting => Camino.Root.TransformPoint(new Vector3(-1.35f,0,-2.9f));
        Vector3 Delivery => Pallet + new Vector3(-.90f,0,-.6f);
        static bool Within(Vector3 a,Vector3 b,float radius) =>
            Mathf.Abs(a.y-b.y)<1.2f && (a-b).sqrMagnitude<radius*radius;
        bool Near(Vector3 point,float radius) => Within(player.position,point,radius);
        bool Parked(Vector3 point) => !Mesa.Occupied && Mesa.CanService && Within(Mesa.Position,point,29);
        bool NeedKeys => !Keys.Owned && !Keys.InIgnition;
        bool AtWork => job==Job.Trailer && Near(Doorstep,2.1f) && Parked(TrailerSpace);

        void StartStory()
        {
            if(Probe.Active && !StoryTest)return;
            props=new OldFriendProps(walker);
            film=new OldFriendFilm(walker);
        }

        void DisposeStory()
        {
            film?.Dispose();
            props?.Dispose();
            trailer?.Dispose();
        }

        void ParkCamino()
        {
            if(!parkedTruck)
            {
                parkedAt=new Pose(Camino.Position,Camino.Root.rotation);
                parkedTruck=true;
            }
            Vector3 p=Stall;
            p.y=Street.Height(p);
            Camino.Root.SetPositionAndRotation(p,Quaternion.identity);
            props.OnTruck(Camino);
            film.ShowPartner(p+new Vector3(1.38f,0,-2.28f),Greeting);
        }

        void ReturnCamino()
        {
            if(!parkedTruck)return;
            Camino.Root.SetPositionAndRotation(parkedAt.position,parkedAt.rotation);
            parkedTruck=false;
        }

        // A custom waypoint set during a drive belongs to the player. Never overwrite it.
        void RouteTo(Vector3? point)
        {
            if(manualRoute)return;
            if(jobRoute.HasValue && (navigationHasTarget || navigationNoPath) && navigationRawTarget!=jobRoute.Value)
            {
                manualRoute=true;
                return;
            }
            if(jobRoute.HasValue)ClearMapNavigation();
            else if(navigationHasTarget || navigationNoPath)priorRoute=navigationRawTarget;
            Vector3 p=car.Occupied ? car.Position : player.position;
            jobRoute=point.HasValue ? new Vector2(point.Value.x,point.Value.z) : null;
            Vector2? next=jobRoute ?? priorRoute;
            if(next.HasValue)SetNavigationDestination(new Vector2(p.x,p.z),next.Value);
            if(!jobRoute.HasValue)priorRoute=null;
        }

        void SetJob(Job next)
        {
            job=next;
            leaveTime=awayTime=0;
            switch(next)
            {
                case Job.Dial: Phone.AwaitJesseCall=true; break;
                case Job.Parking:
                    ParkCamino();
                    RouteTo(ParkingSpace);
                    break;
                case Job.Trailer:
                    props.HideBox();
                    film.RideAlong();
                    trailer??=new OldFriendTrailer(Doorstep);
                    RouteTo(TrailerSpace);
                    break;
                case Job.Load:
                    props.Carry(player);
                    break;
                case Job.Deliver:
                    ReturnCamino();
                    props.OnMesa(Mesa);
                    props.ShowDrop(Pallet);
                    film.RideAlong();
                    RouteTo(DeliverySpace);
                    break;
                case Job.Carry:
                    props.Carry(player);
                    film.ShowPartner(Pallet+new Vector3(1.04f,0,-.45f),Delivery);
                    break;
                case Job.Home:
                    props.HideBox();
                    film.HidePartner();
                    RouteTo(OutsideHome);
                    break;
                case Job.Done:
                    props.HideDrop();
                    RouteTo(null);
                    bannerTime=6.2f;
                    Phone.JesseMessage("Есть ещё один заказ. Намного больше.");
                    break;
            }
        }

        void FreeHands()
        {
            Wheel.FreeHand();
            Keys.Pocket();
            Cash.Pocket();
            gun.Show(false);
        }

        void BeginScene(Shot shot,Vector3 focus,Vector3? mark=null,float heading=0)
        {
            if(Phone.Comms.State==Mobile.Line.Ringing)Phone.Comms.HangUp(true);
            FreeHands();
            if(mark.HasValue)walker.StageActor(mark.Value,heading);
            scene=shot;
            filmTime=0;
            line=0;
            lineTime=-.58f;
            sceneOut=0;
            film.Begin(shot,focus);
        }

        void EndScene()
        {
            Shot shot=scene.Value;
            film.End();
            scene=null;
            releaseFrame=Time.frameCount;
            sceneReturn=.28f;
            switch(shot)
            {
                case Shot.Bill:
                    SetJob(Job.Dial);
                    bannerTime=3.8f;
                    break;
                case Shot.Call:
                    Phone.EndJesseCall();
                    SetJob(Job.Parking);
                    break;
                case Shot.Meet: SetJob(Job.Inspect); break;
                case Shot.Inspect: SetJob(Job.Trailer); break;
                case Shot.Deal:
                    if(!rewardPaid)rewardPaid=Ledger.AddCash(false,600,JobTitle);
                    if(rewardPaid)SetJob(Job.Home);
                    else
                    {
                        SetJob(Job.Carry);
                        StoryNotice("В бумажнике нет места для выплаты");
                    }
                    break;
                case Shot.Home: SetJob(Job.Done); break;
            }
        }

        bool AdvanceScene(float dt,bool skip)
        {
            if(!scene.HasValue)return false;
            if(!Probe.Active && Hit(KeyCode.Escape)){SetPaused(true);return true;}
            Clock.Advance(dt);
            if(scene==Shot.Call)Phone.Advance(dt);
            filmTime+=dt;
            var lines=OldFriendDialogue.For(scene.Value);
            if(sceneOut>0)
            {
                sceneOut+=dt;
                if(sceneOut>=.32f)EndScene();
                return true;
            }
            lineTime+=dt;
            if(skip && filmTime>.45f)sceneOut=.001f;
            else if(lineTime>=lines[line].Duration)
            {
                if(line+1<lines.Length){line++;lineTime=-.12f;}
                else sceneOut=.001f;
            }
            return true;
        }

        internal bool StoryView()
        {
            if(film==null)return false;
            if(!scene.HasValue)
            {
                if(!Paused && OnJob)film.Idle(Time.deltaTime);
                return false;
            }
            if(!Paused)film.Frame(filmTime,line,OldFriendDialogue.For(scene.Value)[line].Jesse,Time.deltaTime);
            return true;
        }

        void StoryNotice(string text)
        {
            tableNotice=text;
            noticeUntil=Time.unscaledTime+2.6f;
        }

        void SuspendStory(string reason)
        {
            checkpoint=job switch { Job.Inspect=>Job.Parking, Job.Carry=>Job.Deliver, _=>job };
            interruption=reason;
            suspended=true;
            Phone.EndJesseCall();
            if(reason!=null)Phone.JesseMessage("Сегодня сорвалось. Наберите, когда будете готовы.");
            film.End();
            scene=null;
            film.HidePartner();
            props.HideBox();
            props.HideDrop();
            ReturnCamino();
            RouteTo(null);
            job=Job.Bill;
            bannerTime=4.5f;
            leaveTime=awayTime=0;
        }

        void ResumeStory()
        {
            suspended=manualRoute=false;
            interruption=null;
            bannerTime=0;
            // The sealed order survives a retry. Retrieve it at the trailer, not at home.
            if(checkpoint==Job.Load)
            {
                SetJob(Job.Trailer);
                sealedOrder=true;
            }
            else SetJob(checkpoint);
        }

        bool StoryAction()
        {
            if(!Ready)return false;
            switch(job)
            {
                case Job.Bill when Near(props.BillStand,1.42f):
                    if(!suspended || checkpoint is Job.Parking or Job.Dial)
                    {
                        if(!Camino.CanService){StoryNotice("Дождитесь остановки El Camino");return true;}
                        if(Camino.Condition<=0){StoryNotice("Почините El Camino за Джесси  ·  F1");return true;}
                    }
                    if(checkpoint!=Job.Home && Keys.WithOtherHero)
                    {StoryNotice("Сначала оставьте ключи от Mesa за Джесси");return true;}
                    if(suspended && checkpoint==Job.Deliver && Mesa.Condition<=0)
                    {StoryNotice("Сначала почините Mesa  ·  F1");return true;}
                    if(suspended)ResumeStory();
                    else BeginScene(Shot.Bill,props.Bill,props.BillStand);
                    break;
                case Job.Parking when Parked(ParkingSpace) && Near(Greeting,2.5f):
                    BeginScene(Shot.Meet,props.Box,Greeting,77);
                    break;
                case Job.Inspect when Near(Tailgate,1.55f):
                    BeginScene(Shot.Inspect,props.Box,Tailgate,29);
                    break;
                case Job.Trailer when AtWork:
                    FreeHands();
                    if(sealedOrder)SetJob(Job.Load);
                    else storyTable=TryBeginBatch();
                    break;
                case Job.Load when Near(Trunk,1.85f):
                    SetJob(Job.Deliver);
                    break;
                case Job.Deliver when Parked(DeliverySpace) && Near(Trunk,1.85f):
                    FreeHands();
                    SetJob(Job.Carry);
                    break;
                case Job.Carry when Near(Delivery,1.7f):
                    props.PutDown(Pallet+Vector3.up*.78f,Quaternion.identity);
                    BeginScene(Shot.Deal,props.Box,Delivery,86);
                    break;
                case Job.Home when Near(props.BillStand,1.42f):
                    props.ShowCash(true);
                    BeginScene(Shot.Home,props.Bill,props.BillStand);
                    break;
                default: return false;
            }
            return true;
        }

        void FinishStoryTable()
        {
            if(storyTable && sealedOrder && job==Job.Trailer)SetJob(Job.Load);
            storyTable=false;
        }

        bool AdvanceStory(float dt,bool action,bool abandon)
        {
            if(props==null || cast.IsJesse || Paused || Choosing || WalletOpen || SleepBusy)return false;
            bannerTime=Mathf.Max(0,bannerTime-dt);
            sceneReturn=Mathf.Max(0,sceneReturn-dt);
            if(job==Job.Done)
            {
                if(bannerTime<=0 && !Near(props.BillStand,8))props.ShowCash(false);
                return false;
            }
            if(parkedTruck && job==Job.Trailer && !Near(Stall,95))ReturnCamino();
            if(job==Job.Dial)
            {
                Phone.AwaitJesseCall=Standing && CanUsePhone;
                if(Phone.JesseCallConnected)
                {
                    BeginScene(Shot.Call,player.position+Vector3.up*1.35f);
                    return true;
                }
                if(action && Phone.AwaitJesseCall && Phone.Comms.State==Mobile.Line.Idle)
                {
                    Phone.DialJesse();
                    return true;
                }
            }
            if(OnJob)
            {
                leaveTime=abandon && !Phone.Visible && !walker.Fuel.Active?leaveTime+dt:0;
                if(leaveTime>=1.5f)
                {
                    SuspendStory(null);
                    return true;
                }
                if(job is Job.Parking or Job.Inspect && (!Within(Camino.Position,Stall,5) || Camino.Condition<=0))
                {
                    SuspendStory("El Camino недоступна");
                    return true;
                }
                if(job==Job.Deliver && Mesa.Condition<=0)
                {
                    SuspendStory("Груз повреждён. Почините Mesa в мастерской");
                    return true;
                }
                // No clock deadline. Only walking away from an active encounter counts.
                bool away=job switch
                {
                    Job.Inspect=>!Near(Stall,80),
                    Job.Load=>!Near(Trunk,60),
                    Job.Carry=>!Near(Delivery,60),
                    _=>false
                };
                awayTime=away?awayTime+dt:0;
                if(awayTime>=20)
                {
                    SuspendStory("Вы покинули место встречи");
                    return true;
                }
                if(job==Job.Parking && Mesa.Seated && !sentText && Mathf.Abs(Mesa.Speed)>3)
                {
                    sentText=true;
                    Phone.JesseMessage("И не приезжайте на школьной машине. Я серьёзно.");
                }
                if(job==Job.Deliver && Mesa.Seated && !Phone.Visible &&
                    roadLine<OldFriendDialogue.Road.Length && (roadTime>0 || Mathf.Abs(Mesa.Speed)>3))
                {
                    roadTime+=dt;
                    if(roadTime>OldFriendDialogue.Road[roadLine].Duration+.25f)
                    {
                        roadLine++;
                        roadTime=0;
                    }
                }
            }
            return action && StoryAction();
        }
    }

    public sealed partial class Walk
    {
        internal void StageActor(Vector3 mark,float heading)
        {
            // Use the physical floor, including the shop apron and kitchen floor.
            if(Physics.Raycast(mark+Vector3.up*.42f,Vector3.down,out var hit,.9f,World,QueryTriggerInteraction.Ignore)
                && hit.normal.y>.84f)mark.y=hit.point.y;
            mark.y+=.018f;
            ClearGroundMotion();
            body.enabled=false;
            transform.SetPositionAndRotation(mark,Quaternion.Euler(0,heading,0));
            body.enabled=true;
            motion.ResetLocomotion();
            motion.Air=-1;
            quiet=menu.Quiet=false;
            motion.Sneak=motion.Crouch=motion.Bump=motion.Land=0;
            menu.MovementHint=menu.HatchHint=null;
            SetOrbit(heading,10,1.86f);
        }
    }
}
