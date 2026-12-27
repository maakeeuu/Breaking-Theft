using System;
using System.Collections;
using UnityEngine;
using Shot = ABQ.OldFriendFilm.Shot;
using Stage = ABQ.MixingSession.Stage;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        // Only -abqTest -abqOldFriend. Move between locations instead of testing all city roads.
        internal IEnumerator CheckOldFriend(Action<bool,string> check,Func<string,IEnumerator> save)
        {
            if(!StoryTest)yield break;
            IEnumerator Photo(string title)
            {
                yield return save(title);
            }
            IEnumerator At(Vector3 mark,float yaw=0)
            {
                walker.StageActor(mark,yaw);
                for(int i=0;i<4;i++)yield return null;
                check(Near(mark,.58f),"actor can stand at "+mark);
            }
            void MoveCar(Vector3 target)
            {
                target.y=Street.Height(target);
                Mesa.Root.SetPositionAndRotation(target,Quaternion.identity);
                Physics.SyncTransforms();
            }
            IEnumerator Cut(Shot expected,string name)
            {
                check(scene==expected,"entered "+expected);
                if(scene!=expected)yield break;
                float deadline=Time.realtimeSinceStartup+4;
                while(scene.HasValue && lineTime<.26f && Time.realtimeSinceStartup<deadline)yield return null;
                yield return Photo(name);
                if(expected is Shot.Meet or Shot.Deal or Shot.Home)
                {
                    if(expected==Shot.Meet){line=2;lineTime=.55f;yield return Photo(name+"_Jesse");}
                    line=expected==Shot.Meet?4:1;
                    lineTime=.55f;
                    yield return Photo(name+"_Reverse");
                }
                if(scene.HasValue)AdvanceScene(.01f,true);
                deadline=Time.realtimeSinceStartup+5;
                while(scene.HasValue && Time.realtimeSinceStartup<deadline)yield return null;
                check(!scene.HasValue,"exited "+expected);
                yield return null;
            }
            int balance=Ledger.For(false).Cash;
            Vector2 previous=new(75,-1800);
            SetNavigationDestination(Vector2.zero,previous);
            yield return At(props.BillStand);
            yield return Photo("01_BillPrompt");
            check(AdvanceStory(0,true,false),"start at bill");
            yield return Cut(Shot.Bill,"02_Bill");
            if(job!=Job.Dial)yield break;
            check(AdvanceStory(0,true,false),"J dials Jesse");
            float wait=Time.realtimeSinceStartup+6;
            while(!scene.HasValue && Time.realtimeSinceStartup<wait)yield return null;
            yield return Cut(Shot.Call,"03_Call");
            if(job!=Job.Parking)yield break;
            check(navigationHasTarget && navigationRawTarget==jobRoute,"GPS to A1A");
            yield return new WaitForSeconds(.65f);
            yield return At(new Vector3(-.41f,.13f,-1.23f));
            Probe.TakeKeys=true;
            yield return null;
            Probe.TakeKeys=false;
            yield return new WaitForSeconds(1);
            check(Keys.Owned,"Walter takes physical keys");
            MoveCar(ParkingSpace);
            yield return At(Greeting+Vector3.back*.75f,35);
            check(StoryAction(),"greet Jesse on foot");
            yield return Cut(Shot.Meet,"04_Meet");
            yield return At(Tailgate);
            check(StoryAction(),"reach container");
            yield return Cut(Shot.Inspect,"05_Inspect");
            if(job!=Job.Trailer)yield break;
            check(navigationHasTarget && navigationRawTarget==jobRoute,"GPS to trailer");
            MoveCar(TrailerSpace);
            yield return At(Doorstep+Vector3.back*3.5f);
            yield return Photo("06_Trailer");
            check(!StoryAction(),"table blocked outside entrance");
            yield return At(Doorstep);
            check(StoryAction() && storyTable,"open mission table");
            if(batch==null)yield break;
            SetPaused(false);
            check(!sealedOrder && job==Job.Trailer,"cancel is not a seal");
            yield return null;
            check(StoryAction() && storyTable,"return to work");
            if(batch==null)yield break;
            try { PlayOrder(); }
            catch(InvalidOperationException ex) { check(false,ex.Message); }
            check(sealedOrder && batch.Scored,"fresh seal recorded");
            SetPaused(false);
            if(job!=Job.Load)yield break;
            yield return At(Trunk+Vector3.back*.6f);
            yield return Photo("07_Load");
            check(StoryAction() && job==Job.Deliver,"load Mesa");
            check(navigationHasTarget && navigationRawTarget==jobRoute,"GPS to handoff");
            MoveCar(DeliverySpace);
            yield return At(Trunk+Vector3.back*.48f);
            check(StoryAction() && job==Job.Carry,"unload Mesa");
            yield return At(Delivery+Vector3.back*3);
            yield return Photo("08_Carry");
            yield return At(Delivery);
            check(StoryAction(),"handoff");
            yield return Cut(Shot.Deal,"09_Deal");
            check(job==Job.Home && Ledger.For(false).Cash==balance+600,"one cash payment");
            if(job!=Job.Home)yield break;
            SuspendStory(null);
            check(navigationRawTarget==previous,"waypoint restored on suspension");
            yield return At(props.BillStand);
            check(StoryAction() && job==Job.Home,"resume after payment");
            check(StoryAction(),"put down money");
            yield return Cut(Shot.Home,"10_Home");
            yield return new WaitForSeconds(.54f);
            yield return Photo("11_Finale");
            check(navigationRawTarget==previous,"waypoint restored after final scene");
            check(job==Job.Done && !OnJob && !StoryAction() && Ledger.For(false).Cash==balance+600 &&
                !parkedTruck && !HasCase && !Phone.AwaitJesseCall,"free roam, no duplicate reward");
        }

        // Exercise the real session with keyboard inputs, without waiting between ticks.
        void PlayOrder()
        {
            var s=batch;
            int ticks=0;
            void Tick(MixingSession.InputFrame input=default)
            {
                if(++ticks>24000)throw new InvalidOperationException("Old Friend stalled at "+s.Phase);
                if(s.Step(1f/60,input)==MixingSession.Cue.Seal)RecordSealedBatch();
            }
            var press=new MixingSession.InputFrame{Assist=true,AssistPressed=true};
            while(s.Pick!=s.Clean)Tick(new(){Edge=1});
            Tick(press);
            float speed=0;
            while(!s.Scored)
            {
                Tick();
                if(s.Repair || s.Phase==Stage.Zero)
                    Tick(new(){Turn=Mathf.Abs(s.Dial)<.003f?0:s.Dial>0?-1:1});
                else switch(s.Phase)
                {
                    case Stage.Powder:
                    case Stage.Pour:
                        var phase=s.Phase;
                        Tick(); // release the key after changing stages
                        Tick(press);
                        while(s.Fill<1.04f)Tick(new(){Assist=true});
                        while(s.Phase==phase)Tick();
                        break;
                    case Stage.Stir:
                        while(s.Phase==Stage.Stir)
                        {
                            int turn=speed*s.Direction<s.Speed?s.Direction:0;
                            speed=Mathf.MoveTowards(speed,turn*9,(turn==0?6:8)/60f);
                            Tick(new(){Turn=turn});
                        }
                        break;
                    case Stage.SwitchOn:Tick(press);break;
                    case Stage.Warm:if(s.Bubbling)Tick(press);break;
                    case Stage.Crack:
                        if(s.Sheet.Complete)break;
                        Tick(press);
                        for(int i=1;i<35;i++)Tick(new(){Assist=true});
                        for(int i=0;i<19;i++)Tick();
                        break;
                    case Stage.Wrap:Tick();while(!s.Scored)Tick(new(){Assist=true});break;
                }
            }
        }
    }
}
