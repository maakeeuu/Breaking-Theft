using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ABQ
{
    internal sealed partial class Car
    {
        internal void GiveWay(float retain)
        {
            if(Slide.Active)Slide.V*=retain;
            if(Airborne)airVelocity*=retain;
            speed*=retain;tyres.Velocity*=retain;
        }
    }
    internal sealed partial class RvDrive
    {
        internal void GiveWay(float retain)
        {
            if(Slide.Active)Slide.V*=retain;
            if(Airborne)launch*=retain;
            roadSpeed*=retain;tyres.Velocity*=retain;
        }
    }

    internal sealed partial class StreetDamage
    {
        static bool Target(Collider c,out Item item)
        {
            item=null;
            return active && c && active.lookup.TryGetValue(c,out item) && !item.broken;
        }
        // A downhill bonnet can meet the lip of a mailbox by just a few cm.
        // PhysX then returns the shallow vertical overlap, even though the
        // previous pose was already at that height and entered from the side.
        // Use the last crossed slab of the obstacle. Preserve a landing, or
        // the original SAT result when no face was crossed this step.
        internal static Vector3 EntryNormal(BoxCollider prop,BoxCollider hull,Vector3 from,
            Quaternion rotation,Vector3 to,Quaternion next,Vector3 fallback)
        {
            if(!Target(prop,out _))return fallback;
            Transform t=prop.transform;
            Vector3 p=t.TransformPoint(prop.center);
            Vector3 oldCentre=from+rotation*hull.center-p,newCentre=to+next*hull.center-p;
            Vector3 half=Vector3.Scale(prop.size,t.lossyScale)*.5f;
            Vector3 e=hull.size*.5f;
            static float Radius(Vector3 a,Vector3 r)=>Mathf.Abs(a.x)*r.x+Mathf.Abs(a.y)*r.y+Mathf.Abs(a.z)*r.z;
            var oldInverse=Quaternion.Inverse(rotation);
            var newInverse=Quaternion.Inverse(next);
            var fixedInverse=Quaternion.Inverse(t.rotation);
            float latest=-1;
            var answer=fallback;
            void Axis(Vector3 axis)
            {
                if(axis.sqrMagnitude<.000001f)return;
                axis.Normalize();
                float span=Radius(fixedInverse*axis,half);
                float d=Vector3.Dot(oldCentre,axis);
                float gap=Mathf.Abs(d)-span-Radius(oldInverse*axis,e);
                if(gap<-.00001f)return;
                var outward=d<0?-axis:axis;
                float overlap=span+Radius(newInverse*axis,e)-Vector3.Dot(newCentre,outward);
                if(overlap<-.00001f || gap+overlap<.00001f)return;
                float entry=Mathf.Max(0,gap)/(gap+overlap);
                if(entry>latest){latest=entry;answer=outward;}
            }
            // Rotated posts can enter through the bonnet edge before either
            // face normal separates the boxes. Test all 15 OBB axes.
            Vector3 x=t.right,y=t.up,z=t.forward;
            void ChassisAxis(Vector3 a)
            {
                Axis(a);
                Axis(Vector3.Cross(a,x));Axis(Vector3.Cross(a,y));Axis(Vector3.Cross(a,z));
            }
            Axis(x);Axis(y);Axis(z);
            ChassisAxis(rotation*Vector3.right);
            ChassisAxis(rotation*Vector3.up);
            ChassisAxis(rotation*Vector3.forward);
            return answer;
        }

        // Only the component into the contact loads the mounting. A brush
        // along a fence must not clear an entire street or fire a wall crash.
        internal static bool Yield(Collider c,Vector3 point,Vector3 normal,ICrashBody mover)
        {
            if(!Target(c,out var item))return false;
            Vector3 velocity=mover.VelocityAt(point);
            // A thin overhang can tap the bonnet as the suspension pitches.
            // Its bracket is also loaded by the leading edge sweeping below it.
            // Restrict that contribution to a direct approach to the post.
            if(item.kind=="mail" && Mathf.Abs(normal.y)>.72f)
            {
                var horizontal=Vector3.ProjectOnPlane(velocity,Vector3.up);
                var toward=Vector3.ProjectOnPlane(item.site.position-point,Vector3.up);
                if(horizontal.sqrMagnitude>4*velocity.y*velocity.y && Vector3.Dot(toward,horizontal)>0)
                    normal=-toward.normalized;
            }
            float closing=-Vector3.Dot(velocity,normal);
            if(Probe.Active && item.kind=="mail")
                Debug.Log($"ABQ MAIL CONTACT at={point:F3} n={normal:F3} v={velocity:F3} closing={closing:F2}");
            if(closing<=.04f)return false;
            float threshold=item.Threshold*(1-item.wear*.38f);
            float effective=closing*Mathf.Sqrt(mover.Mass/1550);
            if(effective<threshold)
            {
                if(effective>.45f*threshold)item.wear=Mathf.Min(1,item.wear+.11f);
                return false;
            }
            float drag=Mathf.Min(.33f,(item.Mass/(mover.Mass+item.Mass) +
                .065f*threshold/Mathf.Max(effective,.1f))*closing/Mathf.Max(velocity.magnitude,closing));
            active.Release(item,point,Vector3.Lerp(velocity,-normal*closing,.48f));
            if(mover is Car car)car.GiveWay(1-drag);
            else if(mover is RvDrive rv)rv.GiveWay(1-drag);
            // Only a fraction of the rigid-wall impulse gets through a
            // yielding support. Never eject a driver for striking a mailbox.
            float severity=Mathf.Min(10,closing*Mathf.Sqrt(item.Mass/mover.Mass)*1.3f);
            if(severity>1.92f)
                mover.Strike(new CrashContact(point,normal,-normal*severity,mover.Mass));
            return true;
        }

        internal static bool Bike(Collider c,Vector3 point,Vector3 normal,Vector3 velocity)
        {
            if(!active || !c || !active.lookup.TryGetValue(c,out var item))return false;
            // The same compound body can deliver several contacts per tick.
            if(item.broken)return item.bikePass==Time.fixedTimeAsDouble;
            float closing=Mathf.Abs(Vector3.Dot(velocity,normal));
            if(closing*.43f<item.Threshold)return false;
            bool pass=item.Mass<20 && closing<9;
            if(pass)item.bikePass=Time.fixedTimeAsDouble;
            active.Release(item,point,velocity*.57f);
            return pass;
        }

        internal static bool Hand(Collider c,Vector3 point,Vector3 direction,bool bullet,bool bat)
        {
            if(!Target(c,out var item))return false;
            if(item.kind=="pane" || (item.kind is "bin" or "smCan" || item.mass>0 && item.Mass<=42) && bat)
            {
                active.Release(item,point,direction*(bullet?3:bat?4:1.75f));
                return true;
            }
            if(item.kind is "lamp" or "gate" or "smBollard" || item.mass>=65 || !bullet && !bat)return false;
            item.wear+=item.kind switch
            {
                "boards"=>bat?.35f:.23f,"post"=>bat?.22f:.17f,
                "stop"=>bat?.26f:.13f,"mail"=>bat?.52f:.34f,_=>.16f
            };
            if(item.wear<1)return false;
            active.Release(item,point,direction*(bullet?2:4));
            return true;
        }

        float Jitter()=>noise.Next(-100,101)*.01f;
        void Noise(Vector3 p,AudioClip clip,float pitch,float gain)
        {
            int i=cursor++%channels.Length;
            var channel=channels[i];
            if(!channel)
            {
                var t=Node("Curb impact",transform);
                channel=channels[i]=t.gameObject.AddComponent<AudioSource>();
                channel.playOnAwake=false;
                channel.minDistance=3;channel.maxDistance=42;
                channel.spatialBlend=1;channel.dopplerLevel=0;
            }
            channel.transform.position=p;
            channel.pitch=pitch+.05f*Jitter();channel.volume=gain;
            channel.clip=clip;if(clip)channel.Play();
        }
        void Release(Item prop,Vector3 point,Vector3 blow)
        {
            if(prop.broken)return;
            prop.broken=true;prop.until=Time.time+210;
            if(prop.kind is "boards" or "post")fenceDirty=true;
            damaged.Add(prop);
            foreach(var c in prop.contacts)c.enabled=false;
            if(prop.originals!=null)foreach(var r in prop.originals)r.enabled=false;
            if(prop.kind=="pane")
            {
                Glass(prop,point,blow);
                prop.site.gameObject.SetActive(false);
                return;
            }
            var p=prop.site.position;
            var rot=prop.site.rotation;
            Vector3 scale=prop.site.localScale;
            prop.site.gameObject.SetActive(false);
            if(prop.fixture)prop.fixture.gameObject.SetActive(false);
            if(prop.kind=="lamp")DayNight.StreetFixtureDown(true);
            float speed=blow.magnitude;
            Vector3 drive=blow.normalized;
            float loud=Mathf.Lerp(.48f,.95f,Mathf.InverseLerp(2,17,speed));
            switch(prop.kind)
            {
                case "post":case "boards":case "mail":Noise(point,timber,.78f,loud);break;
                case "bin":case "smCan":case "service bin":case "refuse cart":case "cartons":case "course marker":
                    Noise(point,rattle,.81f,loud);break;
                case "wood fence":Noise(point,timber,.81f,loud);break;
                default:Noise(point,metal,.65f,loud);break;
            }

            if(prop.mass>0)
            {
                if(!ScatterYard(prop,point,blow))ReleaseMounted(prop,point,blow);
                return;
            }

            // The body transform stays at the Blender pivot. The inertia
            // tensor and centre of mass come from each actual piece's bounds.
            Rigidbody Loose(string model,Vector3 position,Quaternion pose,Vector3 s,
                             float mass,float share,float lift,float spin)
            {
                var body=Node("Loose "+model,transform);
                body.SetPositionAndRotation(position,pose);
                var visible=Node(model,body);visible.localScale=s;
                Visual(model,visible);
                // Keep released pieces out of the chassis/steering broadphase.
                // They still collide with paving and masonry under PhysX.
                body.gameObject.layer=2;
                void Shape(Vector3 centre,Vector3 size)
                {
                    var collider=body.gameObject.AddComponent<BoxCollider>();
                    collider.center=Vector3.Scale(centre,s);
                    collider.size=Vector3.Scale(size,s);
                    collider.excludeLayers=~1;
                }
                if(model=="lamp")
                {
                    Shape(new Vector3(0,3.3f,0),new Vector3(.198f,6.65f,.198f));
                    Shape(new Vector3(0,7.19f,-1.34f),new Vector3(.357f,.27f,2.77f));
                }
                else if(model=="stop")
                {
                    Shape(new Vector3(0,1.3f,0),new Vector3(.072f,2.64f,.058f));
                    Shape(new Vector3(0,2.43f,-.05f),new Vector3(.754f,.759f,.04f));
                }
                else if(model=="mail")
                {
                    Shape(new Vector3(0,.52f,0),new Vector3(.118f,1.075f,.118f));
                    Shape(new Vector3(0,1.17f,0),new Vector3(.262f,.31f,.52f));
                }
                else
                {
                    Bounds bounds=kit[model].mesh.bounds;
                    Shape(bounds.center,Vector3.Max(bounds.size,new Vector3(.021f,.034f,.028f)));
                }
                var rb=body.gameObject.AddComponent<Rigidbody>();
                rb.mass=mass;rb.angularDamping=.86f;rb.linearDamping=.22f;
                rb.maxDepenetrationVelocity=2.2f;
                rb.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
                rb.interpolation=RigidbodyInterpolation.Interpolate;
                rb.linearVelocity=drive*Mathf.Min(10,speed*share)+Vector3.up*lift;
                var lever=Vector3.ClampMagnitude(point-rb.worldCenterOfMass,1.3f);
                var torque=Vector3.Cross(lever,drive);
                rb.angularVelocity=Vector3.ClampMagnitude((torque+.29f*new Vector3(Jitter(),Jitter(),Jitter()))*spin,7);
                prop.pieces.Add(rb);
                return rb;
            }
            Vector3 origin=p+Vector3.up*.14f;
            switch(prop.kind)
            {
                case "boards":
                    for(int i=0;i<3;i++)
                        Loose("split"+i,origin,rot,scale,8,.35f+Jitter()*.1f,.72f+.4f*Jitter(),5);
                    foreach(float y in new[]{-.24f,-1.29f})
                        Loose("rail",p+rot*Vector3.Scale(new Vector3(0,y,0),scale),rot,scale,3,.43f,1.23f,7);
                    for(int i=0;i<5;i++)
                        Loose("splinter",point,Quaternion.Euler(30*Jitter(),90*Jitter(),28*Jitter()),
                            Vector3.one*(.58f+.4f*Jitter()),.063f,.18f+Jitter()*.14f,2.7f+Jitter(),12);
                    break;
                case "bin":
                    Loose("bin",p+Vector3.up*.027f,rot,scale,16,.63f,1.32f,7);
                    Loose("lid",p+Vector3.up*.036f,rot,scale,1.45f,.37f,2.93f,11);
                    break;
                case "lamp":
                    var lamp=Loose("lamp",p+Vector3.up*.054f,rot,scale,prop.Mass,.11f,.22f,0);
                    // The foot shears first. The upper arm takes longer to move.
                    lamp.angularVelocity=Vector3.Cross(drive,Vector3.up)*Mathf.Clamp(speed*.084f,.65f,1.58f);
                    break;
                default:
                    Loose(prop.kind,origin,rot,scale,prop.Mass,prop.kind=="gate"?.2f:.39f,
                        Mathf.Min(1.46f,.125f*speed),5);
                    break;
            }
            if(Probe.Active)Debug.Log($"ABQ STREET RELEASE {prop.kind} point={point:F2} speed={speed:F2} pieces={prop.pieces.Count}");
        }

        readonly MesaGlassBurst[] bursts=new MesaGlassBurst[4];
        // A template owns mutable animation buffers. Simultaneous impacts on
        // equal-sized windows therefore need one copy per active burst slot.
        readonly Dictionary<(int slot,Vector3 size),MesaGlassBurst.Template> templates=new();
        int nextBurst;
        MesaGlassBurst.Template Fracture(int slot,Vector3 size)
        {
            if(templates.TryGetValue((slot,size),out var cached))return cached;
            // Stagger the internal vertices and alternate diagonals. The edge
            // vertices stay on their frame so the unbroken panel fits exactly.
            int columns=Mathf.CeilToInt(Mathf.Sqrt(25*size.x/size.y));
            int rows=Mathf.CeilToInt(25f/columns),stride=columns+1;
            int count=stride*(rows+1);
            var points=new List<Vector3>(count);
            var uv=new Vector2[count];
            var normals=new Vector3[count];
            var indices=new int[columns*rows*6];
            var rng=new System.Random(18427+slot*191+columns*31+rows);
            float Offset(int i,int last)=>i==0 || i==last?0:((float)rng.NextDouble()-.5f)*.42f;
            for(int y=0;y<=rows;y++)
            for(int x=0;x<=columns;x++)
            {
                var p=new Vector2((x+Offset(x,columns))/columns,(y+Offset(y,rows))/rows);
                int i=points.Count;
                points.Add(new Vector3((p.x-.5f)*size.x,(p.y-.5f)*size.y,0));
                uv[i]=p;normals[i]=Vector3.back;
                if(x==columns || y==rows)continue;
                int a=i,b=i+stride,c=b+1,d=i+1,k=6*(y*columns+x);
                if(rng.Next(2)==0)(a,b,c,d)=(b,c,d,a);
                indices[k]=a;indices[k+1]=b;indices[k+2]=c;
                indices[k+3]=a;indices[k+4]=c;indices[k+5]=d;
            }
            return templates[(slot,size)]=new MesaGlassBurst.Template(points,indices,new int[indices.Length/3],
                0,normals,uv,true);
        }
        void Glass(Item item,Vector3 point,Vector3 velocity)
        {
            int slot=nextBurst++%bursts.Length;
            if(!bursts[slot])bursts[slot]=MesaGlassBurst.Make();
            if(!chime)chime=MesaGlassBurst.MakeChime();
            var shape=Fracture(slot,item.size);
            bursts[slot].Launch(shape,item.site,item.pane,point,velocity,Vector3.ClampMagnitude(velocity*.12f,2),chime);
        }
        void InstallStore(SportsDoors shop)
        {
            // Sports/store.py authors two continuous panes and a transom.
            // Follow every real mullion and horizontal rail, preserving the
            // unbroken siblings, steel frame, brick plinth and sliding leaves.
            var shell=shop.transform.Find("Shell Glass")?.GetComponent<MeshRenderer>();
            var contacts=shop.transform.Find("Contacts");
            if(!shell || !contacts)return;
            var old=new List<BoxCollider>();
            foreach(var box in contacts.GetComponents<BoxCollider>())
                if(Mathf.Abs(box.size.z-.16f)<.001f && Mathf.Abs(box.center.z)<.05f &&
                   (Mathf.Abs(box.size.x-13.8f)<.001f || Mathf.Abs(box.size.x-1.66f)<.001f))old.Add(box);
            if(old.Count!=4){Debug.LogError($"Sports store window layout changed ({old.Count}).");return;}
            var root=Node("Storefront panes",shop.transform);
            void Panel(float x,float low,float high,float width,float depth)
            {
                var anchor=Node("Storefront pane",root);
                anchor.localPosition=new Vector3(x,(low+high)*.5f,depth);
                var site=new Item("pane",anchor);
                var surface=Node("Safety glass",anchor);
                surface.localScale=new Vector3(width,high-low,1);
                var renderer=site.pane=Visual("pane",surface);
                renderer.sharedMaterial=shell.sharedMaterial;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                site.size=new Vector3(width,high-low,.078f);
                Hull(site,Vector3.zero,site.size);
            }
            for(int sign=-1;sign<=1;sign+=2)
            {
                for(int i=0;i<8;i++)
                {
                    float x=sign*(4.25f+1.70f*i);
                    Panel(x,.835f,2.99f,1.69f,.035f);
                    Panel(x,2.99f,3.974f,1.69f,.035f);
                }
                Panel(2.52f*sign,.14f,3,1.66f,.04f);
                Panel(.85f*sign,3.07f,3.94f,1.7f,0);
                Panel(2.55f*sign,3.07f,3.94f,1.7f,0);
            }
            foreach(var box in old)box.enabled=false;
            shell.enabled=false;
        }
    }
}
