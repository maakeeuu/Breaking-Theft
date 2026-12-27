using UnityEngine;
using static UnityEngine.Mathf;
using Stage=ABQ.MixingSession.Stage;

namespace ABQ
{
    internal sealed class MixingTable : System.IDisposable
    {
        readonly BenchDraw b=new();
        readonly TableHands hands=new();
        readonly TableSet set=new();
        readonly TableShards shards=new();
        readonly TableLiquid liquid=new();
        readonly Vector3 up=Vector3.up;
        static readonly Quaternion Q=Quaternion.identity;
        static readonly Color Enamel=new Color32(217,209,176,255),Chrome=new Color32(189,192,185,255),
            Rust=new Color32(142,78,43,255),Iron=new Color32(49,51,48,255),Red=new Color32(199,55,26,255),
            Clear=new Color(.69f,.84f,.81f,.128f),Brass=new Color32(177,129,66,255);
        static Vector3 P(float x,float y,float z)=>new(x,y,z);
        static Vector3 Container(bool bottle)=>P(bottle?.36f:-.36f,.095f,.01f);
        static Vector3 Cup(int i)=>P((i-1)*.34f,.086f,0);
        static readonly Vector3 Power=P(.159f,.079f,-.161f);
        internal bool Ready=>b.Ready;
        internal Vector2 SwitchSpot=>b.ScreenPoint(Power);
        internal Vector2 PickSpot(int index)=>b.ScreenPoint(Cup(index)+up*.14f);
        internal Vector2 PatchSpot(Vector2 p)=>b.ScreenPoint(P((p.x-960)/1450,.036f,(487-p.y)/1450));
        public void Dispose()
        {
            liquid.Dispose();set.Dispose();shards.Dispose();hands.Dispose();b.Dispose();
        }
        internal bool PickCrystal(Vector2 pointer,float now)=>shards.PickCrystal(pointer,now);

        // Pick against the active camera, even in the middle of a push-in.
        internal Vector2 Pointer(MixingSession s,Vector2 pixel)
        {
            Vector2 Distance(Vector3 p)=>pixel-b.ScreenPoint(p);
            if(s.Phase==Stage.Inspect)
            {
                for(int i=0;i<3;i++)
                    if(Distance(Cup(i)).magnitude<184)return MixingSession.Vessel(i);
                return new Vector2(-900,-900);
            }
            if(s.Phase==Stage.Powder || s.Phase==Stage.Pour)
            {
                if(!s.Gripped)return Distance(Container(s.Bottle)).magnitude<155 ?
                    MixingSession.Home(s.Bottle) : new Vector2(-900,-900);
                return MixingSession.Centre+Distance(P(0,.24f,0))*.94f;
            }
            if(s.Phase==Stage.SwitchOn || s.Phase==Stage.Warm)
                return MixingSession.Switch+Distance(Power)*1.46f;
            bool stir=s.Phase==Stage.Stir;
            var world=b.World(pixel,stir?.199f:.036f);
            return MixingSession.Centre+new Vector2(world.x,-world.z)*(stir?1830:1450);
        }

        void Camera(MixingSession s)
        {
            var eye=P(0,.695f,-.671f);
            var focus=P(0,.14f,0);
            float fov=44;
            if(s.Phase==Stage.Zero)
            {
                eye=P(.052f,.437f,-.59f);focus=P(0,.09f,-.134f);fov=40;
            }
            if(s.Phase==Stage.Stir || s.Phase==Stage.Warm || s.Phase==Stage.Rest || s.Phase==Stage.SwitchOn)
            {
                bool close=s.Phase==Stage.Stir;
                eye=close?P(-.027f,.799f,-.373f):P(-.044f,.762f,-.526f);
                focus=P(0,close?.184f:.135f,close?0:-.02f);fov=close?39:45;
            }
            if(s.Phase>=Stage.Freeze)
            {
                float close=s.Phase<Stage.Assay?0:SmoothStep(0,1,(s.Age/1.35f));
                if(s.Phase>=Stage.Wrap)close=1;
                eye=Vector3.Lerp(P(.012f,.788f,-.558f),P(-.037f,.536f,-.39f),close);
                focus=P(0,.05f,0);fov=Lerp(43,45,close);
            }
            // Ease in on a new activity. The hand tool always uses the same matrices as the renderer.
            if(s.Phase==Stage.Stir || s.Phase==Stage.Zero || s.Phase==Stage.SwitchOn)
            {
                float t=SmoothStep(0,1,s.Age/.78f);
                eye=Vector3.Lerp(s.Phase==Stage.SwitchOn?P(-.027f,.799f,-.373f):P(0,.695f,-.671f),eye,t);
                focus=Vector3.Lerp(s.Phase==Stage.SwitchOn?P(0,.184f,0):P(0,.14f,0),focus,t);fov=Lerp(s.Phase==Stage.SwitchOn?39:44,fov,t);
            }
            if(s.Phase==Stage.Powder)
            {
                float t=SmoothStep(0,1,s.Age/.75f);
                eye=Vector3.Lerp(P(.052f,.437f,-.59f),eye,t);
                focus=Vector3.Lerp(P(0,.09f,-.134f),focus,t);fov=Lerp(40,44,t);
            }
            if(s.Phase==Stage.Freeze)
            {
                float t=SmoothStep(0,1,s.Age/.89f);
                eye=Vector3.Lerp(P(-.044f,.762f,-.526f),eye,t);
                focus=Vector3.Lerp(P(0,.135f,-.02f),focus,t);fov=Lerp(45,43,t);
            }
            float kick=s.Phase==Stage.Crack?Exp(-19*(s.Elapsed-s.Sheet.LastStrike)):0;
            eye+=P(Sin(s.Elapsed*.9f)*.003f,Sin(s.Elapsed*1.73f)*.003f+kick*.011f,kick*.004f);
            b.Begin(eye,focus,fov,s.Elapsed);
        }
        internal void Draw(RenderTexture rt,MixingSession s)
        {
            Camera(s);set.Draw(b);
            if(s.Phase==Stage.Inspect)Inspect(s);
            else if(s.Phase>=Stage.Freeze)Tray(s);
            else
            {
                Platform(s);
                liquid.Draw(b,s);
                Beaker(P(0,.102f,0),1);
                ContainerPose(s,false);ContainerPose(s,true);
                if(s.Phase==Stage.Stir)Rod(s);
                if(s.Phase==Stage.Zero || s.Repair)
                    hands.Grip(b,true,P(-.218f,.126f,-.176f),up,.021f,.91f,s.Dial*30);
            }
            b.Render(rt);
        }
        void Beaker(Vector3 c,float k)
        {
            Vector3 at=c+up*(.172f*k);
            b.Tube(c,at,.124f*k,.135f*k,Clear,.86f,0,true);
            b.Tube(at,at+up*.005f,.137f*k,.137f*k,new Color(.89f,.97f,.92f,.38f),.97f,0,true);
            b.Tube(c,c+up*.006f,.124f*k,.124f*k,Clear,.96f);
            for(int i=1;i<=9;i++)
            {
                var point=c+P(-.062f,i*.016f,-.109f-.001f*i)*k;
                b.Box(point,P(i%3==0?.029f:.014f,.0016f,.0018f)*k,Quaternion.Euler(0,30,0),Enamel);
            }
        }
        void Inspect(MixingSession s)
        {
            for(int i=0;i<3;i++)
            {
                var c=Cup(i);c.y=.004f;
                b.Tube(c-up*.004f,c,.151f,.151f,i==s.Pick?Brass:Iron,.56f,.44f);
                b.Tube(c,c+up*.002f,.144f,.144f,Enamel);
                Beaker(c,1);
                if(i==s.Clean)continue;
                for(int j=0;j<33;j++)
                {
                    float a=j*.189f+i*2.7f;
                    float r=.069f+.003f*Sin(j*8f);
                    var chip=c+P(Cos(a)*r,.003f,Sin(a)*r);
                    b.Oval(chip,P(.008f+j%4*.004f,.001f,.002f+j%5*.002f),Quaternion.Euler(0,-a*Rad2Deg+90,0),Rust);
                    if(j%3==0)b.Oval(c+(chip-c)*(.25f+.024f*j)+up*.005f,Vector3.one*(.005f+j%4*.001f),Q,Iron);
                }
            }
        }
        void Platform(MixingSession s)
        {
            bool on=s.Phase==Stage.Warm && !s.Repair;
            b.Box(P(0,.025f,0),P(.415f,.039f,.394f),Iron,.32f,.48f);
            b.Box(P(0,.052f,0),P(.423f,.049f,.397f),Enamel,.58f,.18f);
            b.Box(P(0,.039f,-.199f),P(.421f,.004f,.003f),Chrome,.7f,.73f);
            b.Tube(up*.076f,up*.086f,.167f,.165f,Chrome,.68f,.84f);
            b.Tube(up*.086f,up*.1f,.155f,.151f,Iron,.55f,.52f);
            for(int i=1;i<6;i++)b.Tube(up*(.10f+i*.00028f),up*(.1002f+i*.00028f),
                .151f-.006f*i,.151f-.006f*i,i%2==0?Iron:on?Red:Chrome,.56f,.5f);
            b.Box(Power,P(.055f,.012f,.049f),Iron);
            Color buttonColor=on?Red:new Color(172f/255f,42f/255f,20f/255f,1);
            b.Box(Power+up*.008f,P(.041f,.009f,.035f),Quaternion.Euler(on?17:-17,0,0),buttonColor,.63f);
            b.Box(Power+P(0,.014f,on?.007f:-.007f),P(.003f,.001f,.009f),Quaternion.Euler(on?17:-17,0,0),Enamel);
            b.Oval(Power+P(-.048f,.002f,0),P(.017f,.012f,.017f),Q,on?(s.Bubbling?new Color(.38f,1,.29f):new Color(1,.38f,.06f)):Iron,.9f);
            var Bakelite=new Color32(61,43,35,255);
            var KnobRing=new Color32(133,126,111,255);
            // Keep the zeroing knob on the enamel top instead of letting it hang over the left edge.
            Vector3 zero=P(-.182f,.072f,-.155f);
            b.Tube(zero,zero+up*.053f,.022f,.019f,Bakelite,.31f,0,false,2);
            b.Tube(zero+up*.051f,zero+up*.058f,.0225f,.023f,KnobRing,.34f,.08f,false,2);
            b.Oval(zero+up*.059f,P(.018f,.004f,.018f),Q,new Color32(151,144,128,255),.3f,.03f);
            var zeroKnob=Quaternion.AngleAxis(s.Dial*30,up);
            b.Box(zero+up*.059f+zeroKnob*P(0,0,.011f),P(.002f,.001f,.014f),zeroKnob,Iron);
            for(int i=0;i<4;i++)
            {
                var x=.078f+i*.014f;
                b.Box(P(x,.077f,.159f),P(.006f,.002f,.047f),Iron);
                b.Box(P(-x,.077f,.159f),P(.006f,.002f,.047f),Iron);
            }
            // Mechanical scale with etched tick marks and a brass zeroing screw.
            float needle=s.Phase==Stage.Zero || s.Repair?s.Dial: s.Phase is Stage.Powder or Stage.Pour ?
                Clamp(s.Fill*1.45f-1,-1,1):0;
            Vector3 centre=P(0,.081f,-.222f);
            var tilt=Quaternion.Euler(46,0,0);
            Vector3 Face(float x,float y,float z)=>centre+tilt*P(x,y,z);
            b.Box(centre,P(.179f,.083f,.012f),tilt,Iron,.42f,.38f);
            b.Box(Face(0,0,-.007f),P(.167f,.073f,.005f),tilt,Enamel);
            Vector3 Mark(float x,float r,float z)=>Face(Sin(x)*r,Cos(x)*r-.057f,z);
            for(int i=-12;i<=12;i++)
                b.Beam(Mark(i*.077f,.084f,-.01f),Mark(i*.077f,i%3==0?.071f:.077f,-.01f),.00062f,Iron);
            float target=s.Phase is Stage.Powder or Stage.Pour?.4158f:0;
            b.Beam(Mark(target,.087f,-.011f),Mark(target,.067f,-.011f),.0017f,new Color32(58,116,76,255));
            b.Beam(Mark(needle*.924f,.036f,-.013f),Mark(needle*.924f,.08f,-.013f),.0012f,Red);
            b.Beam(Face(0,-.024f,-.012f),Face(0,-.024f,-.018f),.007f,Brass);
        }
        void ContainerPose(MixingSession s,bool bottle)
        {
            bool moving=(s.Phase is Stage.Powder or Stage.Pour) && s.Bottle==bottle;
            float lift=moving?s.Lift:0,tip=moving?s.Tilt:0;
            int sign=bottle?1:-1;
            var basePos=Container(bottle);
            var grip=Vector3.Lerp(basePos,P(sign*(bottle?.208f:.169f),.344f,-.005f),lift)+up*(.075f*Sin(lift*PI));
            var axis=Quaternion.AngleAxis(sign*tip*98,Vector3.forward)*up;
            var foot=grip-axis*.089f;
            float r=bottle?.049f:.057f;
            var finish=bottle?new Color(.395f,.142f,.048f,.81f):Clear;
            var crown=grip+axis*(bottle?.065f:.103f);
            b.Tube(foot,crown,r,r,finish,.92f,0,true);
            b.Tube(foot,foot+axis*.006f,r,r,finish,.88f);
            if(bottle)
            {
                b.Tube(grip-axis*.042f,grip+axis*.031f,r+.001f,r+.001f,Enamel,.28f,0,true);
                b.Tube(grip-axis*.038f,grip-axis*.034f,r+.0013f,r+.0013f,Iron,.4f,0,true);
                b.Tube(grip+axis*.019f,grip+axis*.027f,r+.0013f,r+.0013f,Rust,.4f,0,true);
                for(int i=-1;i<=1;i++)
                {
                    var q=grip+axis*(i*.008f-.005f)+P(0,0,-r-.0016f);
                    b.Box(q,P(.029f-i*.009f,.0028f,.001f),Quaternion.AngleAxis(sign*tip*98,Vector3.forward),Iron);
                }
                b.Tube(crown,crown+axis*.035f,r,.019f,finish,.77f,0,true);
                crown+=axis*.035f;
                b.Tube(crown,crown+axis*.054f,.019f,.019f,finish,.92f,0,true);
                crown+=axis*.054f;r=.023f;
            }
            else
            {
                float h=.147f-.083f*Clamp01(s.Powder);
                b.Tube(foot,foot+axis*h,.052f,.053f,new Color32(212,180,118,255));
            }
            b.Tube(crown,crown+axis*.006f,r+.002f,r+.002f,bottle?Rust:Chrome,.78f,.24f,true);
            if(!moving)return;
            hands.Grip(b,!bottle,grip,axis,bottle?.049f:r,.47f+.53f*SmoothStep(0,1,lift*5),sign*tip*69);
            if(s.Stream<=0)return;
            Vector3 start=crown+axis*.003f-up*(r*.69f),end=P(sign*.042f,bottle?.19f:.139f,.01f);
            Vector3 prior=start;
            for(int i=1;i<=13;i++)
            {
                float k=i/13f;
                Vector3 p=Vector3.Lerp(start,end,k*k)+P(-sign*.028f*Sin(k*PI),0,.003f*Sin(k*4+s.Elapsed*6));
                if(bottle)b.Beam(prior,p,s.Stream*(.0075f-.003f*k),new Color(.88f,.76f,.51f,.57f),.91f);
                else
                {
                    b.Beam(prior,p,s.Stream*(.0058f-.0033f*k),new Color32(230,209,171,255),.17f);
                    for(int j=0;j<3;j++)
                {
                    var q=p+P(.005f*Sin(j+i*2),Repeat(-s.Elapsed*.4f+j*.059f,.013f),.007f*Cos(j*5+i));
                    b.Oval(q,P(.004f,.007f+j*.003f,.005f)*s.Stream,Q,Enamel);
                }
                }
                prior=p;
            }
        }
        void Rod(MixingSession s)
        {
            var tip=P(s.Tip.x/1830,.179f,-s.Tip.y/1830);
            var axis=P(.72f,1,-.28f).normalized;
            var end=tip+axis*.274f;
            b.Beam(tip,end,.0082f,Clear,.79f);
            b.Oval(end,new Vector3(.0072f,.0034f,.0072f),Quaternion.FromToRotation(Vector3.up,axis),new Color(.70f,.84f,.79f,.25f),.62f);
            // A narrow inner highlight makes the tube read as glass instead of a white plastic rod.
            b.Beam(tip+axis*.012f,end-axis*.012f,.0015f,new Color(.93f,.98f,.95f,.26f),.96f);
            hands.Grip(b,false,tip+axis*.178f,axis,.009f,1,.0f);
        }
        void Tray(MixingSession s)
        {
            b.Box(P(0,.005f,0),P(.812f,.01f,.505f),new Color32(48,99,94,255));
            b.Box(P(0,.018f,0),P(.728f,.016f,.414f),new Color32(101,114,119,255),.52f,.54f);
            for(int i=-1;i<=1;i+=2)
            {
                b.Box(P(.361f*i,.041f,0),P(.01f,.042f,.411f),Chrome,.79f,.84f);
                b.Beam(P(.362f*i,.061f,-.205f),P(.362f*i,.061f,.205f),.006f,Chrome,.81f,.91f);
                b.Box(P(0,.041f,.201f*i),P(.72f,.042f,.01f),Chrome,.79f,.84f);
                b.Beam(P(-.363f,.061f,.201f*i),P(.363f,.061f,.201f*i),.006f,Chrome,.81f,.91f);
                b.Beam(P(.411f*i,.061f,-.076f),P(.411f*i,.061f,.076f),.008f,Iron);
                for(int j=-1;j<=1;j+=2)b.Beam(P(.361f*i,.061f,.072f*j),P(.411f*i,.061f,.072f*j),.006f,Chrome);
            }
            Color tint=new MixingSample(s.Number,s.PreviewQuality).Tint;
            shards.Draw(b,s,tint);
            if(s.Phase==Stage.Collect)Tweezers(s);
            if(s.Phase==Stage.Crack && !s.Sheet.Complete)Hammer(s);
            if(s.Phase==Stage.Wrap || s.Scored)
            {
                var p=P(0,.086f,-.025f-.46f*(1-SmoothStep(0,1,s.Closure*2.2f)));
                b.Packet(p,Quaternion.Euler(0,-6,0),tint,SmoothStep(0,1,s.Closure*1.5f-.47f));
                if(!s.Scored && s.Closure>.15f)
                {
                    float x=.144f+.39f*SmoothStep(0,1,(s.Closure-.84f)*6.25f);
                    for(int i=-1;i<=1;i+=2)hands.Grip(b,i<0,p+P(i*x,.046f,.059f),P(i*.33f,1,.04f),.014f);
                }
            }
        }
        void Tweezers(MixingSession s)
        {
            Vector2 q=s.CollectionPointer;
            Vector3 tip=P((q.x-960)/1450f,.073f,(487-q.y)/1450f);
            Vector3 handle=tip+P(.116f,.184f,-.082f);
            float spread=s.Collecting?.0045f:.014f;
            var steel=new Color32(174,184,179,255);
            for(int side=-1;side<=1;side+=2)
            {
                Vector3 jaw=tip+P(side*spread,0,side*.002f);
                Vector3 joint=tip+P(side*.016f,.026f,side*.004f);
                Vector3 grip=handle+P(side*.012f,0,side*.006f);
                b.Beam(jaw,joint,.0021f,steel,.88f,.72f);
                b.Beam(joint,grip,.0029f,new Color32(117,74,43,255),.34f,.08f);
                b.Oval(jaw,P(.004f,.006f,.004f),Q,steel,.91f,.8f);
            }
            var crystal=new Color32(213,231,236,255);
            b.Oval(tip+up*.006f,P(.008f,.014f,.005f),Quaternion.Euler(13,31,18),crystal,.86f,.08f);
            b.Beam(handle+P(-.016f,-.006f,-.008f),handle+P(.016f,.002f,.008f),.005f,
                new Color32(55,61,57,255),.28f,.12f);
        }
        void Hammer(MixingSession s)
        {
            var mark=s.Sheet.Hammer-MixingSession.Centre;
            float lift=.061f*SmoothStep(0,1,(s.Elapsed-s.Sheet.LastStrike)/.24f)+.088f*s.Force;
            Vector3 head=P(mark.x/1450+lift*.48f,.093f+lift,-mark.y/1450-lift*.54f);
            Vector3 axis=P(.86f,.24f-lift*.69f,-.59f).normalized;
            var normal=Vector3.Cross(axis,P(.59f,0,.86f)).normalized;
            b.Beam(head-normal*.053f,head+normal*.053f,.037f,Iron,.61f,.84f);
            for(int i=-1;i<=1;i+=2)b.Beam(head+normal*(i*.046f),head+normal*(i*.057f),.041f,Chrome,.74f,.79f);
            b.Beam(head,head+axis*.324f,.014f,Rust,.23f);
            b.Beam(head+axis*.15f,head+axis*.32f,.018f,new Color32(46,45,41,255),.28f);
            for(int i=0;i<9;i++)b.Beam(head+axis*(.153f+i*.019f),head+axis*(.157f+i*.019f),.019f,Brass);
            hands.Grip(b,false,head+axis*.212f,-axis,.018f,1,45);
        }
    }
}
