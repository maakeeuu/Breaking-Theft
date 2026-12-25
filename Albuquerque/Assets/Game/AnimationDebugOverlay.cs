using UnityEngine;

namespace ABQ
{
    // Temporary, non-modal development overlay. No queries, strings, geometry
    // drawing or debug time ownership while closed. The F6 menu owns pause.
    [DefaultExecutionOrder(-50)]
    [DisallowMultipleComponent]
    internal sealed class AnimationDebugOverlay : MonoBehaviour
    {
        readonly AnimationDebugClock clock=new AnimationDebugClock();
        Walk walk; WalterMotion motion; CharacterController body;
        Transform[] bones;
        AnimationPoseMetrics metrics; int sampledFrame=-1;
        GUIStyle text,header;
        bool skeleton=true;
        internal KeyCode TestKey;
        internal bool Visible=>clock.Visible;
        internal string ClockMode=>clock.Mode;
        static readonly Color Ink=new Color(.91f,.93f,.89f,1), Accent=new Color(.70f,.92f,.48f,1), Contact=new Color(.20f,.9f,.89f,1), Warning=new Color(1f,.57f,.30f,1);
        void Awake(){walk=GetComponent<Walk>();motion=GetComponent<WalterMotion>();body=GetComponent<CharacterController>();}
        bool Hit(KeyCode k,KeyCode probe)=>Probe.Active?probe==k:Input.GetKeyDown(k);
        bool Blocked=>!walk || walk.menu==null || walk.menu.Paused || walk.menu.Choosing || walk.menu.DevelopmentTeleportOpen || walk.menu.SleepBusy || walk.Health==null || walk.Health.Dead;
        void Update()
        {
            var probe=TestKey;TestKey=KeyCode.None;
            bool toggle=Hit(KeyCode.F7,probe);
            if(!clock.Visible&&!toggle)return;
            bool blocked=Blocked;
            bool paused=walk && walk.menu!=null && walk.menu.Paused;
            float actual=Time.timeScale;
            float next=clock.Tick(Time.frameCount,actual,blocked,paused,toggle,
                Hit(KeyCode.F8,probe),Hit(KeyCode.F9,probe),Hit(KeyCode.F10,probe));
            if(!Mathf.Approximately(next,actual))Time.timeScale=next;
            if(!clock.Visible){metrics?.Reset();sampledFrame=-1;return;}
            if(Hit(KeyCode.F11,probe))skeleton=!skeleton;
            if(bones==null || bones.Length==0)
            {
                var original=transform.Find("Walter");
                if(original)bones=original.GetComponentsInChildren<Transform>(true);
            }
        }
        void OnDisable()
        {
            if(!clock.Visible){metrics?.Reset();sampledFrame=-1;return;}
            bool paused=walk && walk.menu!=null && walk.menu.Paused;
            float next=clock.Close(Time.timeScale,paused);
            if(!Mathf.Approximately(next,Time.timeScale))Time.timeScale=next;
        }
        void InitStyles()
        {
            if(text!=null)return;
            text=new GUIStyle(GUI.skin.label){fontSize=14,wordWrap=false};text.normal.textColor=Ink;
            header=new GUIStyle(text){fontSize=17,fontStyle=FontStyle.Bold};header.normal.textColor=Accent;
        }
        void OnGUI()
        {
            if(!clock.Visible || Blocked || Event.current.type!=EventType.Repaint || !motion || !body)return;
            InitStyles();
            if(metrics==null)metrics=new AnimationPoseMetrics(transform,motion);
            if(sampledFrame!=Time.frameCount){metrics.Sample(walk.Dynamics);sampledFrame=Time.frameCount;}
            var measured=metrics.Value;
            var dyn=walk.Dynamics;var support=motion.FootSupport;
            if(skeleton && walk.view){DrawSkeleton(walk.view);DrawContacts(walk.view,support,dyn);}
            float left=Mathf.Max(16f,UnityEngine.Screen.width-459f);var prior=GUI.color;GUI.color=new Color(.025f,.045f,.052f,.97f);
            GUI.DrawTexture(new Rect(left,16,443,469),Texture2D.whiteTexture);GUI.color=Accent;
            GUI.DrawTexture(new Rect(left,16,443,3),Texture2D.whiteTexture);GUI.color=Color.white;
            float x=left+12,y=24;GUI.Label(new Rect(x,y,420,23),"ANIMATION DEBUG                                      F7",header);y+=26;
            string row=walk.Fall.Active?"PHYSICAL":walk.Car.Occupied?"VEHICLE":walk.WorldSeatActive?"SEAT":walk.WorldTraversalActive?"TRAVERSAL":motion.Swim>0?"SWIM":walk.Jumping?"AIR":body.isGrounded?"GROUND":"UNSUPPORTED";
            var cast=GetComponent<Cast>();
            Row(x,ref y,$"{(cast && cast.IsJesse?"JESSE":"WALTER")}  |  {row}  |  {walk.RequestedGait}");
            Row(x,ref y,$"{(row=="GROUND"?"Speed":"Last ground")} actual {walk.GroundActualVelocity.magnitude:F2} m/s  target {walk.GroundTargetVelocity.magnitude:F2}");
            Row(x,ref y,$"Accel {walk.GroundAcceleration:F2} m/s² | phase {motion.GaitPhase:F2} | stride {motion.GaitStride:F2} m");
            Row(x,ref y,$"Duty {motion.GroundDuty:F2} | turn {motion.GaitTurn:F2} | exertion {walk.GaitExertion:F2}");
            if(support.Active)
            {
                Row(x,ref y,$"Foot L {support.Left.Phase} {(support.Left.Locked?"LOCK":"FREE")}  slip {100*support.Left.Slip:F1} cm");
                Row(x,ref y,$"Foot R {support.Right.Phase} {(support.Right.Locked?"LOCK":"FREE")}  slip {100*support.Right.Slip:F1} cm");
                Row(x,ref y,$"Contact L/R {100*support.Left.Clearance:F1}/{100*support.Right.Clearance:F1} cm | pelvis {support.PelvisOffset:F3}m");
                Row(x,ref y,$"Target error L/R {100*support.Left.TargetError:F1}/{100*support.Right.TargetError:F1} cm | rays {support.Rays}");
            }
            else {Row(x,ref y,"Foot/contact solver inactive for this state");y+=57;}
            if(dyn!=null)
            {
                Row(x,ref y,$"Physics {dyn.Mode} | bodies {dyn.PhysicalParts} | impulse {dyn.LastImpulse:F1} N·s");
                Row(x,ref y,$"Reactions {dyn.ReactionCount} | balance {dyn.CatchCount} | falls {dyn.FullCount}");
            }
            else y+=38;
            if(measured.Valid)
            {
                Row(x,ref y,$"Hip Y {measured.HipHeight:F3}m | lateral {100f*measured.HipLateral:F1}cm");
                Row(x,ref y,$"Recent excursion Y/X {Fmt(measured.RangeValid?100f*measured.HipTravelY:float.NaN)}/{Fmt(measured.RangeValid?100f*measured.HipTravelX:float.NaN)} cm");
                Row(x,ref y,$"Knee flex L/R {Fmt(measured.KneeL)}/{Fmt(measured.KneeR)} deg");
                Row(x,ref y,$"Ankle angle L/R {Fmt(measured.AnkleL)}/{Fmt(measured.AnkleR)} deg");
                Row(x,ref y,$"Yaw hips/chest {Fmt(measured.PelvisYaw)}/{Fmt(measured.ChestYaw)} | relative {Fmt(measured.CounterYaw)} deg");
                Row(x,ref y,$"Trunk lean/roll {Fmt(measured.TrunkPitch)}/{Fmt(measured.TrunkRoll)} | yaw rate {Fmt(measured.DerivativesValid?measured.ChestYawRate:float.NaN)} deg/s");
                Row(x,ref y,$"Last support L/R {measured.SupportL:F2}/{measured.SupportR:F2}s | swing {measured.SwingL:F2}/{measured.SwingR:F2}s");
                Row(x,ref y,$"Root v/a {Fmt(measured.DerivativesValid?measured.Speed:float.NaN)}/{Fmt(measured.DerivativesValid?measured.Acceleration:float.NaN)} m/s, m/s2 | knee rate {Fmt(measured.DerivativesValid?measured.PoseAngularRate:float.NaN)}");
                var massLocal=transform.InverseTransformPoint(measured.CentreOfMass);
                Row(x,ref y,$"COM {massLocal.x:F2}/{massLocal.y:F2}/{massLocal.z:F2}m | supports {measured.MeasuredSupports} margin {Fmt(measured.SupportMargin*100f)}cm");
            }
            else Row(x,ref y,"Independent anatomical bone readback unavailable");
            Row(x,ref y,$"Player full detail | frame {Time.unscaledDeltaTime*1000f:F1} ms | time {Time.timeScale:F2} ({clock.Mode})");
            GUI.Label(new Rect(x,y+3,420,20),"F8 slow   F9 freeze   F10 step   F11 skeleton",text);GUI.color=prior;
        }
        static string Fmt(float value)=>(float.IsNaN(value)||float.IsInfinity(value))?"n/a":value.ToString("F1");
        void Row(float x,ref float y,string value){GUI.Label(new Rect(x,y,423,20),value,text);y+=19;}
        static bool Screen(Camera cam,Vector3 p,out Vector2 pt)
        {
            var v=cam.WorldToScreenPoint(p);pt=new Vector2(v.x,UnityEngine.Screen.height-v.y);
            return v.z>.05f && pt.x>=-30 && pt.x<=UnityEngine.Screen.width+30 && pt.y>=-30 && pt.y<=UnityEngine.Screen.height+30;
        }
        static void Line(Vector2 a,Vector2 b,Color color,float width=1.5f)
        {
            var d=b-a;if(d.sqrMagnitude<.01f)return;
            var mat=GUI.matrix;var prior=GUI.color;GUI.color=color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,a);
            GUI.DrawTexture(new Rect(a.x,a.y-width*.5f,d.magnitude,width),Texture2D.whiteTexture);GUI.matrix=mat;GUI.color=prior;
        }
        static void WorldLine(Camera cam,Vector3 a,Vector3 b,Color color,float width=1.5f)
        {if(Screen(cam,a,out var x)&&Screen(cam,b,out var y))Line(x,y,color,width);}
        static void Point(Camera cam,Vector3 p,Color color,float size=6)
        {
            if(!Screen(cam,p,out var s))return;var old=GUI.color;GUI.color=color;
            GUI.DrawTexture(new Rect(s.x-size*.5f,s.y-size*.5f,size,size),Texture2D.whiteTexture);GUI.color=old;
        }
        static bool IsBone(Transform t)=>t.name.StartsWith("WW_",System.StringComparison.Ordinal)||t.name.StartsWith("DEF_",System.StringComparison.Ordinal);
        void DrawSkeleton(Camera cam)
        {
            if(bones!=null)foreach(var b in bones)
                if(b && b.parent && IsBone(b) && IsBone(b.parent))
                {WorldLine(cam,b.parent.position,b.position,Accent);Point(cam,b.position,Accent,3);}
            if(walk.Fall.Active)for(int i=0;i<walk.Fall.PartCount;i++)
                if(walk.Fall.TryGetDebugPart(i,out var a,out var b,out var radius))
                {
                    WorldLine(cam,a,b,Warning,3);WorldLine(cam,a-cam.transform.right*radius,a+cam.transform.right*radius,Warning);
                    WorldLine(cam,b-cam.transform.right*radius,b+cam.transform.right*radius,Warning);Point(cam,a,Warning,5);Point(cam,b,Warning,5);
                }
        }
        static void DrawFoot(Camera cam,FootContactReadout f)
        {
            if(!f.Supported)return;var color=f.Locked?Contact:Warning;
            Point(cam,f.Target,color);WorldLine(cam,f.Actual,f.Target,color,2);
            Point(cam,f.SolePoint,color);WorldLine(cam,f.SolePoint,f.SolePoint+f.SurfaceNormal*.22f,color,2);
        }
        void DrawContacts(Camera cam,MotionSupportReadout s,BodyDynamics dyn)
        {
            if(s.Active){DrawFoot(cam,s.Left);DrawFoot(cam,s.Right);if(s.Left.Locked&&s.Right.Locked)WorldLine(cam,s.Left.SolePoint,s.Right.SolePoint,Contact,2);Point(cam,s.CapturePoint,Ink,5);}
            if(dyn!=null)
            {
                Point(cam,dyn.Centre,Warning,7);
                if(dyn.Mode!=BodyMode.Animated){Point(cam,dyn.LastContact,Warning,7);WorldLine(cam,dyn.Centre,dyn.Centre+dyn.CaptureStep*.35f,Warning,2);}
            }
        }
    }
}
