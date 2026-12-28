"""Run the shipping shift-completion method against the real clock, wallet and SMS.

The small host replaces Unity audio, GUI and the autosave notification only.
It samples the same frame the slot becomes eligible, before another Update.
"""
import os
import re
import shutil
import subprocess
import tempfile
import unittest
from pathlib import Path
from xml.sax.saxutils import escape

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "Albuquerque/Assets"

HOST = r'''
using System;
using System.Linq;
namespace ABQ {
sealed class PhoneAudio {
    public void SMS(bool s) {} public void Ring(bool s) {} public void Dial() {}
    public void Stop() {} public void End() {}
}
sealed class TestPhone {
    public Mobile Comms;
    public PhoneAlarm Alarm=new();
    public GameClock Clock;
    public TestPhone(GameClock c){Clock=c;Comms=new Mobile(c,new PhoneAudio());}
    public void JesseMessage(string s)=>Comms.JesseMessage(s);
    public bool CheckAlarm()=>Alarm.Trigger(Clock.Now);
}
enum SchoolPhase { Locked, GoToSchool, AtDesk, Completed, TeachLesson }
sealed class Host {
    const int SchoolPay=180;
    readonly GameClock Clock=new();
    readonly Finances Ledger;
    readonly TestPhone Phone;
    long schoolLastShiftTicks;
    bool schoolPayReceived, schoolWorking=true, snapshot;
    SchoolPhase schoolPhase=SchoolPhase.TeachLesson;
    Host(){Ledger=new Finances(Clock);Phone=new TestPhone(Clock);}
    void StoryNotice(string s) {}
    void RequestAutosave(){snapshot=true;}
    /*FINISH*/
    static int Main(){
        var m=new Host();
        m.Phone.Alarm.Open();m.Phone.Alarm.Save(m.Clock.Now);
        m.FinishSchoolShift();
        var a=m.Ledger.For(false);var box=m.Phone.Comms.Book;
        // Tuesday 17:04 -> Wednesday 15:00: household $24 and medical $180.
        // SMS at 17:07, 20:20 and 08:05, plus two crossed calls and the completion SMS.
        var sms=box.Threads.Sum(t=>t.Count);
        Console.WriteLine($"snapshot={m.snapshot} cash={a.Cash} bank={a.Bank} messages={sms} missed={box.Missed} alarmCleared={!m.Phone.Alarm.Due.HasValue}");
        if(!m.snapshot || m.schoolWorking || !m.schoolPayReceived || m.schoolPhase!=SchoolPhase.Completed ||
           m.schoolLastShiftTicks!=new DateTime(2009,6,10,15,0,0).Ticks ||
           a.Cash!=227 || a.Bank!=1638 || sms!=5 || box.Missed!=2 || m.Phone.Alarm.Due.HasValue)return 1;
        var latest=box.Inbox[0];if(latest!=0)return 2;
        m.FinishSchoolShift();m.Ledger.Advance();m.Phone.Comms.Advance();
        if(a.Cash!=227 || a.Bank!=1638 || box.Threads.Sum(t=>t.Count)!=5 || box.Missed!=2)return 3;
        return 0;
    }
}}
'''


class SchoolShiftSnapshot(unittest.TestCase):
    def test_completion_frame(self):
        dotnet = shutil.which("dotnet")
        if not dotnet:
            self.skipTest("requires .NET SDK")
        sdks = subprocess.check_output([dotnet, "--list-sdks"], text=True)
        major = max(map(int, re.findall(r"^(\d+)\.", sdks, re.M)))
        src = (ASSETS/"Interface/SchoolMission.cs").read_text(encoding="utf-8-sig")
        start = src.index("void FinishSchoolShift()")
        end = src.index("internal bool DrawSchoolObjective()", start)
        with tempfile.TemporaryDirectory(prefix="abq-shift-") as tmp:
            temp = Path(tmp)
            (temp/"Host.cs").write_text(HOST.replace("/*FINISH*/", src[start:end]), encoding="utf-8")
            files = [ASSETS/f for f in ("Game/GameClock.cs", "Game/Finances.cs", "Game/FuelTank.cs",
                     "Game/PhoneBook.cs", "Interface/Mobile.cs", "Interface/PhoneAlarm.cs")]
            includes = "".join(f'<Compile Include="{escape(str(f))}"/>' for f in files)
            (temp/"Check.csproj").write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                f'<TargetFramework>net{major}.0</TargetFramework><OutputType>Exe</OutputType>'
                f'</PropertyGroup><ItemGroup>{includes}</ItemGroup></Project>', encoding="utf-8")
            env = dict(os.environ, DOTNET_CLI_TELEMETRY_OPTOUT="1")
            proc = subprocess.run([dotnet, "run", "--project", str(temp/"Check.csproj")],
                                  cwd=temp, env=env, text=True, capture_output=True)
            print(proc.stdout, end="")
            self.assertEqual(proc.returncode, 0, proc.stdout + proc.stderr)


if __name__ == "__main__":
    unittest.main()
