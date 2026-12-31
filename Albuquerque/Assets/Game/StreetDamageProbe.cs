using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace ABQ
{
    internal sealed partial class StreetDamage
    {
        internal void VerifySiting(System.Action<bool,string> check)
        {
            if(!Probe.Active)return;
            Physics.SyncTransforms();
            var district=Resources.Load<TextAsset>("Piermont");
            try
            {
                // Sample the original surface IDs. The suspension API deliberately
                // treats both asphalt (1) and sidewalks (2) as paved surfaces.
                var bytes=district.GetData<byte>();
                const int extent=PiermontDistrict.Extent, width=extent*4+1;
                int Surface(Vector3 point)
                {
                    int x=Mathf.RoundToInt((point.x+extent)*2),z=Mathf.RoundToInt((point.z+extent)*2);
                    return bytes[12+width*width*sizeof(float)+z*width+x];
                }
                int stops=0,bins=0,mail=0,lamps=0,gates=0;
                foreach(var pair in lookup)
                {
                    var item=pair.Value;
                    if(item.originals!=null || pair.Key!=item.contacts[0])continue;
                    Vector2 footprint;
                    switch(item.kind)
                    {
                        case "stop":stops++;footprint=new(.415f,.075f);break;
                        case "bin":bins++;footprint=new(.375f,.466f);break;
                        case "mail":mail++;footprint=new(.15f,.28f);break;
                        case "lamp":lamps++;footprint=new(.16f,.16f);break;
                        case "gate":gates++;footprint=new(.055f,.96f);break;
                        default:continue;
                    }
                    var t=item.site;
                    var p=t.position;
                    string label=item.kind+" at "+p.ToString("F2");
                    float grade=float.NegativeInfinity;
                    foreach(var hit in Physics.RaycastAll(p+Vector3.up*2,Vector3.down,5,1,QueryTriggerInteraction.Ignore))
                        if(hit.collider.TryGetComponent<PiermontGround>(out _))grade=Mathf.Max(grade,hit.point.y);
                    check(Mathf.Abs(p.y-grade)<.04f,"on actual ground "+label);
                    bool offLane=true;
                    for(int i=-1;i<=1;i++)
                        for(int j=-1;j<=1;j++)
                            offLane&=Surface(p+t.right*(i*footprint.x)+t.forward*(j*footprint.y))!=1;
                    check(offLane,"entirely clear of asphalt "+label);
                    if(item.kind=="stop")
                        check(Surface(p)==2 && Surface(p-t.right*2)==1,"sign faces approaching traffic on right curb "+label);
                }
                check(stops==2 && bins==7 && mail==2 && lamps==1 && gates==1,"all 13 roadside placements verified");
            }
            finally{Resources.UnloadAsset(district);}
        }

        internal void VerifyDamage(Walk player,System.Action<bool,string> check)
        {
            if(!Probe.Active)return;
            if(!windows)
            {
                var store=FindAnyObjectByType<SportsDoors>();
                if(store){InstallStore(store);windows=true;}
            }
            Physics.SyncTransforms();
            int panes=0,broken=0,original=0;
            Item sample=null,bikeTarget=null;
            foreach(var pair in lookup)
            {
                if(pair.Key.gameObject.layer!=0)continue;
                var item=pair.Value;
                if(item.broken)
                {
                    if(!pair.Key.enabled)broken++;
                    foreach(var piece in item.pieces)
                        check(piece && !piece.isKinematic && piece.linearVelocity.sqrMagnitude>0,"active physical piece "+item.kind);
                }
                if(item.kind=="mail" && item.originals!=null)original=item.originals.Length;
                if(item.kind=="stop" && !item.broken)bikeTarget=item;
                if(item.kind=="pane" && item.site.GetComponentInParent<SportsDoors>())
                {
                    panes++;
                    if(item.size.y>2 && item.size.x>1.68f)sample=item;
                }
            }
            check(planks.Count==359 && posts.Count==376 && original>=5,"all timber panels and original driveway mailbox bound");
            check(panes==38 && sample!=null,"38 individually breakable display windows");
            check(broken>=5,"real vehicle strikes removed original obstacles");
            if(sample!=null)
            {
                var ray=new Ray(sample.site.position+Vector3.back*2,Vector3.forward);
                bool hit=Physics.Raycast(ray,out var shot,3,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore);
                check(hit && Hand(shot.collider,shot.point,ray.direction,true,false) && sample.broken &&
                    !sample.site.gameObject.activeSelf && !sample.contacts[0].enabled,"bullet traverses shattered display bay");
                var shape=Fracture(0,sample.size);
                check(shape.Centers.Length==48 && shape==Fracture(0,sample.size) && shape!=Fracture(1,sample.size),
                    "48 independent glass fragments with per-burst buffers");
            }
            if(bikeTarget!=null)
            {
                var location=bikeTarget.site.position+Vector3.up;
                bool first=Bike(bikeTarget.contacts[0],location,-Vector3.forward,Vector3.forward*8);
                bool other=Bike(bikeTarget.contacts[2],location,-Vector3.forward,Vector3.forward*8);
                check(first && other && bikeTarget.pieces.Count==1,"one yielding bike strike across both sign colliders");
            }
            else check(false,"second sign available for bike contact");

            VerifyLegacy(player,check);
            var panel=planks[0];
            float speed=15;
            var car=player.Vehicles[0];
            var point=panel.site.position-Vector3.up;
            car.ImpactFixture(point-panel.site.forward*4,speed);
            car.Root.rotation=panel.site.rotation;
            bool yielded=Yield(panel.contacts[0],point,-panel.site.forward,car);
            RefreshFence();
            check(boardCount==planks.Count-1 && postCount==posts.Count,"only destroyed panel removed from fence instances");
            check(yielded && panel.pieces.Count==10 && panel.broken && car.Speed<speed &&
                car.Speed>speed*.75f,"wood splinters and carries away momentum");
            Debug.Log($"ABQ STREET CHECK boards={planks.Count} posts={posts.Count} panes={panes} detached={broken} mailboxViews={original}");
        }

        internal void VerifyRecovery(System.Action<bool,string> check)
        {
            if(!Probe.Active)return;
            foreach(var item in damaged)
            {
                Restore(item);
                foreach(var collider in item.contacts)
                    check(collider && collider.enabled && collider.gameObject.activeInHierarchy,"restored "+item.kind);
            }
            damaged.Clear();
            RefreshFence();
            check(boardCount==planks.Count && postCount==posts.Count,"all fence instances recovered");
        }
        internal Transform TestRack()=>yardObjects.Find(p=>p.kind=="Rack")?.site;
        internal bool BrokenAt(string kind,Vector3 at)
        {
            foreach(var item in damaged)
                if(item.kind==kind && Vector3.ProjectOnPlane(item.site.position-at,Vector3.up).sqrMagnitude<.1f)return true;
            return false;
        }
    }

    public sealed partial class Probe
    {
        IEnumerator TestStreetDamage()
        {
            var damage=FindAnyObjectByType<StreetDamage>();
            var car=walker.Vehicles[0];
            walker.Vehicles[1].ImpactFixture(new Vector3(-3600,0,-4100),0);
            if(!damage){Check(false,"street system active");yield break;}
            var camera=walker.view;
            IEnumerator View(string title,Vector3 eye,Vector3 target)
            {
                walker.Sky.Advance(830,eye,1);
                camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
                camera.fieldOfView=50;
                HDCamera.GetOrCreate(camera).Reset();
                car.World.UpdateDistricts(camera,eye,false,false);
                yield return CaptureActualCamera(title);
            }
            IEnumerator Photo(string title)=>View(title,new Vector3(23,2.38f,-24.3f),new Vector3(16,1.26f,-16.37f));
            IEnumerator Approach(string title,Vector3 eye,Vector3 aim)
            {
                eye.y=Street.Height(eye)+1.55f;
                aim.y=Street.Height(aim)+1.55f;
                yield return View(title,eye,aim);
            }
            car.ImpactFixture(new Vector3(-3600,0,-4200),0);
            damage.VerifySiting(Check);
            yield return Approach("StreetStopSouth",new Vector3(15,0,-43),new Vector3(16.6f,0,-32.25f));
            yield return Approach("StreetStopNorth",new Vector3(226.5f,0,222),new Vector3(225,0,211.8f));
            Vector3 market=FuelStations.CentreAt(0),lot=CityBuildings.CarWashCentre;
            Vector3 stand=CityBuildings.LosPollosCentre;
            IEnumerator Market(string label)=>View(label,market+new Vector3(7.84f,1.66f,1.36f),market+new Vector3(8.81f,1.92f,7.28f));
            IEnumerator Wash(string label)=>View(label,lot+new Vector3(-39.3f,1.73f,-24.12f),lot+new Vector3(-36.05f,1.41f,-17.95f));
            IEnumerator Parking(string label)=>View(label,stand+new Vector3(-5.4f,1.46f,-12.1f),stand+new Vector3(0,1.28f,-7.42f));
            yield return Market("MarketBefore");
            yield return Wash("WashBefore");
            yield return Parking("ParkingBefore");
            var rack=damage.TestRack();
            IEnumerator Tires(string label)=>View(label,rack.TransformPoint(2.5f,2.4f,-6.8f),rack.TransformPoint(0,1.05f,.4f));
            if(rack)yield return Tires("TiresBefore");
            yield return Photo("StreetBefore");
            foreach(var goal in new[]{
                ("lamp",14.095f,-16.18f),("bin",18.81f,-17.04f),
                ("stop",18.56f,-32.25f),("mail",-9.16f,-30.62f),("mail",10.76f,-15.29f)})
            {
                var (label,x,z)=goal;
                Vector3 target=new(x,0,z),dir=z<-25?Vector3.back:Vector3.forward;
                car.ImpactFixture(target-dir*6,14);
                car.Root.rotation=Quaternion.LookRotation(dir);
                Physics.SyncTransforms();
                for(int i=0;i<42 && !damage.BrokenAt(label,target);i++)car.Coast(1f/120);
                bool free=damage.BrokenAt(label,target) && !car.Slide.Active && car.Speed>8;
                Debug.Log($"ABQ STREET APPROACH {label} {x} speed={car.Speed:F2} at={car.Position:F2} released={free}");
                Check(free,"moving chassis breaks through "+label+" at "+x);
            }
            damage.VerifyDamage(walker,Check);
            car.ImpactFixture(new Vector3(-3600,0,-4200),0);
            if(rack)yield return Tires("TiresImpact");
            yield return new WaitForSeconds(.66f);
            yield return Photo("StreetImpact");
            yield return new WaitForSeconds(2f);
            yield return Photo("StreetAfter");
            yield return Market("MarketBroken");
            yield return Wash("WashAfter");
            yield return Parking("ParkingAfter");
            if(rack)yield return Tires("TiresAfter");
            damage.VerifyRecovery(Check);
            yield return null;
            foreach(var target in new[]{lot+new Vector3(-36.05f,0,-17.95f),stand+new Vector3(1.28f,0,-7.42f)})
            {
                string kind=target.x>0?"one way":"parking sign";
                car.ImpactFixture(target-Vector3.forward*6,14);
                car.Root.rotation=Quaternion.identity;
                Physics.SyncTransforms();
                for(int i=0;i<48 && !damage.BrokenAt(kind,target);i++)car.Coast(1f/120);
                Check(damage.BrokenAt(kind,target) && !car.Slide.Active && car.Speed>8,
                    "driving into an existing sign releases the original pole at "+target+" speed "+car.Speed);
            }
            damage.VerifyRecovery(Check);
        }
    }
}
