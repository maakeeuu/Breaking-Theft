using System;
using UnityEngine;
using Job = ABQ.PauseMenu.Job;

namespace ABQ
{
    [Serializable]
    internal sealed class StoryState
    {
        public Job phase, resume;
        public bool suspended, sealedOrder, rewardPaid, sentText, parkedTruck, cashOnTable;
        public bool paidBeforeStart;
        public SavedPose truckOrigin;
        public int roadLine;
        public float roadTime;
        public bool manual, hasPrior, hasJobRoute, hasTarget, otherHasTarget;
        public Vector2 prior, jobRoute, target, otherTarget;

        internal bool RequiresWalter=>phase is not (Job.Bill or Job.Done);

        internal bool Valid()
        {
            if((uint)phase>(uint)Job.Secure || (uint)resume>(uint)Job.Secure ||
                suspended && (phase!=Job.Bill || resume is Job.Bill or Job.Done) ||
                roadLine<0 || roadLine>OldFriendDialogue.Road.Length || !float.IsFinite(roadTime) || roadTime<0 ||
                parkedTruck && !truckOrigin.Valid())return false;
            Job active=suspended?resume:phase;
            if(rewardPaid!=(active is Job.Home or Job.Done))return false;
            if(active!=Job.Trailer && sealedOrder!=(active is Job.Load or Job.Secure or Job.Deliver or Job.Carry or Job.Home or Job.Done))
                return false;
            if(phase is Job.Parking or Job.Inspect or Job.CloseTruck && !parkedTruck)return false;
            return float.IsFinite(prior.sqrMagnitude) && float.IsFinite(jobRoute.sqrMagnitude) &&
                float.IsFinite(target.sqrMagnitude) && float.IsFinite(otherTarget.sqrMagnitude);
        }
    }

    public sealed partial class PauseMenu
    {
        internal bool StoryCanSave=>!FilmPlaying && !BloodFilm && !storyTable;
        internal string SaveObjective
        {
            get
            {
                if(bloodPhase==BloodPhase.Done)return "Глава 03 пройдена";
                if(BloodActive)return bloodPhase switch
                {
                    BloodPhase.NeedBat=>"Кровный товар · спортивный магазин",
                    BloodPhase.Checkout=>"Кровный товар · касса",
                    BloodPhase.NeedModify=>"Кровный товар · верстак Джесси",
                    BloodPhase.Yard=>"Кровный товар · свалка",
                    BloodPhase.Observe=>"Кровный товар · наблюдение",
                    BloodPhase.Dropped=>"Кровный товар · забрать коробку",
                    BloodPhase.InTrunk or BloodPhase.ReturnHome=>"Кровный товар · домой",
                    _=>"Кровный товар"
                };
                var school=SchoolObjectiveOrNull();
                if(school!=null)return school;
                return job switch
                {
                    Job.Bill=>suspended?"Задание отложено":"Свободная игра",
                    Job.Dial=>"Звонок Джесси",
                    Job.Parking=>"Встреча у мойки",
                    Job.Inspect=>"Кейс в El Camino",
                    Job.CloseTruck=>"Задний борт El Camino",
                    Job.Trailer=>sealedOrder?"Кейс в автодоме":"Автодом Джесси",
                    Job.Load=>"Погрузка в Mesa",
                    Job.Secure=>"Кейс в багажнике",
                    Job.Deliver=>"Доставка заказа",
                    Job.Carry=>"Передача заказа",
                    Job.Home=>"Возвращение домой",
                    _=>"Глава 01 пройдена"
                };
            }
        }

        internal StoryState CaptureStory()
        {
            var other=heroWaypoints[cast.IsJesse?0:1];
            return new StoryState
            {
                phase=job, resume=checkpoint, suspended=suspended, sealedOrder=sealedOrder,
                rewardPaid=rewardPaid, sentText=sentText, parkedTruck=parkedTruck,
                paidBeforeStart=paidBeforeStart,
                cashOnTable=props?.CashVisible==true, roadLine=roadLine, roadTime=roadTime,
                truckOrigin=new SavedPose{position=parkedAt.position,rotation=parkedAt.rotation},
                manual=manualRoute, hasPrior=priorRoute.HasValue, prior=priorRoute.GetValueOrDefault(),
                hasJobRoute=jobRoute.HasValue, jobRoute=jobRoute.GetValueOrDefault(),
                hasTarget=navigationHasTarget || navigationNoPath, target=navigationRawTarget,
                otherHasTarget=other.active, otherTarget=other.target
            };
        }

        internal void RestoreStory(StoryState data)
        {
            job=data.phase;
            checkpoint=data.resume;
            suspended=data.suspended;
            sealedOrder=data.sealedOrder;
            rewardPaid=data.rewardPaid;
            paidBeforeStart=data.paidBeforeStart;
            sentText=data.sentText;
            parkedTruck=data.parkedTruck;
            parkedAt=new Pose(data.truckOrigin.position,data.truckOrigin.rotation);
            roadLine=data.roadLine;
            roadTime=data.roadTime;
            bannerTime=sceneReturn=leaveTime=awayTime=0;
            Phone.AwaitJesseCall=job==Job.Dial;
            if(props!=null)
            {
                if(HasCase)FreeHands();
                PlaceStoryObjects();
                props.ShowCash(data.cashOnTable);
            }
            manualRoute=data.manual;
            priorRoute=data.hasPrior?data.prior:null;
            jobRoute=data.hasJobRoute?data.jobRoute:null;
            heroWaypoints[cast.IsJesse?0:1]=(data.otherHasTarget,data.otherTarget);
            ClearMapNavigation();
            if(data.hasTarget)
            {
                var p=MapPlayerPosition;
                SetNavigationDestination(new Vector2(p.x,p.z),data.target);
            }
        }
    }
}
