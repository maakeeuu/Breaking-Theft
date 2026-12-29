using System;
using UnityEngine;
using Shot = ABQ.OldFriendFilm.Shot;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        enum MissionReturn { None, Continue, RestartStory, RestartSchool, Exit }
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
            if(!OnJob && !SchoolActive || cast.IsJesse || awayTime>0 || leaveTime>0 ||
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
        static GameState ReadMissionPoint(string json,bool school,bool start)
        {
            if(string.IsNullOrEmpty(json))return null;
            try
            {
                var data=JsonUtility.FromJson<GameState>(json);
                if(data==null || data.jesse || !data.Valid() || data.story.suspended ||
                    !string.IsNullOrEmpty(data.missionOrigin) || !string.IsNullOrEmpty(data.missionStep))return null;
                if(school)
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
            if(pendingMission is MissionReturn.RestartSchool or MissionReturn.RestartStory)
            {
                missionOrigin=JsonUtility.ToJson(data);
                return;
            }
            if(!OnJob && !SchoolActive && !suspended)return;
            bool school=SchoolActive;
            missionOrigin=ReadMissionPoint(data.missionOrigin,school,true)!=null?
                data.missionOrigin:LegacyMissionOrigin(data,school);
            if(ReadMissionPoint(data.missionStep,school,false)!=null)missionStep=data.missionStep;
            else checkpointRequested=!suspended;
        }

        // Pre-checkpoint saves have no "before" image. Keep the player's funds,
        // upgrades and items. Recreate an idle actor at the corresponding start.
        string LegacyMissionOrigin(GameState source,bool school)
        {
            var data=JsonUtility.FromJson<GameState>(JsonUtility.ToJson(source));
            data.missionOrigin=data.missionStep=null;
            if(data.jesse)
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
            bool school=SchoolActive;
            var data=choice==0?ReadMissionPoint(missionStep,school,false):null;
            MissionReturn action;
            if(data!=null)
            {
                data.missionOrigin=missionOrigin;
                data.missionStep=missionStep;
                action=MissionReturn.Continue;
            }
            else
            {
                data=ReadMissionPoint(missionOrigin,school,true);
                if(data==null){FailureLoadError();return;}
                if(choice==2)
                {
                    if(school)data.school.waitForExit=true;
                    action=MissionReturn.Exit;
                }
                else action=school?MissionReturn.RestartSchool:MissionReturn.RestartStory;
            }
            ReloadScene(data,action);
        }

        void FinishMissionTransition()
        {
            var action=pendingMission;
            pendingMission=MissionReturn.None;
            if(action==MissionReturn.None)return;
            if(action is MissionReturn.RestartSchool or MissionReturn.RestartStory)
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
