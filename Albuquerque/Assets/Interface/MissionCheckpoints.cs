using System;
using UnityEngine;
using Shot = ABQ.OldFriendFilm.Shot;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        enum MissionReturn { None, Continue, RestartStory, RestartSchool, Exit, RestartBlood }
        static MissionReturn pendingMission;
        string missionOrigin,missionStep;
        bool checkpointRequested,paidBeforeStart;

        void ClearMissionHistory()
        {
            missionOrigin=missionStep=null;
            checkpointRequested=false;
        }

        bool BeginMissionHistory()
        {
            // The actor is already on foot at a valid trigger. Wait out transient
            // actions (an item in flight, a closing trunk) before committing.
            if(SaveBlockedReason is string reason){StoryNotice(reason);return false;}
            var before=CaptureGame(false);
            if(!before.Valid()){StoryNotice("Дождитесь завершения действия");return false;}
            ClearMissionHistory();
            missionOrigin=JsonUtility.ToJson(before);
            return true;
        }

        void RecordMissionStep()
        {
            // A cutscene, vehicle door or call can still own the actor on the
            // frame the script advances. Keep the previous safe point until done.
            if(!ActiveMissionHero || !BloodActive && (awayTime>0 || leaveTime>0) ||
                !CanCaptureGame || walker.Pool.Wet)return;
            if(job is Job.Parking or Job.Inspect or Job.CloseTruck &&
                (!Within(Camino.Position,Stall,5) || Camino.OnSide || Camino.Condition<=0))return;
            if(job is Job.Secure or Job.Deliver && (Mesa.OnSide || Mesa.Condition<=0))return;
            var step=CaptureGame(false);
            if(!step.Valid())return;
            missionStep=JsonUtility.ToJson(step);
            checkpointRequested=false;
        }

        // Decode only a flat, validated snapshot from this chapter. A broken or
        // absent optional history never makes the parent save unreadable.
        static GameState ReadMissionPoint(string json,bool school,bool start,bool blood=false)
        {
            if(string.IsNullOrEmpty(json))return null;
            try
            {
                var data=JsonUtility.FromJson<GameState>(json);
                if(data==null || data.jesse!=blood || !data.Valid() || data.story.suspended ||
                    !string.IsNullOrEmpty(data.missionOrigin) || !string.IsNullOrEmpty(data.missionStep))return null;
                if(blood)
                {
                    if(school || data.story.phase!=Job.Done || data.school?.phase!=SchoolPhase.Completed ||
                        data.blood==null || data.blood.version!=1)return null;
                    if(start ? data.blood.phase!=BloodPhase.RingPending :
                        data.blood.phase is BloodPhase.Locked or BloodPhase.RingPending or BloodPhase.Done
                            or BloodPhase.FirstCall or BloodPhase.FinalCall)return null;
                }
                else if(school)
                {
                    if(data.story.phase!=Job.Done || data.school==null || data.school.payReceived)return null;
                    if(start?data.school.phase!=SchoolPhase.GoToSchool:
                        data.school.phase is not (SchoolPhase.AtDesk or SchoolPhase.TeachLesson))return null;
                }
                else if(start?data.story.phase!=Job.Bill:!data.story.RequiresWalter)return null;
                return data;
            }
            catch(ArgumentException){return null;}
        }

        void RestoreMissionHistory(GameState data)
        {
            ClearMissionHistory();
            if(pendingMission is MissionReturn.RestartSchool or MissionReturn.RestartStory or MissionReturn.RestartBlood)
            {
                missionOrigin=JsonUtility.ToJson(data);
                return;
            }
            if(!OnJob && !SchoolActive && !BloodActive && !suspended)return;
            bool school=SchoolActive,blood=BloodActive;
            missionOrigin=ReadMissionPoint(data.missionOrigin,school,true,blood)!=null?
                data.missionOrigin:LegacyMissionOrigin(data,school,blood);
            if(ReadMissionPoint(data.missionStep,school,false,blood)!=null)missionStep=data.missionStep;
            else checkpointRequested=!suspended;
        }

        // Pre-checkpoint saves have no "before" image. Keep the player's funds,
        // upgrades and items. Recreate an idle actor at the corresponding start.
        string LegacyMissionOrigin(GameState source,bool school,bool blood=false)
        {
            var data=JsonUtility.FromJson<GameState>(JsonUtility.ToJson(source));
            data.missionOrigin=data.missionStep=null;
            if(data.jesse && !blood)
            {
                data.other=data.active;
                data.hasOther=true;
                data.jesse=false;
                data.cash=data.walterMoney.cash;
                data.bank=data.walterMoney.bank;
            }
            data.coach.inside=data.coach.driving=data.coach.running=false;
            data.mesa.inside=data.mesa.seated=data.mesa.running=false;
            data.camino.inside=data.camino.seated=data.camino.running=false;
            var old=data.story;
            if(blood)
            {
                // There is no pre-call snapshot in legacy saves. Retain the
                // player's garage, wallet and previous hero, and clear only
                // this mission's temporary state and automatic destination.
                data.blood=new BloodCargoState{version=1,phase=BloodPhase.RingPending};
                if(!old.manual)old.hasTarget=old.hasPrior;
                if(!old.manual && old.hasPrior)old.target=old.prior;
                old.hasJobRoute=old.hasPrior=false;
                data.active=new SavedHero(new HeroCheckpoint(VehicleWorldPolicy.JesseRespawn,
                    JesseHouseSite.Facing,VehicleWorldPolicy.JesseRespawnHeading,9,1.86f,false));
                data.objective="Глава 02 пройдена";
                return JsonUtility.ToJson(data);
            }
            if(old.parkedTruck)data.camino.pose=old.truckOrigin;
            if(school)
            {
                data.school=new SchoolState{phase=SchoolPhase.GoToSchool};
            }
            else
            {
                data.story=new StoryState
                {
                    paidBeforeStart=old.rewardPaid || old.paidBeforeStart,
                    hasTarget=old.manual?old.hasTarget:old.hasPrior,
                    target=old.manual?old.target:old.prior,
                    otherHasTarget=old.otherHasTarget,otherTarget=old.otherTarget
                };
                data.school=new SchoolState();
            }
            Vector3 stand=school?schoolProps.Exterior.position:props.BillStand;
            data.active=new SavedHero
            {
                pose=new SavedPose{position=stand+Vector3.up*.018f,rotation=Quaternion.identity},
                pitch=10,range=1.86f
            };
            data.objective="Свободная игра";
            return JsonUtility.ToJson(data);
        }

        void ApplyMissionChoice(int choice)
        {
            bool school=SchoolActive,blood=BloodActive;
            var data=choice==0?ReadMissionPoint(missionStep,school,false,blood):null;
            MissionReturn action;
            if(data!=null)
            {
                data.missionOrigin=missionOrigin;
                data.missionStep=missionStep;
                action=MissionReturn.Continue;
            }
            else
            {
                data=ReadMissionPoint(missionOrigin,school,true,blood);
                if(data==null){FailureLoadError();return;}
                if(choice==2)
                {
                    if(school)data.school.waitForExit=true;
                    if(blood)data.active=walker.BloodHomeCheckpoint();
                    action=MissionReturn.Exit;
                }
                else action=blood?MissionReturn.RestartBlood:school?MissionReturn.RestartSchool:MissionReturn.RestartStory;
            }
            ReloadScene(data,action);
        }

        void FinishMissionTransition()
        {
            var action=pendingMission;
            pendingMission=MissionReturn.None;
            if(action==MissionReturn.None)return;
            if(action==MissionReturn.RestartBlood)BeginBloodCall(false);
            else if(action is MissionReturn.RestartSchool or MissionReturn.RestartStory)
            {
                // Restart the accepted shift even if the actor crossed the
                // entrance at the very last instant of 08:30.
                if(action==MissionReturn.RestartSchool)BeginSchoolShift();
                else BeginScene(Shot.Bill,props.Bill,props.BillStand);
            }
            RequestAutosave();
        }
    }
}
