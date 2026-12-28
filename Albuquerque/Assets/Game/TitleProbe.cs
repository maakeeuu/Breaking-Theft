using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        // The title route runs in an isolated QA profile. Do not reload the scene
        // here, as that would restart the probe with an occupied output directory.
        IEnumerator TitleOnly()
        {
            var menu=walker.menu;
            var saves=menu.TitleTestBook;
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
        }

        void CheckTitleMotion()
        {
            // Sample the right half of settled frames and ignore single-level film grain.
            Texture2D a=new(2,2),b=new(2,2);
            try
            {
                bool loaded=a.LoadImage(File.ReadAllBytes(Path.Combine(folder,"Title.png"))) &&
                    b.LoadImage(File.ReadAllBytes(Path.Combine(folder,"TitleMotion.png")));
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
    }
}
