using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // Keep one isolated save folder across scene loads. Evidence goes in
        // a new subdirectory for each stage and never overwrites other probes.
        internal static readonly string TitleDirectory="TitleQA-"+Guid.NewGuid().ToString("N");
        static int titleStage,expectedCash;
        IEnumerator TitleOnly()
        {
            var menu=walker.menu;
            var saves=menu.TitleTestBook;
            if(titleStage>0)
            {
                Check(saves.Latest==SaveBook.Automatic,"manual save latest across scene load "+titleStage);
                if(titleStage==1)
                {
                    Check(!menu.Paused && menu.Ledger.For(false).Cash==expectedCash && walker.view.enabled,
                        "fresh scene restored manual save and camera");
                    if(failed)yield break;
                    menu.SetPaused(true);
                    menu.TitleReturnHome();
                    titleStage=2;
                    yield return new WaitForSecondsRealtime(30);
                    Check(false,"return to title timed out");
                    yield break;
                }
                Check(menu.TitleOnMain,"back on main with existing saves");
                if(failed)yield break;
                yield return Snap("Continue");
                menu.TitlePick(0);
                yield return new WaitForSecondsRealtime(.8f);
                Check(!menu.Paused && walker.view.enabled && menu.Ledger.For(false).Cash==expectedCash,
                    "Continue restores the latest manual save on a new scene");
                yield break;
            }
            Check(menu.TitleOnMain && saves!=null && saves.Latest<0,"fresh title, no existing saves");
            if(failed)yield break;
            yield return new WaitForSecondsRealtime(2.5f);
            yield return Snap("Title");
            yield return new WaitForSecondsRealtime(2f);
            yield return Snap("TitleMotion");
            if(!failed)CheckTitleMotion();

            menu.TitlePick(4);
            yield return new WaitForSecondsRealtime(.35f);
            Check(menu.ConfirmingExit,"exit opens confirmation");
            yield return Snap("TitleExit");
            menu.Back();
            Check(menu.TitleOnMain && !menu.ConfirmingExit,"cancel exit");
            menu.TitlePick(3);
            yield return new WaitForSecondsRealtime(.35f);
            Check(menu.TitleSettings,"settings from title");
            yield return Snap("TitleSettings");
            menu.TitleClosePage();
            Check(menu.TitleOnMain,"back to title");
            if(failed)yield break;

            menu.TitlePick(1);
            yield return new WaitForSecondsRealtime(1f);
            Check(!menu.Paused && saves.Latest==0,"new game writes first automatic slot");
            if(failed)yield break;
            long first=saves.entries[0].stamp;
            for(int i=1;i<=2;i++)
            {
                menu.TitleRequestSave();
                yield return new WaitForSecondsRealtime(1f);
                Check(saves.Latest==i%2,"automatic rotation "+i);
            }
            saves.Refresh();
            Check(saves.Latest==0 && saves.entries[0].stamp>saves.entries[1].stamp &&
                saves.entries[1].stamp>first,"oldest automatic slot replaced on disk");

            Check(menu.Ledger.AddCash(false,18,"Title QA"),"distinct manual balance");
            expectedCash=menu.Ledger.For(false).Cash;
            menu.SetPaused(true);
            menu.Page(3);
            menu.TitleOpenSlots(true);
            yield return new WaitForSecondsRealtime(.35f);
            yield return Snap("TitleWrite");
            menu.TitlePickSlot(SaveBook.Automatic);
            saves.Refresh();
            Check(menu.TitleInPause && saves.Latest==SaveBook.Automatic,"manual save returns to pause");
            if(failed)yield break;
            menu.TitleOpenSlots(false);
            yield return new WaitForSecondsRealtime(.35f);
            yield return Snap("TitleRead");
            menu.TitlePickSlot(SaveBook.Automatic);
            Check(menu.ConfirmingExit,"load requests confirmation");
            menu.Back();
            Check(menu.TitleReading && !menu.ConfirmingExit,"cancel load preserves slot list");
            if(failed)yield break;
            menu.TitlePickSlot(SaveBook.Automatic);
            titleStage=1;
            menu.TitleYes();
            yield return new WaitForSecondsRealtime(30);
            Check(false,"load from pause timed out");
        }

        void CheckTitleMotion()
        {
            // Sample the right half of settled frames and ignore single-level film grain.
            Texture2D a=new(2,2),b=new(2,2);
            try
            {
                string ext=AuditLogicOnly && !File.Exists(Path.Combine(folder,"Title.png"))?".title-backdrop.png":".png";
                bool loaded=a.LoadImage(File.ReadAllBytes(Path.Combine(folder,"Title"+ext))) &&
                    b.LoadImage(File.ReadAllBytes(Path.Combine(folder,"TitleMotion"+ext)));
                int changed=0;
                if(loaded && a.width==b.width && a.height==b.height)
                    for(int y=1;y<54;y++)
                        for(int x=48;x<96;x++)
                        {
                            int px=x*a.width/96,py=y*a.height/54;
                            if(Mathf.Abs(a.GetPixel(px,py).grayscale-b.GetPixel(px,py).grayscale)>.02f)changed++;
                        }
                Check(changed>25,"title motion in paused time, changed samples="+changed);
            }
            catch(IOException e){Check(false,"reading title frames: "+e.Message);}
            finally { Destroy(a); Destroy(b); }
        }
    }

    public sealed partial class PauseMenu
    {
        internal RenderTexture AuditTitleBackdrop
        {
            get
            {
                if(!Probe.AuditLogicOnly || front==Front.Hidden || front==Front.Loading)return null;
                PrepareTitle();
                if(!smoke)return null;
                if(!backdrop || backdrop.width!=Screen.width || backdrop.height!=Screen.height)
                {
                    DropBackdrop();
                    backdrop=new RenderTexture(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32)
                    {name="Title smoke",wrapMode=TextureWrapMode.Clamp};
                }
                // Same live time, drift, noise and shader as DrawFilm; this is
                // deliberately labelled backdrop-only (no menu or logo).
                smoke.SetVector("_Flow",new Vector4(drift.x,drift.y,smokeTime,sw/sh));
                var last=RenderTexture.active;
                Graphics.Blit(noiseField,backdrop,smoke);
                RenderTexture.active=last;
                return backdrop;
            }
        }
        internal SaveBook TitleTestBook=>book;
        internal bool TitleOnMain=>Paused && front==Front.Main;
        internal bool TitleSettings=>Paused && front==Front.Settings;
        internal bool TitleInPause=>Paused && front==Front.Hidden;
        internal bool TitleReading=>Paused && front==Front.Read;
        internal void TitlePick(int index){titleIndex=index;PickTitle();}
        internal void TitlePickSlot(int index){slotIndex=index;PickSlot();}
        internal void TitleClosePage()=>ClosePage();
        internal void TitleOpenSlots(bool write)=>OpenSlots(write);
        internal void TitleRequestSave()=>RequestAutosave();
        internal void TitleYes(){confirm=true;AcceptDecision();}
        internal void TitleReturnHome(){Ask(Decision.Home);TitleYes();}
    }
}
