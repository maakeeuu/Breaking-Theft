using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    public sealed partial class Walk
    {
        internal HouseTelevisions Televisions {get;private set;}
    }

    [Serializable]
    internal struct SavedTelevision
    {
        public bool powered;
        public int station;
    }

    public sealed partial class PauseMenu
    {
        internal bool TvDialogue=>BloodPhone || FilmPlaying || Phone.Comms.State!=Mobile.Line.Idle;
    }

    // One receiver per existing cabinet. TV controls are independent of E so
    // the same remote works from the back of a sofa and standing at the set.
    internal sealed class HouseTelevisions : IDisposable
    {
        const float RemoteRange=4.75f;
        const string OffHint="T   Включить телевизор";
        const string OnHint="T  Выкл.   ← →  Канал   V  Смотреть";
        const string SitOffHint="E   Встать     T   Вкл. ТВ";
        const string SitOnHint="E  Встать   T  ТВ   ← →   V  Смотреть";
        static readonly int Signal=Shader.PropertyToID("_Signal");
        static readonly int Airtime=Shader.PropertyToID("_Airtime");
        static readonly int Atlas=Shader.PropertyToID("_Atlas");
        static readonly string[] Beds={"CityAudio/Cicadas","Vehicle/el_high","Vehicle/wind"};
        static readonly Color[] Tint={new(1,.72f,.53f),new(.72f,.83f,1),new(.39f,.79f,1)};
        readonly Walk walk;
        readonly Receiver[] sets;
        Material shared;
        Mesh[] glass;
        AudioClip press,release,tune;
        readonly AudioClip[] audio=new AudioClip[Beds.Length];
        internal int Focus {get;private set;}=-1;
        internal KeyCode TestKey;
        internal bool TestWatch;
        internal bool Watching {get;private set;}
        float watchTime;
        internal Receiver this[int id]=>sets[id];

        internal sealed class Receiver
        {
            internal readonly Vector3 Centre,Normal;
            internal readonly float Ground;
            internal readonly int Id;
            internal bool On;
            internal int Station;
            internal float Energy,Noise,Badge,Occlusion=1,NextRay;
            internal GameObject Rig;
            internal MeshRenderer Glass;
            internal MaterialPropertyBlock Block;
            internal Light Spill;
            internal AudioSource Speaker,Button;
            internal AudioLowPassFilter Filter;
            internal bool Live=>Rig && Rig.activeSelf;
            internal Receiver(int i,Vector3 centre,Vector3 normal,float ground)
            {
                Id=i;Station=i;Centre=centre;Normal=normal;Ground=ground;
            }

            // The cabinet's own floor proxy sometimes extends ~45 cm beyond
            // the tube. Stop before it, but never receive through a room wall.
            internal bool Clear(Vector3 eye)
            {
                Vector3 ray=Centre-eye;
                return !Physics.Raycast(eye,ray,Mathf.Max(0,ray.magnitude-.56f),1,QueryTriggerInteraction.Ignore);
            }
        }

        internal HouseTelevisions(Walk owner)
        {
            walk=owner;
            var front=new Vector3(Mathf.Cos(.737f),0,Mathf.Sin(.737f));
            var house=JesseHouseSite.Facing;
            Vector3 Jesse(float x,float y,float z)=>JesseHouseSite.Centre+house*new Vector3(x,y,z);
            // Exact centres of the three glass fronts in the source files
            // kitchen.py and author_jesse_interior.py plus 2 mm depth bias.
            sets=new[]{
                new Receiver(0,new Vector3(-2.362f,.915f,-3.263f)+front*.298f,front,0),
                new Receiver(1,Jesse(-.320f,1.28f,3.92f),house*Vector3.left,.32f),
                new Receiver(2,Jesse(-2.80f,1.69f,9.697f),house*Vector3.back,.77f)
            };
        }

        // Load Blender's three fitted emissive faces once on the first power
        // press. The original cases and glass still supply depth and highlights.
        void Load()
        {
            var archive=Resources.Load<TextAsset>("ABQ/Phosphor");
            using var reader=new BinaryReader(new MemoryStream(archive.bytes));
            if(reader.ReadInt32()!=0x31545243)throw new InvalidDataException("TV glass archive");
            glass=new Mesh[sets.Length];
            for(int i=0;i<glass.Length;i++)
            {
                var points=new Vector3[reader.ReadInt32()];
                var indices=new int[reader.ReadInt32()];
                var uv=new Vector2[points.Length];
                for(int v=0;v<points.Length;v++)
                {
                    points[v]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                    uv[v]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                }
                for(int k=0;k<indices.Length;k++)indices[k]=reader.ReadInt32();
                var m=new Mesh {name="Television face "+i,vertices=points,uv=uv,triangles=indices};
                m.RecalculateBounds();
                m.UploadMeshData(true);
                glass[i]=m;
            }
            shared=new Material(Resources.Load<Shader>("ABQ/TubeSignal")){name="TV broadcast"};
            shared.SetTexture(Atlas,Resources.Load<Texture2D>("ABQ/Broadcast"));
            press=Resources.Load<AudioClip>("Vehicle/relay_on");
            release=Resources.Load<AudioClip>("Vehicle/relay_off");
            tune=Resources.Load<AudioClip>("NM/MixingAudio/Click");
        }

        static AudioSource Source(GameObject obj,bool loop)
        {
            var s=obj.AddComponent<AudioSource>();
            s.playOnAwake=false;s.loop=loop;s.spatialBlend=1;s.dopplerLevel=0;
            s.rolloffMode=AudioRolloffMode.Linear;s.minDistance=2.2f;s.maxDistance=10.4f;
            return s;
        }

        void Prepare(Receiver set)
        {
            if(set.Rig)return;
            if(!shared)Load();
            var root=set.Rig=new GameObject("Television "+set.Id);
            root.transform.SetPositionAndRotation(set.Centre,Quaternion.LookRotation(-set.Normal));
            root.AddComponent<MeshFilter>().sharedMesh=glass[set.Id];
            var surface=set.Glass=root.AddComponent<MeshRenderer>();
            surface.sharedMaterial=shared;
            surface.shadowCastingMode=ShadowCastingMode.Off;
            surface.receiveShadows=false;surface.lightProbeUsage=LightProbeUsage.Off;
            surface.reflectionProbeUsage=ReflectionProbeUsage.Off;
            surface.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            set.Block=new MaterialPropertyBlock();

            var cone=new GameObject("Reflected screen light");
            cone.transform.SetParent(root.transform,false);
            cone.transform.localPosition=Vector3.back*.035f;
            cone.transform.localRotation=Quaternion.Euler(0,180,0);
            var spill=set.Spill=cone.AddComponent<Light>();
            spill.type=LightType.Spot;
            cone.AddComponent<HDAdditionalLightData>().EnableShadows(false);
            spill.lightUnit=LightUnit.Candela;
            spill.spotAngle=148;spill.innerSpotAngle=64;
            spill.shapeRadius=.28f;spill.range=3.55f;spill.intensity=0;
            set.Speaker=Source(root,true);
            set.Button=Source(root,false);
            set.Filter=root.AddComponent<AudioLowPassFilter>();
            set.Filter.cutoffFrequency=5300;
        }

        bool CanUse()
        {
            var m=walk.menu;
            return !m.Paused && !m.Choosing && !m.MissionFailed && !m.DevelopmentTeleportClosedThisFrame &&
                !m.SleepBusy && !m.TvDialogue && !m.FilmReleased && !m.StoryInputUsed && !m.HasCase &&
                !m.Phone.Open && !m.Phone.Visible &&
                !walk.NpcSandbox && !walk.SwitchInputLocked && !walk.Health.Dead && !walk.Fall.Active && !walk.Jumping &&
                !walk.DucatiOccupied && !walk.Car.Occupied && !m.CabinActive && !m.AppearanceControlLocked &&
                !walk.Keys.Busy && !walk.Cash.Busy && !walk.Keys.InHand && !walk.Cash.InHand &&
                !walk.Weapon.Drawn && !walk.Weapon.Reloading &&
                (!m.HandsBusy || m.FurniturePhoneAllowed) && (!walk.WorldTraversalActive || m.FurniturePhoneAllowed);
        }

        int Nearest()
        {
            Vector3 feet=walk.transform.position;
            if((feet-sets[0].Centre).sqrMagnitude>36 && !JesseHouseSite.AuthoredParcel(feet))return -1;
            if(!CanUse())return -1;
            var eye=feet+Vector3.up*(walk.WorldSeatActive?1.19f:1.43f);
            var cam=walk.view.transform;
            int id=-1;float best=.764f;
            foreach(var set in sets)
            {
                var ray=eye-set.Centre;
                if(Mathf.Abs(feet.y-set.Ground)>.32f || ray.sqrMagnitude>RemoteRange*RemoteRange ||
                    Vector3.Dot(ray,set.Normal)<.2f)continue;
                float score=Vector3.Dot(cam.forward,(set.Centre-cam.position).normalized);
                if(score<best || !set.Clear(eye))continue;
                id=set.Id;best=score;
            }
            return id;
        }

        void Change(Receiver set,bool toggle,int delta)
        {
            Prepare(set);
            if(!set.Live)set.Rig.SetActive(true);
            if(toggle)set.On=!set.On;
            else set.Station=(set.Station+delta+Beds.Length)%Beds.Length;
            var click=toggle?(set.On?press:release):tune;
            if(click)set.Button.PlayOneShot(click,toggle?.23f:.16f);
            set.Speaker.Stop();
            set.Speaker.volume=0;
            set.Noise=1;
            set.Badge=set.On?1.78f:0;
            Present(set);
        }

        internal void Interact()
        {
            var test=TestKey;TestKey=KeyCode.None;
            var m=walk.menu;
            if(m.MovementHint is OffHint or OnHint or SitOffHint or SitOnHint)m.MovementHint=null;
            int prior=Focus;
            bool keep=Watching;
            Watching=false;
            Focus=Nearest();
            if(Focus<0)return;
            var set=sets[Focus];
            bool Down(KeyCode key)=>Probe.Active?test==key:Input.GetKeyDown(key);
            if(Down(KeyCode.T))Change(set,true,0);
            else if(set.On)
            {
                int step=(Down(KeyCode.RightArrow)?1:0)-(Down(KeyCode.LeftArrow)?1:0);
                if(step!=0)Change(set,false,step);
                bool watch=Probe.Active?TestWatch:Input.GetKey(KeyCode.V) &&
                    !Input.GetKey(KeyCode.W) && !Input.GetKey(KeyCode.A) && !Input.GetKey(KeyCode.S) &&
                    !Input.GetKey(KeyCode.D) && !Input.GetMouseButton(0) && !Input.GetMouseButton(1);
                if(watch && (keep && prior==Focus || Probe.Active || Down(KeyCode.V)))
                {
                    if(!keep || prior!=Focus)watchTime=0;
                    Watching=true;
                    return;
                }
            }
            if(walk.WorldSeatActive)m.MovementHint=set.On?SitOnHint:SitOffHint;
            else if(m.MovementHint==null)m.MovementHint=set.On?OnHint:OffHint;
        }

        // The normal orbit is evaluated first. This temporary shot never changes
        // the player's zoom, lens or aim, and uses the physical screen bounds.
        internal void FramePicture()
        {
            if(!Watching)return;
            var cam=walk.view;
            var set=sets[Focus];
            var size=glass[Focus].bounds.size;
            float span=Mathf.Max(size.y,size.x/cam.aspect);
            watchTime+=Time.deltaTime;
            float fill=Mathf.SmoothStep(.64f,.76f,watchTime/.32f);
            float reach=span/(2*fill*Mathf.Tan(cam.fieldOfView*Mathf.Deg2Rad*.5f));
            Vector3 offset=(set.Normal+Vector3.up*.075f)*reach;
            // Look past the floor lamp beside the small front-room set.
            if(Focus==1)offset+=Vector3.Cross(set.Normal,Vector3.up)*(.29f*reach);
            cam.transform.SetPositionAndRotation(set.Centre+offset,Quaternion.LookRotation(-offset));
            cam.cullingMask&=~(1<<8);
        }

        void Present(Receiver set)
        {
            var clock=walk.menu.Clock;
            // Keep the programme running across room changes and character
            // switches. Snap only the TV signal, not movement, to 30 Hz.
            float t=(float)(Math.Floor(clock.ActiveSeconds*30)/30);
            int ch=set.Station;
            float power=Mathf.SmoothStep(0,1,set.Energy);
            set.Block.SetVector(Signal,new Vector4(ch,power,set.Noise,Mathf.Clamp01(set.Badge*4)));
            set.Block.SetVector(Airtime,new Vector4(t,clock.Now.Hour,clock.Now.Minute,set.Id==0?1:0));
            set.Glass.SetPropertyBlock(set.Block);
            var tint=Tint[ch];
            float variation=.94f+.055f*Mathf.Sin(t*(ch==1?4.7f:1.3f))+.032f*Mathf.Cos(9*t);
            set.Spill.color=Color.Lerp(tint,Color.white,set.Noise);
            set.Spill.intensity=power*variation*(set.Id==1?3.7f:set.Id==0?8.2f:10.4f)*(ch==2?.61f:1);
        }

        void Play(Receiver set,float dt,Vector3 listener)
        {
            int channel=set.Station;
            var source=set.Speaker;
            if(!audio[channel])audio[channel]=Resources.Load<AudioClip>(Beds[channel]);
            if(!audio[channel])return;
            if(!source.isPlaying && !AudioListener.pause)
            {
                source.clip=audio[channel];
                source.time=(float)(walk.menu.Clock.ActiveSeconds%source.clip.length);
                source.Play();
            }
            if(Time.time>=set.NextRay)
            {
                set.NextRay=Time.time+.22f;
                set.Occlusion=set.Clear(listener)?1:.23f;
            }
            set.Filter.cutoffFrequency=Mathf.MoveTowards(set.Filter.cutoffFrequency,
                set.Occlusion>.5f?5200:1050,dt*13000);
            float gain=channel==0?.14f:channel==1?.135f:.085f;
            if(walk.menu.TvDialogue)gain*=.18f;
            source.volume=Mathf.MoveTowards(source.volume,gain*set.Occlusion*set.Energy*(1-set.Noise),dt*.9f);
            source.pitch=channel==1?1.05f+.095f*Mathf.Sin((float)walk.menu.Clock.ActiveSeconds*.71f):1;
        }

        internal void Advance()
        {
            if(walk.menu.Paused || Time.deltaTime<=0)return;
            float dt=Time.deltaTime;
            var ear=walk.view.transform.position;
            foreach(var s in sets)
            {
                if(!s.Rig && !s.On)continue;
                float sq=(ear-s.Centre).sqrMagnitude;
                if(sq>24*24 || !s.On && s.Energy==0 && !s.Button.isPlaying)
                {
                    if(s.Live)s.Rig.SetActive(false);
                    s.Energy=s.On?1:0;
                    s.Noise=s.Badge=0;
                    continue;
                }
                if(!s.Rig)Prepare(s);
                if(!s.Live)s.Rig.SetActive(true);
                s.Energy=Mathf.MoveTowards(s.Energy,s.On?1:0,dt*(s.On?3.35f:5.8f));
                s.Badge=Mathf.Max(0,s.Badge-dt);
                s.Noise=Mathf.Max(0,s.Noise-dt*6.45f);
                Present(s);
                if(s.On && sq<121)Play(s,dt,ear);
                else if(s.Speaker.isPlaying)s.Speaker.Stop();
            }
        }

        internal SavedTelevision[] Capture()
        {
            var data=new SavedTelevision[sets.Length];
            foreach(var s in sets)
                data[s.Id]=new SavedTelevision{powered=s.On,station=s.Station};
            return data;
        }

        internal void Restore(SavedTelevision[] snapshots)
        {
            Watching=false;
            Focus=-1;
            // Old save slots have no receivers. Do not warm up graphics or
            // start any distant speakers on load.
            foreach(var s in sets)
            {
                if(s.Rig){s.Speaker.Stop();s.Button.Stop();s.Rig.SetActive(false);}
                var state=snapshots!=null && s.Id<snapshots.Length?snapshots[s.Id]:
                    new SavedTelevision{station=s.Id};
                s.On=state.powered;
                s.Station=Mathf.Clamp(state.station,0,Beds.Length-1);
                s.Energy=s.On?1:0;
                s.Noise=s.Badge=s.NextRay=0;
            }
        }

        public void Dispose()
        {
            foreach(var s in sets)if(s.Rig)Object.Destroy(s.Rig);
            if(glass!=null)foreach(var m in glass)if(m)Object.Destroy(m);
            if(shared)Object.Destroy(shared);
        }
    }
}
