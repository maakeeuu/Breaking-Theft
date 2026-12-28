"""Exercise the actual chapter-cutscene input callsite and scene update without Unity UI.
Only hardware state, cutscene dialogue (one dummy line) and output devices are substituted.
The OldFriend Player probe additionally drives the same keys through the live menu.
"""
import os
import re
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path

ASSETS=Path(__file__).resolve().parents[1]/"Albuquerque/Assets/Interface"
HOST = r'''
using System;
class Host {
    enum KeyCode {None,Escape,Space,JoystickButton7,JoystickButton0,JoystickButton1}
    enum Shot {Bill,Call}
    static class Probe {public static bool Active;}
    static class Time {public const float deltaTime=.02f,unscaledDeltaTime=.02f;}
    static class Clock {public static void Advance(float dt){}}
    static class Phone {public static void Advance(float dt){}}
    struct Speech { public float Duration=>7; }
    static class OldFriendDialogue {public static Speech[] For(Shot s)=>new Speech[1];}
    Shot? scene=Shot.Bill;
    bool Paused;
    bool SleepBusy=>false;
    int line;
    float lineTime,filmTime=.8f,sceneOut;
    bool FilmPlaying=>scene.HasValue;
    KeyCode physical;
    bool Hit(KeyCode key)=>key==physical;
    void SetPaused(bool p)=>Paused=p;
    void AdvanceSleep(float dt){}
    void EndScene(){scene=null;}
    void Back()=>SetPaused(!Paused);
    /*SCENE*/
    void Tick(KeyCode key) {
        physical=Probe.Active?KeyCode.None:key;
        KeyCode probeKey=Probe.Active?key:KeyCode.None;
        bool probe=Probe.Active;
        /*FILM*/
        /*PAUSE*/
    }
    static int Main(){
        int failures=0;
        foreach(bool simulated in new[]{false,true}){
            Probe.Active=simulated;
            foreach(var pair in new[]{(KeyCode.JoystickButton7,KeyCode.JoystickButton0),(KeyCode.Escape,KeyCode.Space)}){
                var h=new Host();float initial=h.filmTime;
                h.Tick(pair.Item1);bool stopped=h.Paused && h.filmTime==initial;
                h.Tick(KeyCode.None);stopped &= h.Paused && h.filmTime==initial;
                h.Tick(pair.Item1);bool resume=!h.Paused && h.scene==Shot.Bill;
                h.Tick(pair.Item2);bool skip=h.sceneOut>0 && h.scene==Shot.Bill;
                Console.WriteLine($"probe={simulated} {pair} paused={stopped} resumed={resume} skip={skip}");
                if(!stopped || !resume || !skip)failures++;
            }
        }
        return failures;
    }
}
'''

class StoryFilmInput(unittest.TestCase):
    def test_controller_and_keyboard(self):
        dotnet=shutil.which("dotnet")
        if not dotnet:self.skipTest("requires .NET SDK")
        major=max(map(int,re.findall(r"^(\d+)\.",subprocess.check_output([dotnet,"--list-sdks"],text=True),re.M)))
        menu=(ASSETS/"PauseMenu.cs").read_text(encoding="utf-8-sig")
        story=(ASSETS/"OldFriend.cs").read_text(encoding="utf-8-sig")
        movie=menu[menu.index("if(!Paused && SleepBusy)"):menu.index("Wheel.Focus.Advance();")]
        pause=menu[menu.index("if (!Paused && !probe && !CabinActive && Hit(KeyCode.F1))"):]
        pause=pause[pause.index("\n"):pause.index("if (probe) return;")]
        update=story[story.index("bool AdvanceScene("):story.index("internal bool StoryView()")]
        with tempfile.TemporaryDirectory(prefix="abq-movie-") as tmp:
            p=Path(tmp)
            (p/"Host.cs").write_text(HOST.replace("/*SCENE*/",update).replace("/*FILM*/",movie).replace("/*PAUSE*/",pause),encoding="utf-8")
            (p/"Film.csproj").write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                    f'<TargetFramework>net{major}.0</TargetFramework><OutputType>Exe</OutputType>'
                    '</PropertyGroup></Project>',encoding="utf-8")
            result=subprocess.run([dotnet,"run","--project",str(p/"Film.csproj")],cwd=p,text=True,
                    env=dict(os.environ,DOTNET_CLI_TELEMETRY_OPTOUT="1"),capture_output=True)
            print(result.stdout,end="")
            self.assertEqual(result.returncode,0,result.stdout+result.stderr)

if __name__=="__main__":unittest.main()
