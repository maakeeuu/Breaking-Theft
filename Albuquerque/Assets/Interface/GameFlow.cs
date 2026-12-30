using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        enum Front { Hidden, Main, Settings, Read, Write, Loading }
        enum Decision { Exit, Home, Start, Load, Replace }
        Front front;
        Decision decision;
        SaveBook book;
        int titleIndex,slotIndex;
        bool playing,autoPending,entering;
        float autoElapsed,retryAt;
        readonly GUIContent saveNotice=new GUIContent();
        float saveNoticeUntil;
        static GameState pendingLoad;
        static bool backToTitle;
        static string loadError;
        static readonly string[] titleNames={"Продолжить","Новая игра","Выбрать сохранение","Настройки","Выйти"};
        static readonly string[] slotNames=Array.ConvertAll(new[]{0,1,2,3,4,5,6},SaveBook.Name);

        void StartFrontEnd()
        {
            if(Probe.Active && Array.IndexOf(Environment.GetCommandLineArgs(),"-abqTitle")<0)return;
            string directory=Probe.Active?Probe.TitleDirectory:"Saves";
            book=new SaveBook(Path.Combine(Application.persistentDataPath,directory));
            SetPaused(true);
            if(pendingLoad!=null)
            {
                var data=pendingLoad;
                pendingLoad=null;
                BeginPlay(data);
                return;
            }
            front=Front.Main;
            introTime=backToTitle?3.5f:0;
            backToTitle=false;
            titleIndex=book.Latest>=0?0:1;
            markerRow=titleIndex;
            if(loadError!=null){NotifySave(loadError);loadError=null;}
            PrepareTitle();
            walker.view.enabled=false;
        }

        void BeginPlay(GameState data)
        {
            if(data!=null)
            {
                try { RestoreGame(data); }
                catch(Exception e)
                {
                    Debug.LogException(e);
                    loadError="Не удалось загрузить сохранение";
                    ReloadScene(null);
                    return;
                }
            }
            else RequestAutosave();
            front=Front.Loading;
            entering=true;
        }

        void EnterWorld()
        {
            entering=false;
            walker.view.enabled=true;
            playing=true;
            front=Front.Hidden;
            DisposeTitle();
            SetPaused(false);
            FinishMissionTransition();
        }

        void ReloadScene(GameState data,MissionReturn transition=MissionReturn.None)
        {
            Save();
            pendingLoad=data;
            pendingMission=transition;
            backToTitle=data==null;
            var previous=front;
            front=Front.Loading;
            try
            {
                if(SceneManager.LoadSceneAsync(gameObject.scene.buildIndex,LoadSceneMode.Single)==null)
                    throw new InvalidOperationException("Scene unavailable");
            }
            catch(Exception e)
            {
                pendingLoad=null;
                pendingMission=MissionReturn.None;
                backToTitle=false;
                front=previous;
                if(MissionFailed)FailureLoadError();
                NotifySave("Не удалось открыть игровой мир");
                Debug.LogException(e);
            }
        }

        void NotifySave(string text)
        {
            saveNotice.text=text;
            saveNoticeUntil=Time.unscaledTime+3.4f;
        }

        void RequestAutosave()
        {
            if(book!=null)autoPending=true;
        }

        void LateUpdate()
        {
            if(Paused || front!=Front.Hidden || Choosing || Health.Dead)return;
            if(checkpointRequested)RecordMissionStep();
            if(!playing)return;
            autoElapsed+=Time.unscaledDeltaTime;
            if(autoElapsed>=300)autoPending=true;
            if(!autoPending || Time.unscaledTime<retryAt)return;
            retryAt=Time.unscaledTime+.5f;
            if(!CanCaptureGame)return;
            if(WriteSlot(book.NextAuto))autoPending=false;
            else retryAt=Time.unscaledTime+30;
        }

        bool WriteSlot(int index)
        {
            if(SaveBlockedReason is string reason){NotifySave(reason);return false;}
            try
            {
                book.Write(index,CaptureGame());
                autoElapsed=0;
                NotifySave(index<SaveBook.Automatic?"Автосохранение":"Игра сохранена");
                return true;
            }
            catch(Exception ex)
            {
                NotifySave("Не удалось записать сохранение");
                Debug.LogWarning("ABQ save failed: "+ex.Message);
                return false;
            }
        }

        void OpenSlots(bool write)
        {
            if(book==null)return;
            if(write && SaveBlockedReason is string reason){NotifySave(reason);return;}
            book.Refresh();
            front=write?Front.Write:Front.Read;
            slotIndex=Mathf.Max(0,book.Latest);
            if(write)
            {
                slotIndex=SaveBook.Automatic;
                for(int i=slotIndex;i<SaveBook.Count;i++)
                    if(!book.entries[i].Available && !book.entries[i].unreadable){slotIndex=i;break;}
            }
            pageTime=0;
        }

        void ClosePage()
        {
            cues.Back();
            drag=-1;
            if(front==Front.Settings)Save();
            if(playing)
            {
                front=Front.Hidden;
                DisposeTitle();
            }
            else
            {
                front=Front.Main;
                pageTime=0;
            }
        }

        void PickTitle()
        {
            if(titleIndex==0 && book.Latest<0)return;
            cues.Accept();
            switch(titleIndex)
            {
                case 0: BeginPlay(book.entries[book.Latest].data);break;
                case 1:
                    if(book.Latest>=0)Ask(Decision.Start);
                    else BeginPlay(null);
                    break;
                case 2: OpenSlots(false);break;
                case 3: front=Front.Settings;pageTime=0;tab=1;focus=Row.Sound;break;
                case 4: Ask(Decision.Exit);break;
            }
        }

        void PickSlot()
        {
            var slot=book.entries[slotIndex];
            if(front==Front.Write)
            {
                if(slotIndex<SaveBook.Automatic)return;
                if(slot.Available || slot.unreadable)Ask(Decision.Replace);
                else if(WriteSlot(slotIndex))ClosePage();
            }
            else if(front==Front.Read && slot.Available)
            {
                if(playing)Ask(Decision.Load);
                else BeginPlay(slot.data);
            }
        }

        void Ask(Decision kind)
        {
            decision=kind;
            confirm=false;
            exitPrompt=true;
            dialogTime=0;
            drag=-1;
        }

        void CancelDecision()
        {
            exitPrompt=confirm=false;
            cues.Back();
        }

        void AcceptDecision()
        {
            if(!confirm){CancelDecision();return;}
            exitPrompt=false;
            cues.Accept();
            switch(decision)
            {
                case Decision.Exit:ConfirmExit();break;
                case Decision.Home:ReloadScene(null);break;
                case Decision.Start:BeginPlay(null);break;
                case Decision.Load:ReloadScene(book.entries[slotIndex].data);break;
                case Decision.Replace:if(WriteSlot(slotIndex))ClosePage();break;
            }
        }
    }
}
