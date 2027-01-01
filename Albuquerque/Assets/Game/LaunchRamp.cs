using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    // The exported surface, physical deck and contact solver share 0.5 m spans.
    // Positions refer to the entry seam. The separated service lane leads back
    // to the start, clear of the landing line and public traffic.
    internal sealed class LaunchRamp
    {
        internal const float Base=-.04f,Length=20,Half=2.7f;
        const float Step=.5f;
        internal readonly struct Site
        {
            internal readonly string Name;
            internal readonly float Start,Z,Gain,Last;
            internal float End=>Start+Length;
            internal Site(string name,float x,float z,float gain,float last)
            {Name=name;Start=x;Z=z;Gain=gain;Last=last;}
            internal Vector3 World(float x=0,float z=0)=>new(Start+x,Base,Z+z);
            internal float Rise(float x)=>Gain*(x<10?.017f*x*x:.34f*(x-5));
            // Preserve a half-millimetre tolerance at the distant strip edges.
            internal bool Covers(Vector3 p)=>p.x>=Start && p.x<=End && Mathf.Abs(p.z-Z)<=Half+.0005f;
        }

        internal static readonly Site[] Sites={
            new("Прыжок · Бетонный завод",Street.LaunchStart,Street.LaunchZ,1,38.415f),
            new("Прыжок · Кабельный двор",-1760,-1833,.841f,36.025f),
            new("Прыжок · Терминал",-5856,-3888,1.077f,44.795f),
            new("Прыжок · Товарная станция",-11858,-7933,1.146f,55.375f)
        };
        // Map sectors do not overlap even with the longest approaches included.
        internal static int Region(float x)=>x>0?0:x> -3700?1:x> -8500?2:3;
        internal static Vector2 Entry(int index)
        {
            var s=Sites[index];
            return new Vector2(s.Start-251,s.Z);
        }
        internal static bool IsDeck(Vector3 p)=>Sites[Region(p.x)].Covers(p);
        internal static bool OnPad(Vector3 p)
        {
            int id=Region(p.x);
            var site=Sites[id];
            float x=p.x-site.Start;
            if(x< -278 || x>263)return false;
            float z=p.z-site.Z;
            if(z< -10.7f || z>26.8f)return false;
            if(z< -6.8f)return x>=16 && x<=242;
            if(z<=6.8f || z>=9.3f && z<=17.7f)return true;
            if(z<9.3f)return x<=-224 || x>=188 || x>=-14 && x<=57;
            return id!=0 && (Mathf.Abs(x+251)<=27-(z-17.7f)*1.097f || Mathf.Abs(x-222)<=27-(z-17.7f)*1.097f);
        }

        internal static bool Surface(Vector3 p,out float height,out Vector3 uphill)
        {
            var site=Sites[Region(p.x)];
            if(!site.Covers(p)){height=0;uphill=Vector3.zero;return false;}
            float run=p.x-site.Start;
            float a=Mathf.Floor(run/Step)*Step;
            float rise=site.Rise(a),grade=(site.Rise(a+Step)-rise)/Step;
            height=Base+rise+(run-a)*grade;
            uphill=new Vector3(grade,0,0);
            return true;
        }

        internal static bool ApproachingWall(Vector3 from,Vector3 to)
        {
            var site=Sites[Region(from.x)];
            if(from.x>site.End && to.x<from.x && from.y<Base+site.Rise(Length)-.18f)return true;
            float side=Mathf.Abs(from.z-site.Z);
            return side>Half+.0005f && Mathf.Abs(to.z-site.Z)<side &&
                from.y+.18f<Base+site.Rise(Mathf.Clamp(from.x-site.Start,0,Length));
        }

        internal static float Overhang(Vector3 p,Quaternion heading,float halfBase,float speed)
        {
            var site=Sites[Region(p.x)];
            float span=halfBase*Mathf.Abs((heading*Vector3.forward).x);
            if(span<.3f || p.x<=site.End-span)return 0;
            float over=Mathf.SmoothStep(0,1,1-(site.End-p.x)/span);
            return .09f*over*(1-Mathf.SmoothStep(0,1,Mathf.Abs(speed)/6));
        }

        // The front axle can be airborne while the underside still rests on
        // the lip. Resolve contact in the vertical plane normal to that edge.
        // A point-only ballistic fall would put the rear inside the ramp.
        internal struct Edge
        {
            Vector3 outward;
            readonly int region;
            float angle,angularSpeed,settle;

            internal Edge(Vector3 point,Vector3 grade,float sag,float span)
            {
                region=Region(point.x);
                var site=Sites[region];
                outward=point.x>site.End?Vector3.right:Vector3.forward*Mathf.Sign(point.z-site.Z);
                settle=outward.x>0?sag:0;
                angle=-Mathf.Atan(Vector3.Dot(outward,grade)-settle/Mathf.Max(.3f,span));
                angularSpeed=0;
            }

            internal bool Support(ref Vector3 point,ref Vector3 velocity,ref float vertical,
                Quaternion rotation,float length,float width,float dt,float gravity,out Vector3 slope)
            {
                slope=default;
                if(outward==Vector3.zero)return false;
                var site=Sites[region];
                float d=outward.x>0?point.x-site.End:outward.z*(point.z-(site.Z+Half*outward.z));
                float reach=Mathf.Abs(Vector3.Dot(rotation*Vector3.forward,outward))*length+
                            Mathf.Abs(Vector3.Dot(rotation*Vector3.right,outward))*width;
                if(d>=reach || point.x>site.End+length+width)
                {
                    outward=Vector3.zero;
                    return false;
                }

                float run=Mathf.Clamp(point.x-site.Start,0,Length);
                float height=Base+site.Rise(run)-settle*(1-Mathf.SmoothStep(0,1,d/reach*2));
                float grade=outward.x>0?0:site.Gain*Mathf.Min(.34f,.034f*run);
                // At speed the free trajectory already clears the obstacle.
                // Let the axle plane follow it without imparting any impulse.
                if(Vector3.Dot(velocity,outward)>=6f && d>0)
                {
                    slope=Vector3.right*grade+outward*((point.y-height)/d);
                    return true;
                }
                // Torque increases with overhang. Limit the tip by available
                // drop on the low flanks so the leading end clears the road.
                float limit=Mathf.Min(.70f,Mathf.Atan(Mathf.Max(.12f,height-Base)/(2*reach)));
                angularSpeed=Mathf.Min(1.7f,angularSpeed+gravity*(.24f+d)*dt/(reach*reach/3));
                angle=Mathf.Min(limit,angle+dt*angularSpeed);
                float sn=Mathf.Sin(angle),cs=Mathf.Cos(angle);
                slope=Vector3.right*grade-outward*(sn/cs);
                float gap=d*sn+(point.y-height)*cs;
                if(gap>=0)return true;

                // Before tipping past horizontal the rear wheels support the
                // car. Afterwards the contact reaction pushes it clear of the
                // wall. Preserve tangential momentum, including a fast launch.
                Vector3 normal=sn>0?outward*sn+Vector3.up*cs:Vector3.up/cs;
                point-=normal*gap;
                float closing=Vector3.Dot(velocity,outward)*sn+(vertical-grade*velocity.x)*cs;
                if(angle<limit)closing+=angularSpeed*d/cs;
                if(closing<0)
                {
                    velocity-=outward*(closing*Mathf.Max(0,sn));
                    vertical-=closing*normal.y;
                }
                return true;
            }
        }

        readonly MeshCollider[] decks=new MeshCollider[Sites.Length];
        readonly ViewBand[] bands=new ViewBand[Sites.Length];
        Vector3 lastEye=new(0,2000,0);
        internal bool IsDeckCollider(Collider surface,Vector3 from)=>decks[Region(from.x)]==surface;

        sealed class ViewBand
        {
            internal Transform site;
            internal MeshRenderer core,far;
            internal readonly List<Renderer> near=new();
            internal readonly List<Renderer> props=new();
            internal int state=-1;
            internal void Select(Vector3 eye)
            {
                var off=eye-site.position-Vector3.right*24;
                float d=off.sqrMagnitude;
                int next=d< (state==0?215*215:186*186)?0:d<(state<=1?430*430:386*386)?1:2;
                if(state==next)return;
                state=next;
                if(far){core.enabled=state<2;far.enabled=state>=2;}
                foreach(var renderer in near)renderer.forceRenderingOff=state!=0;
                foreach(var renderer in props)renderer.forceRenderingOff=state==2;
            }
        }

        internal void UpdateVisibility(Camera view)
        {
            var eye=view.transform.position;
            if((eye-lastEye).sqrMagnitude<25)return;
            lastEye=eye;
            foreach(var group in bands)group.Select(eye);
        }

        internal static MeshCollider Shape(Transform root,StreetSet set,string key,string title)
        {
            var go=new GameObject(title);
            go.transform.SetParent(root,false);
            var col=go.AddComponent<MeshCollider>();
            col.sharedMesh=set["Collision_"+key].mesh;
            return col;
        }

        // All meshes, lighting sockets and physics proxies come from Course.abqset.
        // No local copies of the shared meshes or HDRP materials are allocated.
        internal LaunchRamp(Transform parent,StreetDamage damage=null)
        {
            var set=StreetSet.Load("Course");
            for(int i=0;i<Sites.Length;i++)
            {
                var site=Sites[i];
                var root=new GameObject(site.Name).transform;
                root.SetParent(parent,false);
                root.localPosition=site.World();
                if(Mathf.Abs(set.Point("Lip"+i).Centre.y-site.Rise(Length))>.0005f ||
                   Mathf.Abs(set.Point("Clear"+i).Centre.x-site.Last)>.0005f)
                    throw new System.IO.InvalidDataException("Stale course export at "+site.Name);
                var band=bands[i]=new ViewBand{site=root};
                set.Place("Apron",root,shadows:false);
                if(i!=0)set.Place("Links",root,shadows:false);
                set.Place("Deck"+i,root);
                band.near.Add(set.Place("Rivets"+i,root));
                band.core=set.Place("Cargo"+i,root);
                if(set.Has("Far"+i))band.far=set.Place("Far"+i,root);
                band.near.Add(set.Place("Detail"+i,root));
                decks[i]=Shape(root,set,"Deck"+i,"Launch ramp deck");
                if(set.Has("Collision_Cargo"+i))Shape(root,set,"Cargo"+i,"Course obstacle "+i);
                string prefix="S"+i+"_";
                foreach(var d in set.proxies)
                {
                    if(d.key.StartsWith("Pad",System.StringComparison.Ordinal) ||
                       d.key.StartsWith(prefix,System.StringComparison.Ordinal) ||
                       i!=0 && d.key.StartsWith("Link",System.StringComparison.Ordinal))
                        StreetSet.Solid(d,root);
                }
                string exclusive="Only"+i+"_";
                foreach(var marker in set.points)
                {
                    if(!marker.key.StartsWith("Both_",System.StringComparison.Ordinal) &&
                       !marker.key.StartsWith(exclusive,System.StringComparison.Ordinal))continue;
                    var id=marker.key.Split('_')[1];
                    var prop=Furniture(set,root,damage,id,marker.Centre,marker.yaw);
                    band.props.Add(prop);
                }
                band.Select(Vector3.zero);
            }
        }

        internal static MeshRenderer Furniture(StreetSet set,Transform root,StreetDamage damage,string key,Vector3 position,float yaw)
        {
            var renderer=set.Place(key,root,position,yaw);
            string proxy="Prop_"+key;
            foreach(var shape in set.proxies)
            {
                if(shape.key!=proxy)continue;
                if(damage)damage.MountTrial(renderer,shape);
                else StreetSet.Solid(shape,renderer.transform);
                return renderer;
            }
            throw new System.IO.InvalidDataException("Missing physical course prop "+key);
        }
    }

    internal sealed partial class StreetDamage
    {
        internal void MountTrial(MeshRenderer surface,StreetSet.Datum shape)
        {
            string key=surface.name;
            bool small=key.StartsWith("Cone",System.StringComparison.Ordinal) || key=="Drum";
            bool panel=key.StartsWith("Board",System.StringComparison.Ordinal);
            var item=small?Mounted("course marker",surface.transform,key=="Drum"?6:2,.36f,.61f,6.6f):
                panel?Mounted("course barrier",surface.transform,24,1.51f,.54f,3.98f):
                key=="Radar"?Mounted("radar",surface.transform,69,4.2f,.37f,2.1f):
                Mounted("distance sign",surface.transform,8,.66f,.62f,5.2f);
            item.originals=new Renderer[]{surface};
            Hull(item,shape.Centre,shape.Size);
        }
    }
}
