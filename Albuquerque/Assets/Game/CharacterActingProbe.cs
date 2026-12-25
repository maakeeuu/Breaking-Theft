using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
namespace ABQ
{
    public sealed partial class Probe
    {
        static readonly bool characterActingFlag=Array.IndexOf(Environment.GetCommandLineArgs(), "-abqCharacterActing")>=0;
        internal static bool CharacterActing => Active && characterActingFlag;
        IEnumerator CharacterActingOnly()
        {
            var cast=GetComponent<Cast>();var motor=GetComponent<WalterMotion>();
            var phone=walker.menu.Phone;var app=phone.Comms;
            var view=walker.view;float fov=view.fieldOfView;int fps=Time.captureFramerate;
            // Unique directory under this dedicated build's evidence root.
            string dir=Path.Combine(folder,"CharacterActing-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff"));
            Directory.CreateDirectory(dir);
            var anchor=view.gameObject.AddComponent<CharacterPortraitAnchor>();anchor.actor=transform;anchor.cam=view;
            var eof=new WaitForEndOfFrame();var report=new StringBuilder("actor,t,breath,lid,gaze,head_yaw,focus_percent,listener\n");
            var calls=new StringBuilder("actor,t,state,seconds,leftWristDeltaM,rightGripErrorM,earErrorM,listener,browPercent\n");
            var liveRig=transform.Find("Walter");
            Transform Bind(string n){
                foreach(var b in liveRig.GetComponentsInChildren<Transform>(true))
                    if(b.name==n)return b;
                throw new InvalidOperationException("CharacterActing missing live bone "+n);
            }
            var head=Bind("WW_Head");
            var handLeft=Bind("WW_HandL");
            var handRight=Bind("WW_HandR");
            // Match the source grip authoring and hand/phone IK (rig-local, metres).
            var wristOffset=new Vector3(.065f,-.059f,-.011f);
            void Shot(string name){
                var tex=ScreenCapture.CaptureScreenshotAsTexture();
                if(!tex){Check(false,"character frame "+name);return;}
                try {Check(HasPicture(tex),"character render "+name);File.WriteAllBytes(Path.Combine(dir,name+".jpg"),tex.EncodeToJPG(91));}
                finally { Destroy(tex); }
            }
            try{
                Time.captureFramerate=PhaseIIFilm.Active?0:30;InputVector=Vector2.zero;
                // Staging is the only teleport. All facial, gaze and call state below come from gameplay.
                if(PhaseIIFilm.Active)yield return Place(5.5f,-17f,0);else yield return Place(-5.3f,-11f,0);
                PhaseIIFilm.Mark(15,true);
                foreach(bool jesse in new[]{false,true}){
                    string hero=jesse?"Jesse":"Walter";
                    if(cast.IsJesse!=jesse){var selector=walker.menu.Selector;selector.Begin();selector.Move(jesse?1:0);selector.End(true);yield return Hold(Vector2.zero,.48f);}
                    Check(cast.IsJesse==jesse,"character selected "+hero);
                    var root=transform.Find(hero);
                    var lids=new List<(SkinnedMeshRenderer s,int k)>();
                    var focus=new List<(SkinnedMeshRenderer s,int k)>();
                    var accents=new List<(SkinnedMeshRenderer s,int k)>();
                    int sides=0,cloth=0;
                    foreach(var s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                        var m=s.sharedMesh;if(!m)continue;
                        int k=m.GetBlendShapeIndex(jesse?"JPBlink":"ActClose");if(k>=0)lids.Add((s,k));
                        k=m.GetBlendShapeIndex(jesse?"JPFocus":"ActFocus");if(k>=0)focus.Add((s,k));
                        k=m.GetBlendShapeIndex("ActAsk");if(k>=0)accents.Add((s,k));
                        if(m.GetBlendShapeIndex(jesse?"JPLookLeft":"ActLeft")>=0&&m.GetBlendShapeIndex(jesse?"JPLookRight":"ActRight")>=0)sides++;
                        if(m.GetBlendShapeIndex("ActCordL")>=0&&m.GetBlendShapeIndex("ActCordR")>=0)cloth++;
                    }
                    Check(lids.Count==(jesse?1:2)&&sides==(jesse?1:2)&&focus.Count==2&&accents.Count==2&&(!jesse||cloth==1),hero+" native face/cord keys bound");
                    anchor.height=jesse?1.648f:1.674f;anchor.wide=false;
                    float t=0,peak=0,gazeMin=1,gazeMax=-1,breathMin=4,breathMax=-4,maxMismatch=0;
                    bool open=false,closed=false,reopened=false;int seq=-1;
                    while(t<11f && (!reopened || seq>=0&&seq<13 || t<5.4f)){
                        yield return null;yield return eof;t+=Time.deltaTime;
                        var p=motor.LastActing;
                        float weight=lids.Count>0?lids[0].s.GetBlendShapeWeight(lids[0].k):0;
                        if(lids.Count>1)maxMismatch=Mathf.Max(maxMismatch,Mathf.Abs(weight-lids[1].s.GetBlendShapeWeight(lids[1].k)));
                        peak=Mathf.Max(weight,peak);gazeMin=Mathf.Min(gazeMin,p.EyeDirection);gazeMax=Mathf.Max(gazeMax,p.EyeDirection);
                        breathMin=Mathf.Min(breathMin,p.Breath);breathMax=Mathf.Max(breathMax,p.Breath);
                        float f=focus.Count>0?focus[0].s.GetBlendShapeWeight(focus[0].k):0f;
                        report.AppendLine(FormattableString.Invariant($"{hero},{t:F3},{p.Breath:F4},{weight:F3},{p.EyeDirection:F4},{p.HeadYaw:F3},{f:F3},{p.Listener:F3}"));
                        if(t>.18f && !open&&weight<.2f){open=true;Shot(hero+"-Neutral");}
                        if(open&&seq<0&&weight>1f)seq=0;
                        if(seq>=0&&seq<13){Shot(hero+"-blink-"+seq.ToString("D2"));seq++;}
                        if(open&&weight>87f)closed=true;
                        if(closed&&weight<.2f)reopened=true;
                    }
                    Check(open&&closed&&reopened&&maxMismatch<.15f,FormattableString.Invariant($"{hero} actual blink open-close-open peak={peak:F1}% layer error={maxMismatch:F3}"));
                    Check(gazeMax-gazeMin>.10f && breathMax-breathMin>1.3f,FormattableString.Invariant($"{hero} live independent eyes/breath range={gazeMax-gazeMin:F2}/{breathMax-breathMin:F2}"));
                    // Use the ordinary Contacts -> Card -> Call path, no fabricated audio/phoneme track.
                    if(!phone.Open)phone.Toggle();
                    yield return Hold(Vector2.zero,.75f);
                    if(app.State!=Mobile.Line.Idle)app.HangUp();
                    if(phone.Page!=0){phone.Toggle();yield return Hold(Vector2.zero,.48f);phone.Toggle();yield return Hold(Vector2.zero,.65f);}
                    phone.Navigate(0,0); // home to first app
                    phone.Navigate(0,0); // contacts
                    phone.Navigate(0,0); // selected contact card
                    phone.Navigate(0,1); // select Call
                    phone.Navigate(0,0); // dial; Mobile.Advance connects after its normal 2 s
                    Check(phone.Raised && app.State==Mobile.Line.Dialing,hero+" actual outbound dial");
                    var gameClock=walker.menu.Clock;double dialTime=gameClock.ActiveSeconds,connectedAt=-1;
                    anchor.wide=true;float gesture=0,asked=0,elapsed=0,delta=0,gripError=0,earError=0;
                    bool gotFrame=false,settledContact=false;
                    var leftRest=Vector3.zero;
                    while(elapsed<10f && gameClock.ActiveSeconds-dialTime<10.0){
                        yield return null;yield return eof;elapsed+=Time.deltaTime;
                        if(app.State!=Mobile.Line.Talking)continue;
                        var leftPosition=transform.InverseTransformPoint(handLeft.position);
                        if(connectedAt<0){connectedAt=gameClock.ActiveSeconds-dialTime;leftRest=leftPosition;}
                        float move=Vector3.Distance(leftPosition,leftRest);
                        float wrist=Vector3.Distance(handRight.position,motor.Handset.TransformPoint(wristOffset));
                        float ear=Vector3.Distance(motor.Handset.position,head.position+transform.rotation*new Vector3(.105f,-.005f,.016f));
                        var p=motor.LastActing;gesture=Mathf.Max(gesture,p.Listener);
                        for(int i=0;i<accents.Count;i++)asked=Mathf.Max(asked,accents[i].s.GetBlendShapeWeight(accents[i].k));
                        if(p.Listener>.74f){
                            delta=Mathf.Max(delta,move);
                            if(motor.CallToEar>.98f && motor.Handset.gameObject.activeSelf){
                                settledContact=true;gripError=Mathf.Max(gripError,wrist);earError=Mathf.Max(earError,ear);
                            }
                            if(!gotFrame){gotFrame=true;Shot(hero+"-RealCall");}
                        }
                        calls.AppendLine(FormattableString.Invariant($"{hero},{elapsed:F3},{app.State},{app.Seconds},{move:F5},{wrist:F5},{ear:F5},{p.Listener:F3},{asked:F1}"));
                        if(gotFrame&&p.Listener<.06f)break;
                    }
                    Check(connectedAt>=2.0&&connectedAt<=2.65,FormattableString.Invariant($"{hero} Mobile transitioned Dialing to Talking naturally in {connectedAt:F2}s"));
                    Check(gotFrame&&gesture>.74f&&asked>32f&&delta>.035f,FormattableString.Invariant($"{hero} live call listening accent peak={gesture:F2} brow={asked:F1}% left wrist travelled {delta:F3}m"));
                    Check(settledContact&&gripError<.006f&&earError<.085f,FormattableString.Invariant($"{hero} real phone contact grip error={gripError:F3}m ear target error={earError:F3}m"));
                    app.HangUp();if(phone.Open)phone.Toggle();yield return Hold(Vector2.zero,.5f);
                }
                PhaseIIFilm.Mark(15,false);
                File.WriteAllText(Path.Combine(dir,"actual-acting.csv"),report.ToString());
                File.WriteAllText(Path.Combine(dir,"actual-call.csv"),calls.ToString());
                Debug.Log($"ABQ ACTING complete Passed = {!failed} evidence={dir}");
            }finally{anchor.enabled=false;Destroy(anchor);view.fieldOfView=fov;Time.captureFramerate=fps;InputVector=Vector2.zero;}
            Application.Quit(failed?1:0);
        }
    }
}
