using System.Collections;
using System.IO;
using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        internal void ClothingFixture()
        {
            if(!Probe.Active)return;
            sealedOrder=rewardPaid=true;
            SetJob(Job.Done);bannerTime=0;
            schoolPhase=SchoolPhase.Completed;schoolPayReceived=true;
            RestoreBlood(new BloodCargoState{phase=BloodPhase.Done});
        }
    }

    public sealed partial class Probe
    {
        IEnumerator WardrobeRoute()
        {
            var menu=walker.menu;
            var actor=GetComponent<Cast>();
            var body=GetComponent<CharacterController>();
            var ledger=menu.Ledger;
            var cam=walker.view;
            var book=new SaveBook(Path.Combine(folder,"closets"));
            var stores=walker.MesaCar.World.Clothes;
            menu.Clock.SkipTo(menu.Clock.Now.Date.AddDays(1).AddHours(13));
            ledger.Advance();menu.Phone.Comms.SleepThrough();
            yield return Hold(Vector2.zero,.47f);
            menu.ClothingFixture();
            yield return Hold(Vector2.zero,.17f);
            IEnumerator Key(KeyCode key)
            {
                menu.TestPhoneKey=key;
                yield return null;
                yield return null;
            }
            IEnumerator Show(string key)
            {
                yield return Snap(key);
                if(lastUiReadbackMissing)yield return CaptureActualCamera(key);
            }
            IEnumerator Stand(Vector3 at,float yaw)
            {
                walker.StageActor(at,yaw);
                Physics.SyncTransforms();
                yield return Hold(Vector2.zero,.52f);
                Debug.Log($"ABQ FIT mark {at:F3} result {transform.position:F3} grounded={body.isGrounded} kind={walker.Interior.At(transform.position)} safe={walker.MayOpenAppearanceMenu} spot={walker.LocateFitting(out _)} save={menu.SaveBlockedReason}");
            }
            int[] suits=new int[2];
            for(int i=0;i<2;i++)
            {
                bool j=i==1;
                string prefix=j?"South":"North";
                if(j)
                {
                    Check(actor.SwitchTo(true),"clothing hero change");
                    yield return Hold(Vector2.zero,.53f);
                }
                Check(actor.IsJesse==j && actor.ClosetNow.wearing==0,"separate wardrobe "+prefix);
                var room=stores.Marker(i,"Bay"+i);
                yield return Stand(room-Vector3.forward*1.41f,0);
                var pos=transform.position;
                float fov=cam.fieldOfView;
                yield return Show(prefix+"Hint");
                int cash=ledger.For(j).Cash;
                yield return Key(KeyCode.F);
                Check(menu.FittingOpen && !menu.CanCaptureGame,"open fitting, pause save "+prefix);
                if(!menu.FittingOpen)continue;
                yield return Show(prefix+"Default");
                yield return Key(KeyCode.D);
                yield return Key(KeyCode.Escape);
                Check(!menu.FittingOpen && actor.ClosetNow.wearing==0 && ledger.For(j).Cash==cash &&
                    (transform.position-pos).sqrMagnitude<.015f && Mathf.Abs(fov-cam.fieldOfView)<.15f,"unpaid preview rollback");
                yield return Hold(Vector2.zero,.25f);
                yield return Key(KeyCode.F);
                if(!menu.FittingOpen){Check(false,"reopen fitting");continue;}
                yield return Key(KeyCode.D);yield return Key(KeyCode.D);
                yield return Key(KeyCode.S);yield return Key(KeyCode.D);
                yield return Key(KeyCode.S);yield return Key(KeyCode.D);
                yield return Key(KeyCode.S);yield return Key(KeyCode.D);
                yield return Key(KeyCode.S);yield return Key(KeyCode.D);
                int price=actor.ClosetNow.Quote(j,menu.FittingChoice);
                Check(price==(j?80:96),"outfit sum "+price);
                if(i==0)
                {
                    yield return Key(KeyCode.Return);
                    Check(!menu.FittingPending && ledger.For(j).Cash==cash && actor.ClosetNow.wearing==0,"insufficient funds");
                    yield return Show("NotEnough");
                    ledger.AddCash(j,110,"QA");cash+=110;
                }
                yield return Show(prefix+"Layer");
                yield return Key(KeyCode.Return);
                Check(menu.FittingPending && cash==ledger.For(j).Cash,"quote before payment");
                yield return Show(prefix+"Quote");
                yield return Key(KeyCode.Escape);
                Check(menu.FittingOpen && !menu.FittingPending && cash==ledger.For(j).Cash,"cancel quote");
                yield return Key(KeyCode.Return);yield return Key(KeyCode.Return);
                suits[i]=menu.FittingChoice;
                Check(actor.ClosetNow.wearing==suits[i] && suits[i]==0x11112 && ledger.For(j).Cash==cash-price,"pay once "+prefix);
                yield return Key(KeyCode.Return);
                Check(ledger.For(j).Cash==cash-price && actor.ClosetNow.Valid(j),"owned outfit costs zero");
                yield return Key(KeyCode.R);yield return Key(KeyCode.R);
                Check(actor.ClosetNow.sets[0]==suits[i],"saved outfit "+prefix);
                yield return Show(prefix+"Set");
                yield return Key(KeyCode.W);yield return Key(KeyCode.D);
                yield return Key(KeyCode.W);
                yield return Key(KeyCode.Z);
                yield return Hold(Vector2.zero,.48f);
                yield return Show(prefix+"Cap1");
                yield return Key(KeyCode.S);
                yield return Hold(Vector2.zero,.48f);
                yield return Show(prefix+"Detail");
                yield return Key(KeyCode.W);
                yield return Hold(Vector2.zero,.42f);
                walker.PoseFitting(0,Wardrobe.Hats,82);
                yield return Hold(Vector2.zero,.19f);
                yield return Show(prefix+"Profile");
                walker.PoseFitting(0,Wardrobe.Hats,-82);
                for(int cap=2;cap<=5;cap++)
                {
                    yield return Key(KeyCode.D);
                    yield return Show(prefix+"Cap"+cap);
                }
                yield return Key(KeyCode.W);
                yield return Hold(Vector2.zero,.43f);
                yield return Show(prefix+"Shoes");
                yield return Key(KeyCode.Escape);
                yield return Hold(Vector2.zero,.28f);
                Check(!menu.FittingOpen && actor.ClosetNow.wearing==suits[i],"revert unpurchased hat");
                yield return Hold(Vector2.up,.27f);
                yield return Show(prefix+"Worn");
                yield return Stand(Walk.ClosetMark(j),j?0:117);
                yield return Key(KeyCode.F);
                Check(menu.FittingOpen,"home fitting "+prefix);
                if(!menu.FittingOpen)continue;
                var axis=transform.right;
                foreach(float side in new[]{-.29f,.29f})foreach(float y in new[]{.17f,.93f,1.81f})
                {
                    var end=transform.position+axis*side+Vector3.up*y;
                    bool obscured=Physics.Linecast(cam.transform.position,end,out var hit,1,QueryTriggerInteraction.Ignore);
                    Check(!obscured,"home sightline "+prefix+" "+(obscured?hit.collider.name:""));
                }
                yield return Show(prefix+"Home");
                yield return Key(KeyCode.D);
                Check(Wardrobe.Item(menu.FittingChoice,0)==0,"home skips unowned shirt");
                yield return Key(KeyCode.Return);yield return Key(KeyCode.R);yield return Key(KeyCode.R);
                yield return Key(KeyCode.Escape);
                Check(actor.ClosetNow.sets[0]==suits[i] && menu.FittingOpen,"overwrite cancelled");
                yield return Key(KeyCode.Return);
                Check(actor.ClosetNow.wearing==suits[i] && ledger.For(j).Cash==cash-price,"home apply without debit");
                yield return Key(KeyCode.Escape);
                yield return Hold(Vector2.zero,.32f);
            }
            Check(menu.CanCaptureGame,"ready to save "+menu.SaveBlockedReason);
            if(menu.CanCaptureGame)
            {
                var state=menu.CaptureGame();
                if(state.Valid())
                {
                    book.Write(0,state);
                    var entry=new SaveBook(Path.Combine(folder,"closets")).entries[0];
                    Check(entry.Available && entry.data.walterCloset.wearing==suits[0] &&
                        entry.data.jesseCloset.wearing==suits[1] && suits[0]!=0 && suits[1]!=0,"independent outfits on disk");
                    state.walterCloset=state.jesseCloset=null;
                    menu.RestoreGame(state);
                    Check(actor.Closet(false).wearing==0 && actor.Closet(true).wearing==0,"pre-wardrobe save loads");
                    menu.RestoreGame(entry.data);
                    yield return Hold(Vector2.zero,.32f);
                    Check(actor.Closet(true).sets[0]==suits[1] && actor.Closet(false).sets[0]==suits[0],"restore sets");
                    yield return Show("AfterLoad");
                }
                else Check(false,"valid game state after fitting");
            }
            Debug.Log($"ABQ FIT complete. Passed = {!failed}; evidence={folder}");
            Application.Quit(failed?1:0);
        }
    }
}
