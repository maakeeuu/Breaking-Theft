using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace ABQ
{
    internal sealed partial class Traffic
    {
        internal sealed partial class Agent : ICrashBody
        {
            static readonly string[] Names={"Cobre","Alto","Lucero","Río","Paseo"};
            static readonly float[] Masses={2330,2450,1510,1240,2020};
            readonly Traffic town;
            readonly Transform shell;
            readonly MeshRenderer paint,driver;
            readonly MeshFilter skin;
            readonly Transform[] tires=new Transform[4];
            readonly BoxCollider[] support=new BoxCollider[4];
            readonly BoxCollider[] hull=new BoxCollider[2];
            readonly StreetSet.Part[] shapes=new StreetSet.Part[3];
            readonly Material[][] panels=new Material[3][];
            enum Circuit:byte { Trim,Paint,Plate,Running,Left,Right,Low }
            readonly Circuit[][] circuits=new Circuit[3][];
            internal readonly Vector3 Headlight;
            readonly Rigidbody rigid;
            readonly AudioSource motor,horn;
            readonly float radius,randomPhase,axles;
            readonly int tint,plate;
            ContactHistory contacts;
            Mesh dent;
            Vector3[] basePositions,vertices;
            float rotation,steer,pitch,roll;
            int lastLamp=-1,detail=-1;
            float disabledFor,brakeFlash,resetAge;
            bool wreck,night;

            internal readonly int Id;
            internal readonly Transform Root;
            internal readonly float Half,Width;
            internal bool Live=>Root && Root.gameObject.activeSelf;
            internal bool Crashed=>wreck;
            internal bool CanRecycle=>wreck?disabledFor>36:resetAge>24;
            internal Vector3 Position=>Root.position;
            internal Vector3 Motion=>wreck?rigid.linearVelocity:Root.forward*Speed;
            internal int Detail=>detail;
            internal int LampBits=>lastLamp;
            internal float Spin=>rotation;
            public float Mass=>rigid.mass;
            public ref ContactHistory Contacts=>ref contacts;
            public Vector3 VelocityAt(Vector3 point)=>wreck?rigid.GetPointVelocity(point):Motion;

            internal Agent(Traffic owner,int index,int kind)
            {
                town=owner;Id=index;
                var kit=town.kit;
                string family=Names[kind];
                tint=(index*7+kind+3)%12;
                plate=(index*3+kind)%8;
                randomPhase=index*2.347f;
                Root=new GameObject("Traffic "+family+" "+index){layer=9}.transform;
                Root.gameObject.SetActive(false);
                Root.SetParent(town.root,false);
                rigid=Root.gameObject.AddComponent<Rigidbody>();
                rigid.isKinematic=true;
                rigid.mass=Masses[kind];
                rigid.interpolation=RigidbodyInterpolation.None;
                rigid.collisionDetectionMode=CollisionDetectionMode.Discrete;
                rigid.sleepThreshold=.045f;
                rigid.maxDepenetrationVelocity=3.1f;
                rigid.maxAngularVelocity=5.1f;
                rigid.angularDamping=1.64f;
                rigid.linearDamping=.27f;
                for(int j=0;j<hull.Length;j++)
                {
                    var box=kit.proxies[kind*2+j];
                    var col=hull[j]=Root.gameObject.AddComponent<BoxCollider>();
                    col.center=box.Centre;
                    col.size=box.Size;
                    col.sharedMaterial=town.rubber;
                }
                Half=hull[0].size.z*.5f;
                Width=hull[0].size.x*.5f;
                town.walk.MesaCar.World.RegisterVehicle(Root);
                shell=new GameObject("Sprung chassis").transform;
                shell.SetParent(Root,false);
                paint=kit.Place(family+"0",shell,layer:9);
                skin=paint.GetComponent<MeshFilter>();
                var seat=kit.Point(family+"Seat").Centre;
                Headlight=kit.Point(family+"Head").Centre;
                driver=kit.Place("Occupant",shell,seat,layer:9);
                if(index%2==1)
                {
                    var cloth=driver.sharedMaterials;
                    for(int i=0;i<cloth.Length;i++)if(cloth[i].name=="Shirt")cloth[i]=kit.Finish("Linen");
                    driver.sharedMaterials=cloth;
                }
                for(int i=0;i<3;i++)
                {
                    shapes[i]=kit[family+i];
                    panels[i]=(Material[])shapes[i].materials.Clone();
                    circuits[i]=new Circuit[panels[i].Length];
                    for(int j=0;j<panels[i].Length;j++)
                    {
                        string name=panels[i][j].name;
                        circuits[i][j]=name switch{
                            "Lens"=>Circuit.Running,"Reflect"=>Circuit.Low,
                            "Left"=>Circuit.Left,"Right"=>Circuit.Right,"Seal0"=>Circuit.Plate,
                            "Enamel0"=>Circuit.Paint,_=>Circuit.Trim};
                    }
                }
                var front=kit.Point(family+"Front").Centre;
                var rear=kit.Point(family+"Rear").Centre;
                axles=front.z-rear.z;radius=front.y;
                for(int j=0;j<4;j++)
                {
                    Vector3 hub=j<2?front:rear;
                    if((j&1)==0)hub.x=-hub.x;
                    var tire=kit.Place(family+"Wheel0",Root,hub,layer:9);
                    tires[j]=tire.transform;
                    var sole=support[j]=Root.gameObject.AddComponent<BoxCollider>();
                    sole.center=hub;
                    sole.size=new Vector3(.20f,radius*2,.36f);
                    sole.sharedMaterial=town.rubber;sole.enabled=false;
                }
                rigid.centerOfMass=Vector3.up*.63f;
                Root.gameObject.AddComponent<TrafficContact>().Bind(this);
                motor=Emitter(kind<2?town.v8:town.four,.28f,50);
                horn=Emitter(kind<2?town.lowHorn:town.highHorn,.40f,72);
                motor.loop=true;
                motor.priority=195;horn.priority=110;
                driver.shadowCastingMode=ShadowCastingMode.Off;
                AudioSource Emitter(AudioClip clip,float volume,float far)
                {
                    var a=Root.gameObject.AddComponent<AudioSource>();
                    a.playOnAwake=false;a.spatialBlend=1;a.dopplerLevel=.55f;
                    a.rolloffMode=AudioRolloffMode.Logarithmic;
                    a.minDistance=2.7f;a.maxDistance=far;
                    a.volume=volume;a.clip=clip;
                    return a;
                }
            }

            internal void Sleep()
            {
                Release();
                motor.Stop();horn.Stop();
                if(!rigid.isKinematic)
                {
                    rigid.linearVelocity=rigid.angularVelocity=Vector3.zero;
                    rigid.collisionDetectionMode=CollisionDetectionMode.Discrete;
                    rigid.isKinematic=true;rigid.interpolation=RigidbodyInterpolation.None;
                    foreach(var c in support)c.enabled=false;
                }
                if(dent)Object.Destroy(dent);
                dent=null;vertices=basePositions=null;
                Root.gameObject.SetActive(false);
                detail=lastLamp=-1;wreck=false;contacts=default;
                pitch=roll=steer=resetAge=brakeFlash=disabledFor=0;
                shell.localRotation=Quaternion.identity;
            }

            internal void Discard()
            {
                Release();
                if(dent)Object.Destroy(dent);
                dent=null;
            }

            internal void ReleaseBody(Vector3 velocity,Vector3 point,Vector3 impulse)
            {
                if(!wreck)
                {
                    wreck=true;disabledFor=0;Release();
                    foreach(var c in support)c.enabled=true;
                    rigid.isKinematic=false;
                    rigid.interpolation=RigidbodyInterpolation.Interpolate;
                    rigid.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                    rigid.linearVelocity=velocity;
                    rigid.WakeUp();
                    if(horn.isPlaying)horn.Stop();
                }
                if(impulse.sqrMagnitude>.01f)rigid.AddForceAtPosition(impulse,point,ForceMode.Impulse);
            }

            public void Strike(in CrashContact hit)
            {
                if(hit.Rub || hit.Closing<1.6f)return;
                brakeFlash=1.3f;
                town.ReportCrash(hit.Point,hit.Closing);
                if(!dent)
                {
                    dent=Object.Instantiate(shapes[0].mesh);
                    basePositions=dent.vertices;vertices=(Vector3[])basePositions.Clone();
                    skin.sharedMesh=dent;
                }
                Vector3 p=shell.InverseTransformPoint(hit.Point);
                var axis=shell.InverseTransformDirection(hit.Inward);
                float load=Mathf.Clamp01((hit.Dose-1.6f)/15);
                float reach=.36f+load*1.04f;
                for(int v=0;v<vertices.Length;v++)
                {
                    var q=vertices[v];
                    float w=Mathf.Clamp01(1-(q-p).sqrMagnitude/(reach*reach));
                    if(w==0)continue;
                    float crease=Mathf.Sin(22*q.y+9*q.x-4*q.z);
                    var bend=axis*(.048f+.43f*load)+Vector3.up*((crease+.32f)*load*.111f);
                    vertices[v]=basePositions[v]+Vector3.ClampMagnitude(q-basePositions[v]+bend*w*w,.62f);
                }
                dent.vertices=vertices;
                dent.RecalculateBounds();dent.RecalculateNormals();
                if(!wreck && hit.Closing>2.3f)ReleaseBody(Motion,hit.Point,Vector3.zero);
            }

            internal void Collision(Collision contact)
            {
                if(!Live || contact.contactCount==0 || contact.relativeVelocity.sqrMagnitude<5.29f)return;
                var c=contact.GetContact(0);
                if(c.normal.y>.65f)return;
                if(!wreck && contact.collider.TryGetComponent<TrafficContact>(out var other) && !other.Dynamic)return;
                if(!wreck)ReleaseBody(Motion,c.point,c.normal*Mass*Mathf.Min(8,contact.relativeVelocity.magnitude*.49f));
                if(brakeFlash<=.01f)
                {
                    float speed=contact.relativeVelocity.magnitude;
                    Strike(new CrashContact(c.point,c.normal,-c.normal*speed,Mass,contact.rigidbody?contact.rigidbody.mass:0));
                }
            }

            internal void UpdatePose(float dt,float range)
            {
                if(!wreck)
                {
                    Vector3 at=Sample(0),ahead=Sample(2.1f),behind=Sample(-1.6f);
                    var dir=(ahead-behind).normalized;
                    if(dir.sqrMagnitude<.3f)dir=lane.Out;
                    Vector3 side=Vector3.Cross(Vector3.up,dir);
                    at+=side*bypass;
                    at.y=Street.Height(at)+.009f;
                    if(range<105)
                    {
                        Vector3 f=at+dir*(axles*.5f),b=at-dir*(axles*.5f);
                        Vector3 r=at+side*.77f,l=at-side*.77f;
                        dir.y=Mathf.Clamp((Street.Height(f)-Street.Height(b))/axles,-.24f,.24f);
                        side.y=Mathf.Clamp((Street.Height(r)-Street.Height(l))/1.54f,-.2f,.2f);
                        at.y=Mathf.Max(at.y,(Street.Height(f)+Street.Height(b))*.5f+.005f);
                    }
                    float slip=dt>0?Mathf.Clamp(bypassRate/Mathf.Max(3,Speed),-.24f,.24f):0;
                    Quaternion pose=Quaternion.LookRotation(dir+side*slip,Vector3.Cross(dir,side));
                    Root.SetPositionAndRotation(at,pose);
                    float curvature=Vector3.SignedAngle(ahead-behind,Sample(5.5f)-at,Vector3.up);
                    float t=1-Mathf.Exp(-dt*9f);
                    steer=Mathf.Lerp(steer,Mathf.Clamp(curvature*.82f+slip*36,-33,33),t);
                    pitch=Mathf.Lerp(pitch,Mathf.Clamp(-acceleration*.32f,-1.47f,2.4f),t);
                    roll=Mathf.Lerp(roll,Mathf.Clamp(curvature*Speed*Speed*.0035f,-3.3f,3.3f),t);
                    shell.localRotation=Quaternion.Euler(pitch,0,roll);
                }
                else
                {
                    Speed=rigid.linearVelocity.magnitude;
                    disabledFor+=dt;
                }
                int level=wreck && range<100?0:range<(detail==0?44:38)?0:range<(detail<=1?108:96)?1:2;
                if(level!=detail)
                {
                    detail=level;
                    skin.sharedMesh=level==0 && dent?dent:shapes[level].mesh;
                    lastLamp=-1;
                    foreach(var t in tires)t.gameObject.SetActive(level==0);
                    driver.gameObject.SetActive(level==0);
                    paint.shadowCastingMode=level==2?ShadowCastingMode.Off:ShadowCastingMode.On;
                }
                bool close=range<115 || wreck;
                if(hull[0].enabled!=close)foreach(var c in hull)c.enabled=close;
                if(close && !wreck)rigid.position=Root.position;
                if(level==0)
                {
                    rotation=Mathf.Repeat(rotation+Speed*dt/radius*Mathf.Rad2Deg,360);
                    for(int i=0;i<4;i++)
                        tires[i].localRotation=Quaternion.Euler(0,i<2?steer:0,0)*Quaternion.Euler(rotation,0,0)*
                            ((i&1)==0?Quaternion.Euler(0,180,0):Quaternion.identity);
                }
                night=town.dark;
                bool braking=brakeFlash>0 || !wreck && (acceleration<-.86f || Speed<.32f);
                brakeFlash=Mathf.Max(0,brakeFlash-dt);
                bool on=Mathf.Repeat(town.elapsed+randomPhase,.78f)<.38f;
                int signal=wreck?2:TurnSignal;
                int bits=(night?1:0)|(braking?2:0)|(on && (signal==-1 || signal==2)?4:0)|(on && signal>0?8:0);
                if(bits!=lastLamp)
                {
                    lastLamp=bits;
                    var m=panels[level];
                    var source=shapes[level].materials;
                    for(int i=0;i<m.Length;i++)
                    {
                        m[i]=circuits[level][i] switch
                        {
                            Circuit.Running when braking=>town.stop,
                            Circuit.Running when night=>town.running,
                            Circuit.Left when (bits&4)!=0=>town.turn,
                            Circuit.Right when (bits&8)!=0=>town.turn,
                            Circuit.Low when night=>town.beam,
                            Circuit.Plate=>town.plates[plate],
                            Circuit.Paint=>town.colours[tint],
                            _=>source[i]
                        };
                    }
                    paint.sharedMaterials=m;
                }
                if(!wreck && range<47 && motor.clip)
                {
                    if(Live && !motor.isPlaying){motor.time=Mathf.Repeat(randomPhase,motor.clip.length);motor.Play();}
                    motor.pitch=.75f+.48f*Mathf.InverseLerp(0,18,Speed)+.023f*(Id%6);
                    motor.volume=(.072f+.109f*Mathf.InverseLerp(0,11,Speed))*Mathf.InverseLerp(47,32,range)*town.muffle;
                }
                else if(motor.isPlaying)motor.Stop();
            }
        }
    }
}
