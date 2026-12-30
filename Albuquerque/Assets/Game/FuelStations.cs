using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed class FuelStations
    {
        static readonly Vector3[] sites =
        {
            new(267, -.039f, 342f),          // North of Piermont, west of Saul on the existing frontage
            new(-10730, -.039f, -3830f),     // Across the road and west of Jesse
            new(-1410, -.039f, -1775f),      // Menaul, west of A1A
            new(-12118, -.039f, -11128f)     // East of Los Pollos
        };
        // Map and actual station footprint use the same immutable points and dimensions.
        internal const float LotHalfWidth=21f,LotHalfDepth=17f;
        internal static int SiteCount=>sites.Length;
        internal static Vector3 CentreAt(int i)=>sites[i];
        readonly Market[] shops=new Market[sites.Length];
        internal readonly System.Collections.Generic.List<VendingMachine> DrinkMachines=new();

        internal FuelStations(Transform parent)
        {
            var prefab=Resources.Load<GameObject>("Landmarks/SolMesa");
            if(!prefab){Debug.LogError("Sol Mesa station prefab missing");return;}
            for(int i=0;i<sites.Length;i++)
            {
                var station=Object.Instantiate(prefab,parent,false);
                station.name="Sol Mesa";
                station.transform.localPosition=sites[i];
                shops[i]=new Market(station.transform);
                DrinkMachines.Add(new VendingMachine(station.transform,10.854f));
                DrinkMachines.Add(new VendingMachine(station.transform,-10.854f));
            }
        }

        internal static bool OnLot(Vector3 p)
        {
            foreach(var centre in sites)
                if(Mathf.Abs(p.x-centre.x)<=LotHalfWidth && Mathf.Abs(p.z-centre.z)<=LotHalfDepth)return true;
            return false;
        }

        internal static bool InShop(Vector3 p)
        {
            foreach(var centre in sites)
            {
                var d=p-centre;
                if(Mathf.Abs(d.x)<11.62f && d.z>7.44f && d.z<14.8f && d.y>-.05f && d.y<3.86f)return true;
            }
            return false;
        }

        internal static bool NearPump(Vector3 p)
        {
            foreach(var centre in sites)
            {
                var local=p-centre;
                if(Mathf.Abs(local.y)>.45f)continue;
                float dx=Mathf.Abs(Mathf.Abs(local.x)-4);
                float dz=Mathf.Abs(Mathf.Abs(local.z+4)-2.8f);
                if(dx>=1.55f && dx<=4.2f && dz<=3.05f && dx*dx+dz*dz<=25)return true;
            }
            return false;
        }

        internal void Advance(Vector3 p,float sun,float dt)
        {
            foreach(var shop in shops)shop?.Advance(p,sun,dt);
        }

        internal bool CanReach(IFuelReceiver vehicle)
        {
            var port=vehicle.FuelPort;
            foreach(var shop in shops)
            {
                if(shop==null || (port-shop.root.position).sqrMagnitude>225)continue;
                foreach(var outlet in shop.outlets)
                    if(outlet.CanServe(port,vehicle.Root.right))return true;
            }
            return false;
        }

        internal Outlet AtHand(Vector3 feet)
        {
            foreach(var shop in shops)
            {
                if(shop==null || (feet-shop.root.position).sqrMagnitude>225)continue;
                foreach(var outlet in shop.outlets)
                    if(outlet.InReach(feet))return outlet;
            }
            return null;
        }

        static Transform Pivot(Transform root,string name,Vector3 position)
        {
            var t=new GameObject(name).transform;
            t.SetParent(root,false);
            t.localPosition=position;
            return t;
        }

        internal sealed class Outlet
        {
            internal readonly Transform grip,loop;
            internal readonly Vector3 dock,coupling,normal;
            internal readonly Quaternion rest;
            internal readonly Material rubber,steel,amber;

            internal Outlet(Transform root,int i)
            {
                int s=i%2==0?-1:1;
                normal=Vector3.right*s;
                Vector3 centre=new(i<4?-4:4,0,i%4<2?-6.8f:-1.2f);
                var palm=centre+new Vector3(.717f*s,1.56f,-.414f*s);
                dock=root.TransformPoint(palm);
                coupling=root.TransformPoint(centre+new Vector3(.18f*s,2.249f,-.72f*s));
                grip=Pivot(root,"Handle "+i,palm);
                // The nozzle points along local Z, its hose drops from the base.
                rest=Quaternion.LookRotation(-normal);
                grip.rotation=rest;
                foreach(string id in new[]{"Steel","Amber","Dark"})
                {
                    var part=root.Find("SM_Grip"+i+"_"+id);
                    var mat=part.GetComponent<Renderer>().sharedMaterial;
                    if(id=="Dark")rubber=mat;
                    if(id=="Steel")steel=mat;
                    if(id=="Amber")amber=mat;
                    part.SetParent(grip,true);
                }
                loop=root.Find("SM_Loop"+i+"_Dark");
            }

            internal bool CanServe(Vector3 port,Vector3 carRight)
            {
                Vector3 delta=port-dock;
                return delta.sqrMagnitude<=4.95f*4.95f &&
                    Vector3.Dot(delta,normal)>.85f && Vector3.Dot(delta,carRight)>.62f &&
                    Vector3.Dot(normal,carRight)>.48f;
            }

            internal bool Accepts(IFuelReceiver vehicle)=>vehicle!=null && vehicle.Root &&
                vehicle.PumpReady && CanServe(vehicle.FuelPort,vehicle.Root.right);

            internal bool InReach(Vector3 feet)
            {
                Vector3 delta=feet-dock;
                return delta.y<-.9f && delta.y> -1.95f && Vector3.Dot(delta,normal)>.12f &&
                    delta.x*delta.x+delta.z*delta.z<.95f*.95f;
            }

            internal void Restore()
            {
                grip.SetPositionAndRotation(dock,rest);
                loop.gameObject.SetActive(true);
            }
        }

        sealed class Market
        {
            internal readonly Transform root;
            internal readonly Outlet[] outlets=new Outlet[8];
            readonly Transform[] panels=new Transform[2], fans=new Transform[6];
            readonly Light[] lamps=new Light[10];
            readonly AudioSource motor;
            float opening,hold,rotation,rpm,cycle;
            bool nearby;

            internal Market(Transform site)
            {
                root=site;
                for(int i=0;i<8;i++)outlets[i]=new Outlet(root,i);
                for(int i=0;i<2;i++)
                {
                    string key=i==0?"SlideL":"SlideR";
                    var panel=panels[i]=Pivot(root,key+" runner",Vector3.zero);
                    root.Find(key).SetParent(panel,true);
                    foreach(var part in root.GetComponentsInChildren<Renderer>())
                        if(part.name.StartsWith("SM_"+key+"_"))part.transform.SetParent(panel,true);
                }
                for(int i=0;i<6;i++)
                {
                    var centre=i<4?new Vector3((i<2?-7.8f:6.2f)+(i%2==0?-.5f:.5f),5.58f,12.83f):
                        new Vector3(12.9f,.972f,10.297f+(i-4)*1.046f);
                    fans[i]=Pivot(root,"Condenser rotor",centre);
                    root.Find("SM_Fan"+i+"_Steel").SetParent(fans[i],true);
                }
                motor=Spatial(Pivot(root,"Cooling unit",new Vector3(12.85f,1,10.8f)),"Fan",17);
                for(int i=0;i<lamps.Length;i++)
                {
                    bool inside=i<6;
                    var p=inside?new Vector3(-7.3f+(i%3)*7.3f,3.38f,i<3?9.12f:12.9f):
                        new Vector3(i%2==0?-5:5,4.14f,i<8?-7:-.6f);
                    var l=lamps[i]=Pivot(root,"Downlight",p).gameObject.AddComponent<Light>();
                    l.enabled=false;
                    l.type=LightType.Spot;
                    l.transform.localRotation=Quaternion.Euler(90,0,0);
                    l.gameObject.AddComponent<HDAdditionalLightData>().EnableShadows(false);
                    l.spotAngle=132;
                    l.innerSpotAngle=95;
                    l.color=inside?new Color(1,.93f,.83f):new Color(.84f,.94f,1);
                    l.range=inside?6.1f:8f;
                    l.lightUnit=LightUnit.Candela;
                    l.shapeRadius=.23f;
                }
            }

            internal void Advance(Vector3 p,float sun,float dt)
            {
                var local=p-root.position;
                bool near=local.sqrMagnitude<95*95;
                if(!near && !nearby)return;
                nearby=near;
                if(Mathf.Abs(local.x)<1.76f && Mathf.Abs(local.z-7.608f)<2.05f && Mathf.Abs(local.y)<2.5f)
                    hold=1.2f;
                else hold=Mathf.Max(0,hold-dt);
                float next=Mathf.MoveTowards(opening,hold>0 && near?1:0,near?dt*(hold>0?2.45f:1.55f):1);
                if(next!=opening)
                {
                    opening=next;
                    panels[1].localPosition=Vector3.right*Mathf.SmoothStep(0,1.22f,opening);
                    panels[0].localPosition=-panels[1].localPosition;
                }
                float day=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.04f,.25f,sun));
                for(int i=0;i<lamps.Length;i++)
                {
                    var l=lamps[i];
                    bool lit=near && (i<6 || day<1);
                    if(l.enabled!=lit)l.enabled=lit;
                    if(lit)l.intensity=i<6?Mathf.Lerp(62,350,day):170*(1-day);
                }
                cycle=Mathf.Repeat(cycle+dt,58);
                rpm=Mathf.MoveTowards(rpm,cycle<41+day*13?1:0,dt*.63f);
                rotation=Mathf.Repeat(rotation+rpm*dt*970,360);
                for(int i=0;i<fans.Length;i++)
                    fans[i].localRotation=Quaternion.AngleAxis(rotation*(1+.017f*i),i<4?Vector3.up:Vector3.right);
                bool audible=Application.isPlaying && near && rpm>.02f && (p-motor.transform.position).sqrMagnitude<17*17;
                if(audible)
                {
                    motor.volume=.19f*rpm;
                    motor.pitch=.61f+.39f*rpm;
                    if(!motor.isPlaying && !AudioListener.pause)motor.Play();
                }
                else if(motor.isPlaying)motor.Stop();
            }
        }

        internal static AudioSource Spatial(Transform target,string clip,float range)
        {
            var src=target.gameObject.AddComponent<AudioSource>();
            src.playOnAwake=false;
            src.loop=true;
            src.clip=Resources.Load<AudioClip>("SolMesa/"+clip);
            src.spatialBlend=1;
            src.rolloffMode=AudioRolloffMode.Linear;
            src.minDistance=1.4f;
            src.maxDistance=range;
            src.dopplerLevel=0;
            return src;
        }
    }
}
