using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed class Outfitters
    {
        internal const float Ground=-.039f,Width=39.5f,Depth=35f;
        internal const string Name="Canyon Outfitters";
        internal static readonly Vector3[] Sites={
            new(369,Ground,341.5f),new(-10657,Ground,-3830.5f)
        };
        readonly Branch[] shops=new Branch[Sites.Length];
        internal readonly StreetSet Kit;

        internal Outfitters(Transform parent)
        {
            Kit=StreetSet.Load("Canyon");
            for(int i=0;i<shops.Length;i++)shops[i]=new Branch(parent,Kit,i);
        }

        internal static bool OnLot(Vector3 point)
        {
            foreach(var site in Sites)
                if(Mathf.Abs(point.x-site.x)<=Width*.5f && Mathf.Abs(point.z-site.z)<=Depth*.5f)return true;
            return false;
        }

        internal static int Inside(Vector3 feet)
        {
            for(int i=0;i<Sites.Length;i++)
            {
                var p=feet-Sites[i];
                if(Mathf.Abs(p.x)<11.15f && p.z>=1.07f && p.z<=14.27f && p.y>-.11f && p.y<4.2f)return i;
            }
            return -1;
        }

        internal Vector3 Marker(int shop,string name)=>Sites[shop]+Kit.Point(name).Centre;
        internal float Door(int shop)=>shops[shop].Travel;

        internal void Advance(Walk walk,float dt)
        {
            float day=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.08f,.39f,walk.Sky.Sun.y));
            foreach(var branch in shops)branch.Advance(walk.transform.position,day,dt);
        }

        sealed class Branch
        {
            readonly int index;
            readonly Transform root,left,right;
            readonly Vector3 door,clerk;
            readonly List<(Light light,float power,bool exterior)> lamps=new(24);
            NeighbourLook assistant;
            bool lit;
            float hold,lastDay=-1,clock,poseElapsed;
            internal float Travel {get;private set;}

            internal Branch(Transform parent,StreetSet kit,int index)
            {
                this.index=index;
                root=Child(parent,Name);
                root.localPosition=Sites[index];
                left=Child(root,"West leaf");
                right=Child(root,"East leaf");
                foreach(var m in kit.models)
                {
                    var name=m.mesh.name;
                    kit.Place(name,name=="CanyonLeft"?left:name=="CanyonRight"?right:root);
                }
                foreach(var d in kit.proxies)
                {
                    var joint=d.key switch {
                        "COL_Canyon_DoorLeft"=>left,"COL_Canyon_DoorRight"=>right,_=>root
                    };
                    StreetSet.Solid(d,joint);
                }
                door=kit.Point("DoorTrigger").Centre;
                clerk=Sites[index]+kit.Point("Clerk").Centre;
                foreach(var p in kit.points)Fixture(p);
            }

            static Transform Child(Transform parent,string label)
            {
                var t=new GameObject(label).transform;
                t.SetParent(parent,false);
                return t;
            }

            void Fixture(StreetSet.Datum p)
            {
                string key=p.key;
                bool Is(string s)=>key.StartsWith(s,StringComparison.Ordinal);
                float power,reach=5.1f,angle=108;
                bool exterior=false;
                Vector3 aim=Vector3.down;
                Color tone=new(1,.907f,.793f);
                if(Is("Pendant"))
                {
                    aim=new Vector3((key.EndsWith("2",StringComparison.Ordinal)?.14f:-.25f)*p.Centre.x,-2,.817f);
                    power=981;
                }
                else if(Is("Shelf"))
                {
                    aim=new(p.Centre.x*.194f,-1.79f,.68f);
                    power=801;angle=128;
                }
                else if(Is("Wash"))
                {
                    power=846;aim=new(0,key=="Wash0"?-1.54f:-.625f,2.49f);
                    angle=96;reach=4.2f;
                }
                else if(Is("Aisle"))
                {
                    power=key=="Aisle2"?897:615;
                    if(key=="Aisle2")aim=new(0,-1.315f,3.8f);
                    reach=5.9f;
                }
                else if(Is("Key"))
                {
                    power=618;tone=new(1,.959f,.909f);
                    aim=new(.19f,-1.65f,1.582f);angle=88;reach=3.82f;
                }
                else if(Is("Down")){power=516;angle=93;reach=3.87f;}
                else if(Is("Fill"))
                {
                    // Indirect bounce from each bank of luminaires.
                    power=224;reach=7.1f;tone=new(1,.907f,.808f);
                }
                else if(Is("DisplayLamp")){power=474;angle=143;reach=4.1f;tone=new(.919f,.962f,1);}
                else if(Is("Pole")){power=641;angle=139;reach=11;tone=new(1,.86f,.665f);exterior=true;}
                else if(key=="SignLamp"){power=98;reach=4.4f;exterior=true;angle=122;}
                else return;
                var lamp=Child(root,key).gameObject.AddComponent<Light>();
                lamp.enabled=false;
                lamp.type=Is("Fill")?LightType.Point:LightType.Spot;
                lamp.gameObject.AddComponent<HDAdditionalLightData>().EnableShadows(false);
                lamp.transform.SetLocalPositionAndRotation(p.Centre,
                    Quaternion.LookRotation(aim,Mathf.Abs(aim.normalized.y)>.999f?Vector3.forward:Vector3.up));
                lamp.range=reach;
                lamp.lightUnit=LightUnit.Candela;
                lamp.spotAngle=angle;
                lamp.innerSpotAngle=angle*.57f;
                lamp.shapeRadius=.212f;
                lamp.color=tone;
                lamps.Add((lamp,power,exterior));
            }

            internal void Advance(Vector3 feet,float day,float dt)
            {
                var local=feet-Sites[index];
                bool close=local.sqrMagnitude<(lit?134*134:119*119);
                if(!close && !lit && Travel==0)return;
                if(lit!=close || Mathf.Abs(lastDay-day)>.009f)
                {
                    lit=close;lastDay=day;
                    foreach(var (lamp,power,exterior) in lamps)
                    {
                        bool on=lit && (!exterior||day<.98f);
                        if(on)lamp.intensity=power*(exterior?1-day:Mathf.Lerp(.29f,1,day));
                        if(lamp.enabled!=on)lamp.enabled=on;
                    }
                }
                var delta=local-door;
                // Include the swept pocket when somebody stands beside a moving leaf.
                bool trigger=Mathf.Abs(delta.x)<2.06f && Mathf.Abs(delta.z)<3.54f;
                bool pocket=Travel>0 && Mathf.Abs(delta.x)<3.22f && Mathf.Abs(delta.z)<.83f;
                if((trigger||pocket) && delta.y>-.72f && delta.y<2.86f)hold=1.14f;
                else hold=Mathf.Max(0,hold-dt);
                float next=close?Mathf.MoveTowards(Travel,hold>0?1:0,dt*(hold>0?2.87f:1.55f)):0;
                if(Travel!=next)
                {
                    Travel=next;
                    right.localPosition=Vector3.right*Mathf.SmoothStep(0,1.395f,next);
                    left.localPosition=-right.localPosition;
                }
                Serve(feet,dt);
            }

            void Serve(Vector3 feet,float dt)
            {
                var delta=feet-clerk;
                bool active=assistant!=null && assistant.Root.gameObject.activeSelf;
                if(delta.sqrMagnitude>(active?53*53:43*43))
                {
                    if(active)assistant.Root.gameObject.SetActive(false);
                    return;
                }
                if(assistant==null)
                {
                    var model=Resources.Load<GameObject>(index==0?"NM/NPCFemale":"NM/NPCMale");
                    assistant=new NeighbourLook(index==0?39:32,model,StreetSet.Load("Streetwear"),root,true);
                    assistant.Root.name="Canyon clerk";
                }
                if(!active)assistant.Begin(clerk,Vector3.back);
                clock+=dt;poseElapsed+=dt;
                if(active && delta.sqrMagnitude>16*16 && poseElapsed<.072f)return;
                bool greeting=delta.z<0 && delta.sqrMagnitude<5*5;
                assistant.Pose(poseElapsed,0,clock,greeting?Attention.Meeting:Attention.Waiting,
                    greeting?feet:clerk+new Vector3(-1.11f,0,-1.08f),delta.magnitude,greeting && clock%8.3f<1.6f);
                poseElapsed=0;
            }
        }
    }
}
