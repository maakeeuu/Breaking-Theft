using UnityEngine;
using Shot = ABQ.OldFriendFilm.Shot;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        internal enum Job { Bill, Dial, Parking, Inspect, Trailer, Load, Deliver, Carry, Home, Done, CloseTruck, Secure }
        const string JobTitle = "Старый знакомый";
        static readonly Vector3 Stall = CityBuildings.CarWashCentre + new Vector3(-2.04f,0,-10.65f);
        static readonly Vector3 Pallet = CityBuildings.SaulOfficeCentre + new Vector3(11.25f,.08f,-7.15f);
        static readonly Vector3 ParkingSpace = Stall + new Vector3(-6,0,-3);
        static readonly Vector3 DeliverySpace = Pallet + new Vector3(0,0,-6.8f);
        static readonly Vector3 OutsideHome = new(0,0,-18);
        OldFriendProps props;
        OldFriendFilm film;
        Motorhome Rv => walker?.Rv;
        internal bool CabinActive=>Rv?.Inside==true;
        int storyActionFrame=-1;
        internal bool StoryInputUsed=>storyActionFrame==Time.frameCount;
        Job job, checkpoint;
        Shot? scene;
        int line, releaseFrame=-1, roadLine;
        float filmTime, lineTime, roadTime, sceneOut, sceneReturn, bannerTime, leaveTime, awayTime;
        bool sentText, parkedTruck, rewardPaid, suspended, sealedOrder, storyTable;
        Vector3 caseSlot, rvCamp;
        Pose parkedAt;
        string interruption;
        Vector2? priorRoute, jobRoute;
        bool manualRoute;
        internal static readonly bool StoryTest = Probe.Active &&
            System.Array.Exists(System.Environment.GetCommandLineArgs(), a=>a is "-abqOldFriend" or "-abqState" or "-abqCargo" or "-abqTitle" or "-abqSchoolRepair" or "-abqStreetDamage" or "-abqWardrobe");
        bool OnJob => (job!=Job.Bill && job!=Job.Done) || scene.HasValue;
        internal bool HasCase => CarryingRecovery || job is Job.Carry or Job.Load && !scene.HasValue;
        internal bool FilmPlaying => scene.HasValue || BloodFilm;
        internal bool FilmReleased => releaseFrame==Time.frameCount;
        const float ReturnDuration=.28f;

        void ReleaseFilm()
        {
            releaseFrame=Time.frameCount;
            sceneReturn=ReturnDuration;
        }
        bool StoryVisible => props!=null && (showSchoolHours || (BloodActive || BloodBanner) && cast.IsJesse || !cast.IsJesse &&
            (OnJob || SchoolActive || bannerTime>0 || job==Job.Bill && Near(props.BillStand,12)));
        bool Standing => !walker.DucatiOccupied && !car.Occupied && Rv?.Driving!=true && Rv?.MovingThroughDoor!=true &&
            !walker.WorldTraversalActive && !walker.WorldSeatActive &&
            !walker.Jumping && !walker.Pool.Wet && !walker.Fall.Active && !walker.Fuel.Active &&
            !UsingHatch && !HandsBusy && !Cash.Busy && !Keys.Busy && !gun.Reloading && !gun.Aiming;
        bool Ready => Standing && walker.CanSwitchHero &&
            (Phone.Comms.State==Mobile.Line.Idle || HasCase && Phone.Comms.State==Mobile.Line.Ringing);
        Car Mesa => walker.MesaCar;
        Car Camino => walker.JesseCar;
        Vector3 Trunk => Mesa.TrunkStand;
        Vector3 Tailgate => Camino.TrunkStand;
        internal bool StoryTrunkAccess(Car target) =>
            cast.IsJesse && (CarryingRecovery && (target==Camino || target==Mesa) ||
                bloodPhase==BloodPhase.InTrunk && target==RecoveryCar) ||
            target==Camino && job is Job.Inspect or Job.CloseTruck ||
            target==Mesa && job is Job.Load or Job.Secure or Job.Deliver or Job.Carry;
        Vector3 Greeting => Camino.Root.TransformPoint(new Vector3(-1.35f,0,-2.9f));
        Vector3 JesseAtLot => Camino.Root.TransformPoint(new Vector3(1.38f,0,-2.28f));
        Vector3 JesseAtDrop => Pallet+new Vector3(1.04f,0,-.45f);
        Vector3 Delivery => Pallet + new Vector3(-.90f,0,-.6f);
        static bool Within(Vector3 a,Vector3 b,float radius) =>
            Mathf.Abs(a.y-b.y)<1.2f && (a-b).sqrMagnitude<radius*radius;
        bool Near(Vector3 point,float radius) => Within(player.position,point,radius);
        bool Parked(Vector3 point) => !Mesa.Occupied && !Mesa.OnSide && Mesa.CanService && Within(Mesa.Position,point,29);
        bool NeedKeys => !Keys.Owned && !Keys.InIgnition;
        bool CanStartBatch => !cast.IsJesse && !SchoolActive && Rv?.ByTable==true && (!OnJob || job==Job.Trailer && !sealedOrder);
        bool ByCaseSlot
        {
            get
            {
                if(!sealedOrder || !CabinActive || Rv.Driving || Rv.MovingThroughDoor)return false;
                var delta=Rv.Root.InverseTransformPoint(player.position)-caseSlot;
                return delta.x*delta.x+delta.z*delta.z<1.34f*1.34f;
            }
        }

        void StartStory()
        {
            if(Probe.Active && !StoryTest)return;
            rvCamp=Rv.Root.position;
            props=new OldFriendProps(walker);
            film=new OldFriendFilm(walker);
            StartSchool();
            StartBloodCargo();
        }

        void DisposeStory()
        {
            DisposeBloodCargo();
            film?.Dispose();
            props?.Dispose();
            DisposeSchool();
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

        // Loading a save must rebuild the physical scene without paying Walter,
        // parking Jesse's vehicle again or sending a second message.
        void PlaceStoryObjects()
        {
            if(job is Job.Parking or Job.Inspect or Job.CloseTruck)
            {
                props.InCargo(Camino);
                film.ShowPartner(JesseAtLot,Greeting);
            }
            else if(job is Job.Trailer or Job.Load or Job.Secure or Job.Deliver)
            {
                film.RideAlong();
                if(job is Job.Secure or Job.Deliver)props.InCargo(Mesa);
                else if(sealedOrder)
                {
                    props.OnBench(Rv.Coach);
                    caseSlot=Rv.Root.InverseTransformPoint(props.Box);
                    if(job==Job.Load)props.Carry(player);
                }
                else props.HideBox();
            }
            else if(job==Job.Carry)
            {
                props.Carry(player);
                film.ShowPartner(JesseAtDrop,Delivery);
            }
            else
            {
                film.HidePartner();
                if(suspended && checkpoint==Job.Deliver)props.InCargo(Mesa);
                else props.HideBox();
            }
            if(job is Job.Deliver or Job.Carry or Job.Home)props.ShowDrop(Pallet);
            else props.HideDrop();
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
                    RouteTo(Rv.OutsideParking);
                    break;
                case Job.Deliver:
                    ReturnCamino();
                    RouteTo(DeliverySpace);
                    break;
                case Job.Home:
                    RouteTo(OutsideHome);
                    break;
                case Job.Done:
                    ClearMissionHistory();
                    RouteTo(null);
                    bannerTime=6.2f;
                    UnlockSchool();
                    break;
            }
            PlaceStoryObjects();
            checkpointRequested=OnJob;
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
            ReleaseFilm();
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
                case Shot.Inspect: SetJob(Job.CloseTruck); break;
                case Shot.Deal:
                    if(!rewardPaid)rewardPaid=paidBeforeStart || Ledger.AddCash(false,600,JobTitle);
                    if(rewardPaid)SetJob(Job.Home);
                    else
                    {
                        SetJob(Job.Carry);
                        StoryNotice("В бумажнике нет места для выплаты");
                    }
                    break;
                case Shot.Home: SetJob(Job.Done); break;
            }
            if(job is Job.Parking or Job.Home or Job.Done)RequestAutosave();
        }

        bool AdvanceScene(float dt,bool skip,bool pause=false)
        {
            if(!scene.HasValue)return false;
            if(pause){SetPaused(true);return true;}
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
            if(BloodFilm)return BloodView();
            ShopCarryPose();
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
            checkpoint=job switch
            {
                Job.Inspect or Job.CloseTruck=>Job.Parking,
                Job.Load=>Job.Trailer,
                Job.Secure or Job.Carry=>Job.Deliver,
                _=>job
            };
            interruption=reason;
            suspended=true;
            checkpointRequested=false;
            Phone.EndJesseCall();
            if(reason!=null)Phone.JesseMessage("Сегодня сорвалось. Наберите, когда будете готовы.");
            film.End();
            scene=null;
            ReturnCamino();
            RouteTo(null);
            job=Job.Bill;
            PlaceStoryObjects();
            bannerTime=4.5f;
            leaveTime=awayTime=0;
        }

        void ResumeStory()
        {
            suspended=manualRoute=false;
            interruption=null;
            bannerTime=0;
            SetJob(checkpoint);
        }

        bool StoryAction()
        {
            if(!Ready)return false;
            if(CabinActive)
            {
                if(job==Job.Load && ByCaseSlot)
                {
                    SetJob(Job.Trailer);
                }
                else if(job==Job.Trailer && ByCaseSlot){FreeHands();SetJob(Job.Load);}
                else if(CanStartBatch)
                {
                    FreeHands();
                    storyTable=TryBeginBatch() && job==Job.Trailer;
                }
                else return false;
                return true;
            }
            switch(job)
            {
                case Job.Bill when Near(props.BillStand,1.42f):
                    if(!suspended || checkpoint is Job.Parking or Job.Dial)
                    {
                        if(!Camino.CanService){StoryNotice("Дождитесь остановки El Camino");return true;}
                        if(Camino.Condition<=0 || Camino.OnSide){StoryNotice("Почините El Camino за Джесси  ·  F1");return true;}
                    }
                    if(checkpoint!=Job.Home && Keys.WithOtherHero)
                    {StoryNotice("Сначала оставьте ключи от Mesa за Джесси");return true;}
                    if(suspended && checkpoint==Job.Deliver && Mesa.Condition<=0)
                    {StoryNotice("Сначала почините Mesa  ·  F1");return true;}
                    if(suspended)ResumeStory();
                    else if(BeginMissionHistory())BeginScene(Shot.Bill,props.Bill,props.BillStand);
                    break;
                case Job.Inspect when Camino.AtTrunk && Camino.TrunkOpen:
                    BeginScene(Shot.Inspect,props.Box,Tailgate,29);
                    break;
                case Job.Load when Mesa.AtTrunk && Mesa.TrunkOpen:
                    SetJob(Job.Secure);
                    break;
                case Job.Secure when Mesa.AtTrunk && Mesa.TrunkOpen:
                    FreeHands();
                    SetJob(Job.Load);
                    break;
                case Job.Carry when Mesa.AtTrunk && Mesa.TrunkOpen:
                    SetJob(Job.Deliver);
                    break;
                case Job.Deliver when Parked(DeliverySpace) && Mesa.AtTrunk && Mesa.TrunkOpen:
                    FreeHands();
                    SetJob(Job.Carry);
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
            bool finished=storyTable && sealedOrder && job==Job.Trailer;
            storyTable=false;
            if(finished){PlaceStoryObjects();checkpointRequested=true;RequestAutosave();}
        }

        // Dialogue is triggered by walking up to the other person. Do not start it
        // from the opposite side of the truck or while an input menu is open.
        bool ApproachPartner()
        {
            if(CabinActive || !Ready)return false;
            if(job==Job.Parking && Parked(ParkingSpace) && Near(JesseAtLot,2.05f))
            {
                var p=Camino.Root.InverseTransformPoint(player.position);
                if(p.x<.88f && p.z> -2.63f)return false;
                BeginScene(Shot.Meet,props.Box,Greeting,77);
                return true;
            }
            if(job==Job.Carry && Mesa.TrunkClosed && (Near(JesseAtDrop,1.7f) || Near(Delivery,1.7f)))
            {
                props.PutDown(Pallet+Vector3.up*.78f,Quaternion.identity);
                BeginScene(Shot.Deal,props.Box,Delivery,86);
                return true;
            }
            return false;
        }

        bool AdvanceStory(float dt,bool action,bool abandon)
        {
            if(props==null || Paused || Choosing || WalletOpen || SleepBusy)return false;
            if(cast.IsJesse)return false;
            bannerTime=Mathf.Max(0,bannerTime-dt);
            if(action && CabinActive && !OnJob)return StoryAction();
            if(job==Job.Done)
            {
                if(bannerTime<=0 && !Near(props.BillStand,8))props.ShowCash(false);
                return false;
            }
            if(job==Job.Trailer)
            {
                if(parkedTruck && !Near(Stall,95))ReturnCamino();
                if(!CabinActive && !manualRoute && jobRoute.HasValue)
                {
                    var target=Rv.OutsideParking;
                    if((jobRoute.Value-new Vector2(target.x,target.z)).sqrMagnitude>25)RouteTo(target);
                }
            }
            if(job==Job.Dial)
            {
                Phone.AwaitJesseCall=!CabinActive && Standing && CanUsePhone;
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
                leaveTime=abandon && !Phone.Visible && !walker.Fuel.Active && Rv?.MovingThroughDoor!=true?leaveTime+dt:0;
                if(leaveTime>=1.5f)
                {
                    SuspendStory(null);
                    return true;
                }
                if(job is Job.Parking or Job.Inspect or Job.CloseTruck && (!Within(Camino.Position,Stall,5) || Camino.OnSide || Camino.Condition<=0))
                {
                    FailMission("El Camino больше недоступна.");
                    return true;
                }
                if(job is Job.Secure or Job.Deliver && Mesa.Condition<=0)
                {
                    FailMission("Машина с грузом разбита.");
                    return true;
                }
                if(job==Job.CloseTruck && Camino.TrunkClosed)
                {
                    SetJob(Job.Trailer);
                    RequestAutosave();
                }
                if(job==Job.Secure && Mesa.TrunkClosed)
                {
                    SetJob(Job.Deliver);
                    RequestAutosave();
                }
                // No clock deadline. Only walking away from an active encounter counts.
                bool away=job switch
                {
                    Job.Inspect or Job.CloseTruck=>!Near(Stall,80),
                    Job.Secure=>!Near(Trunk,60),
                    Job.Load=>!CabinActive && !Near(Trunk,60) && !Near(Rv.Entrance,60),
                    Job.Carry=>!Near(Delivery,60),
                    _=>false
                };
                awayTime=away?awayTime+dt:0;
                if(awayTime>=20)
                {
                    FailMission(job is Job.Secure or Job.Load?"Вы оставили машину с грузом.":"Вы покинули место встречи.");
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
            if(job is Job.Parking or Job.Carry && ApproachPartner())return true;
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
