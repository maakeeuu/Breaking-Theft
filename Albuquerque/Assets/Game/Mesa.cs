using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using Object=UnityEngine.Object;

namespace ABQ
{
    // The Blender archive stores each batch in its moving part's local frame.
    internal sealed partial class Mesa : System.IDisposable
    {
        [System.Serializable] sealed class Palette { public Finish[] finishes=null; }
        [System.Serializable] sealed class Finish
        {
            public string name=null,hex=null;
            public float smooth=0,metal=0,glow=0;
        }
        internal readonly Transform Root, Body;
        readonly Transform course,door,steering,speedNeedle,tachNeedle;
        readonly Transform[] wheels=new Transform[4];
        readonly Light[] beams=new Light[2];
        readonly Dictionary<string,Material> paint=new();
        readonly float[] turn=new float[4];
        readonly MesaDents dents=new MesaDents();
        internal readonly VehicleGrime Grime=new();
        internal readonly MesaWindows Windows;
        internal readonly MesaTires Tires;
        internal BoxCollider[] Hulls { get; private set; }
        internal float Wheelbase=>elCamino?authoredWheelbase:2.75f;
        internal float HalfTrack=>elCamino?authoredHalfTrack:.794f;
        internal float WheelRadius=>elCamino?.335f:.355f;
        float sprungY,sprungPitch,sprungRoll;
        readonly MesaDetach detach;
        readonly MeshRenderer underside;
        bool exposed;

        MeshRenderer BindUnderside()
        {
            var mesh=Resources.Load<Mesh>(elCamino?"NM/CaminoUnderside":"NM/MesaUnderside");
            var finish=Resources.Load<Material>("NM/Underbody");
            if(!mesh || !finish)throw new System.InvalidOperationException("Run UnderbodyBake.Build before packaging");
            var obj=Part("Lower chassis",Body).gameObject;
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;
            var surface=obj.AddComponent<MeshRenderer>();
            surface.sharedMaterial=finish;
            surface.shadowCastingMode=ShadowCastingMode.Off;
            surface.rayTracingMode=UnityEngine.Experimental.Rendering.RayTracingMode.Off;
            surface.forceRenderingOff=true;
            var group=obj.AddComponent<LODGroup>();
            group.SetLODs(new[]{new LOD(.047f,new Renderer[]{surface})});
            group.size=mesh.bounds.size.z;
            group.localReferencePoint=mesh.bounds.center;
            return surface;
        }

        // The floor hides the extra chassis batch on ordinary roads. Use
        // hysteresis at take-off and on a bank to prevent toggling on bumps.
        internal void ExposeFloor()
        {
            bool show=Root.up.y<(exposed?.95f:.89f) || Root.position.y>(exposed?.31f:.51f);
            if(exposed==show)return;
            exposed=show;
            underside.forceRenderingOff=!show;
        }
        internal int DetachedParts=>detach.Count;
        internal string LastDetachedPart=>detach.Last;
        internal Rigidbody LatestDebris=>detach.Latest;
        internal bool TryDetachPart(Vector3 worldPoint,Vector3 worldNormal,Vector3 contactVelocity)
            =>detach.TryDrop(worldPoint,worldNormal,contactVelocity);
        internal int DentedParts=>dents.AlteredParts;
        internal bool HasPaintDamage=>marks.Count>0;
        internal void Dent(Vector3 point,Vector3 inward,float severity,Vector3 slide=default,bool rub=false)
        {
            RememberDent(point,inward,severity,slide,rub);
            dents.Stamp(point,inward,severity,slide,rub);
            if(!rub)Windows.GeometryChanged();
        }
        internal void RestoreCosmeticDamage()
        {
            marks.Clear();
            detach.Restore();
            dents.Restore();
            Tires.Restore();
            Windows.Restore();
        }
        internal void RestoreBodyDamage(){marks.Clear();detach.Restore();dents.Restore();}
        internal void RestoreTires(){Tires.Restore();}
        internal void RestoreGlass(){Windows.Restore();}
        int lampState=-1;
        static readonly int Emission=Shader.PropertyToID("_EmissiveColor");
        static readonly Vector3 Column=new(0,-.343f,.939f);

        static Transform Part(string name,Transform parent,Vector3 position=default)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=position;
            return t;
        }

        internal Mesa()
        {
            Root=Part("Cernado Mesa",null);
            Body=Part("Suspension",Root);
            var solid=GameObject.Find("Woven").GetComponent<Renderer>().sharedMaterial;
            var glass=GameObject.Find("Outside__WindowFilm").GetComponent<Renderer>().sharedMaterial;
            var palette=JsonUtility.FromJson<Palette>(Resources.Load<TextAsset>("NM/MesaFinish").text);
            foreach(var f in palette.finishes)
            {
                bool window=f.name is "Windshield" or "DarkGlass";
                var m=new Material(window?glass:solid){name="Mesa "+f.name};
                foreach(string map in new[]{"_BaseColorMap","_NormalMap","_MaskMap","_EmissiveColorMap","_DetailMap"})
                    m.SetTexture(map,null);
                foreach(string keyword in new[]{"_NORMALMAP","_MASKMAP","_EMISSIVE_COLOR_MAP","_DETAIL_MAP"})
                    m.DisableKeyword(keyword);
                ColorUtility.TryParseHtmlString("#"+f.hex,out var c);
                if(window)c.a=f.name=="DarkGlass"?.77f:.23f;
                m.SetColor("_BaseColor",c);
                m.SetFloat("_Metallic",f.metal);
                m.SetFloat("_Smoothness",f.smooth);
                m.SetColor(Emission,c.linear*f.glow);
                paint.Add(f.name,m);
            }
            var parts=new Dictionary<string,Transform>();
            var archive=Object.Instantiate(Resources.Load<GameObject>("NM/Mesa"));
            foreach(var renderer in archive.GetComponentsInChildren<MeshRenderer>())
            {
                var id=renderer.name.Split("__");
                if(!parts.TryGetValue(id[0],out var part))
                {
                    parts.Add(id[0],part=Part(id[0],id[0] is "Wheel" or "Spare"?Root:Body));
                    if(id[0]=="Door")part.localPosition=new Vector3(-.865f,0,.926f);
                    if(id[0]=="Liftglass")part.localPosition=new Vector3(0,1.583f,-1.32f);
                    if(id[0]=="Tailgate")part.localPosition=new Vector3(0,.638f,-2.148f);
                }
                renderer.transform.SetParent(part,false);
                renderer.sharedMaterial=paint[id[1]];
                bool rear=id[0] is "Liftglass" or "Tailgate";
                if(rear || id[0] is "Body" or "Door")Grime.Register(renderer,Body);
                dents.Register(renderer,rear?"Door":id[0],id[1]);
                if(id[1] is "Windshield" or "DarkGlass" or "RoadPaint")renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            Object.Destroy(archive);
            BindCargo(parts);
            course=parts["Course"];
            course.SetParent(null,false);
            course.gameObject.SetActive(false); // The former test road crossed Orlando.
            door=parts["Door"];
            steering=parts["Steering"];
            steering.localPosition=new Vector3(-.39f,1.043f,.61f);
            speedNeedle=parts["SpeedNeedle"];
            speedNeedle.localPosition=new Vector3(-.39f,1.089f,.78f);
            tachNeedle=parts["TachNeedle"];
            tachNeedle.localPosition=new Vector3(-.505f,1.089f,.78f);
            wheels[0]=parts["Wheel"];
            wheels[2]=parts["Spare"];
            for(int i=1;i<4;i+=2)wheels[i]=Object.Instantiate(wheels[0],Root);
            for(int i=0;i<2;i++)
            {
                var spot=Part("Low beam",Body,new Vector3(i==0?-.65f:.65f,.63f,2.31f));
                spot.localRotation=Quaternion.Euler(5,i==0?-5:5,0);
                var light=spot.gameObject.AddComponent<Light>();
                light.type=LightType.Spot;
                spot.gameObject.AddComponent<HDAdditionalLightData>().EnableShadows(false);
                light.lightUnit=LightUnit.Candela;
                light.color=new Color(1,.92f,.77f);
                light.intensity=17500;
                light.spotAngle=51;
                light.innerSpotAngle=27;
                light.range=36;
                light.shapeRadius=.12f;
                light.enabled=false;
                beams[i]=light;
            }
            Root.gameObject.layer=9;
            void Hull(Vector3 centre,Vector3 size)
            {
                var box=Root.gameObject.AddComponent<BoxCollider>();
                box.center=centre;
                box.size=size;
            }
            Hull(new Vector3(0,.55f,0),new Vector3(1.86f,.91f,4.52f));
            Hull(new Vector3(0,1.31f,-.41f),new Vector3(1.61f,.72f,2.95f));
            Hulls=Root.GetComponents<BoxCollider>();
            // Register only after the door, axles and duplicated wheels have their final parents.
            Tires=new MesaTires(Root,wheels);
            Windows=new MesaWindows(Root);
            detach=MesaDetach.Bind(Root,dents,Windows);
            underside=BindUnderside();
        }

        // Centres from the authored exterior pull (aztek.py) and interior trim.
        // Convert once from original body space to the rotating door-pivot frame.
        internal Vector3 HandleWorld(bool inside) => door.TransformPoint(
            (inside?new Vector3(-.810f,.984f,.505f):new Vector3(-.932f,.945f,.057f))
            -new Vector3(-.865f,0,.926f));

        // Sweep metre-sized panels rather than a single line to the destination.
        // Test the world / real moving doors only; the player's layer is 8, Mesa 9.
        internal bool DoorSweepClear()
        {
            for(int i=1;i<=8;i++)
            {
                var swing=Quaternion.AngleAxis(i*(63f/8),Vector3.up);
                var center=Body.TransformPoint(door.localPosition+swing*new Vector3(-.010f,.912f,-.51f));
                if(Physics.CheckBox(center,new Vector3(.081f,.598f,.514f),Body.rotation*swing,
                    1,QueryTriggerInteraction.Ignore))return false;
            }
            return true;
        }

        internal void Door(float amount)
        {
            if(elCamino)door.localRotation=doorRest*Quaternion.Euler(0,63*amount,0);
            else door.localRotation=Quaternion.Euler(0,63*amount,0);
        }

        internal void Lamps(bool heads,bool brake,bool left,bool right,bool reverse,bool power,bool leftTurn=false,bool rightTurn=false)
        {
            int state=(heads?1:0)|(brake?2:0)|(left?4:0)|(right?8:0)|(reverse?16:0)|(power?32:0);
            if(elCamino)state|=(leftTurn?64:0)|(rightTurn?128:0);
            if(lampState==state)return;
            lampState=state;
            if(elCamino){ElCaminoLamps(heads,brake,left,right,reverse,power,leftTurn,rightTurn);return;}
            void Glow(string name,float value)
            {
                var m=paint[name];
                m.SetColor(Emission,m.GetColor("_BaseColor").linear*value);
            }
            foreach(var beam in beams)beam.enabled=heads;
            Glow("Beam",heads?390:0);
            Glow("Red",heads?80:9);
            Glow("Stop",brake?630:heads?28:6);
            Glow("SignalL",left?305:0);
            Glow("SignalR",right?305:0);
            Glow("Reverse",reverse?148:0);
            Glow("CabAmber",power?11:0);
            Glow("CabRed",power?15:0);
        }

        internal void SetSprungPose(float y,float pitch,float roll)
        {
            sprungY=y;sprungPitch=pitch;sprungRoll=roll;
            if(Tires.Mask==0)ApplyTireStance(); // damaged stance follows the new axle angles below
        }

        void ApplyTireStance(float speed=0)
        {
            float y=sprungY,pitch=sprungPitch,roll=sprungRoll;
            Tires.Chassis(ref y,ref pitch,ref roll,speed,turn);
            Body.SetLocalPositionAndRotation(Vector3.up*y,Quaternion.Euler(pitch,0,roll));
        }

        static readonly Quaternion RightWheelFlip=Quaternion.Euler(0,180,0);

        Quaternion axlePlane=Quaternion.identity;
        bool followDeck;
        Vector4 droop;
        internal void SetAxlePlane(float pitch,float roll,float extension)
        {
            followDeck=extension>0 || pitch!=0 || roll!=0;
            axlePlane=followDeck?Quaternion.Euler(pitch,0,roll):Quaternion.identity;
            droop=Vector4.one*extension;
        }

        internal void SetAirWheels(Vector4 travel)=>SetHubOffsets(-travel);

        internal void SetHubOffsets(Vector4 offsets)
        {
            followDeck=true;
            axlePlane=Quaternion.identity;
            droop=-offsets;
        }

        Vector3 WheelCentre(Vector3 hub,float radius,int wheel)
        {
            if(followDeck)
            {
                hub.y=radius-droop[wheel];
                return axlePlane*hub;
            }
            float offset=Street.WheelHeight(Root.TransformPoint(hub),radius)-Root.position.y;
            hub.y=radius+(offset>.24f?0:Mathf.Clamp(offset,-.19f,.19f));
            return hub;
        }

        internal void Axles(float steer,float angle,float speed,float yawRate,float rpm,float dt,bool rearLocked=false,
            float wheelSpin=0,float? roadSpeed=null)
        {
            if(elCamino){ElCaminoAxles(steer,angle,speed,yawRate,rpm,dt,rearLocked,wheelSpin,roadSpeed??speed);return;}
            steering.localRotation=Quaternion.AngleAxis(-steer*94,Column);
            speedNeedle.localRotation=Quaternion.Euler(0,0,-180*Mathf.Clamp01(Mathf.Abs(roadSpeed??speed)/53.6448f));
            tachNeedle.localRotation=Quaternion.Euler(0,0,-180*Mathf.Clamp01(rpm/7000));
            float tanAngle=Mathf.Tan(angle);
            for(int i=0;i<4;i++)
            {
                bool right=i%2==1;
                float x=right?.794f:-.794f;
                var hub=new Vector3(x,0,i<2?1.375f:-1.375f);
                float radius=.355f-MesaTires.RadiusLoss*Tires.Loss(i);
                hub=WheelCentre(hub,radius,i);
                float toe=i<2?Mathf.Atan2(2.75f*tanAngle,2.75f-x*tanAngle):0;
                float tread=speed-x*yawRate+(i<2?wheelSpin:0);
                if(i<2 || !rearLocked)turn[i]=(turn[i]+tread*dt*Mathf.Rad2Deg/(radius*Mathf.Cos(toe)))%360;
                var rotation=axlePlane*Quaternion.Euler(turn[i],toe*Mathf.Rad2Deg,0)*(right?RightWheelFlip:Quaternion.identity);
                wheels[i].SetLocalPositionAndRotation(hub,rotation);
                Tires.Place(i,hub,toe,rotation);
            }
            if(Tires.Mask!=0)ApplyTireStance(speed);
        }

        public void Dispose()
        {
            detach.Dispose();
            Windows.Dispose();
            dents.Dispose();
            Grime.Dispose();
            foreach(var m in paint.Values)Object.Destroy(m);
            if(course)Object.Destroy(course.gameObject);
            if(Root)Object.Destroy(Root.gameObject);
        }
    }
}
