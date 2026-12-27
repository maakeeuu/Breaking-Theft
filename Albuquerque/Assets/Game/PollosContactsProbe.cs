using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    public sealed partial class Probe
    {
        bool PFloor(Vector3 estimate,out Vector3 p)
        {
            p=estimate;var hits=Physics.RaycastAll(estimate+Vector3.up*.29f,Vector3.down,.96f,1,QueryTriggerInteraction.Ignore);
            foreach(var h in hits.OrderBy(h=>h.distance))if(h.normal.y>.84f&&!h.collider.transform.IsChildOf(transform)){p=h.point;return true;}return false;
        }
        bool PStand(Vector3 estimate,out Vector3 p)
        {
            if(!PFloor(estimate,out p))return false;
            float r=pollosBody.radius;
            return !Physics.OverlapCapsule(p+Vector3.up*(r+.048f),p+Vector3.up*(pollosBody.height-r+.025f),r-.024f,1,QueryTriggerInteraction.Ignore).Any(c=>!c.transform.IsChildOf(transform));
        }
        IEnumerator PHinges(SaulOfficeDoor[] doors)
        {
            yield return PF6(4);var motion=GetComponent<WalterMotion>();int passed=0;
            foreach(var d in doors.OrderBy(x=>x.DoorId)){
                var c=d.ClosedCenter;var along=c-d.transform.position;along.y=0;along.Normalize();
                var n=Vector3.Cross(Vector3.up,along).normalized;
                bool Endpoint(Vector3 side,out Vector3 at)
                {
                    foreach(float dist in new[]{1.16f,1.04f,.91f,.8f,.68f}){
                        if(!PStand(c+side*dist,out at))continue;
                        var r=pollosBody.radius*.84f;
                        if(!Physics.CapsuleCastAll(at+Vector3.up*(r+.055f),at+Vector3.up*(pollosBody.height-r-.03f),r,-side,dist-.07f,1,QueryTriggerInteraction.Ignore).Any(h=>!h.collider.transform.IsChildOf(d.transform)&&!h.collider.transform.IsChildOf(transform)&&Mathf.Abs(h.normal.y)<.69f))return true;
                    }
                    at=default;return false;
                }
                bool side1=Endpoint(n,out var a),side2=Endpoint(-n,out var b);Check(side1&&side2,"Pollos BOTH usable approach sides "+d.DoorId+" "+side1+"/"+side2);
                if(!side1||!side2)continue;
                int index=0;
                foreach(float sign in new[]{1f,-1f}){
                    var from=index==0?a:b;var end=index==0?b:a;index++;
                    yield return Place(from.x,from.z,0,from.y);yield return Hold(Vector2.zero,.35f);
                    bool started=Mathf.Abs(d.Angle)<1;float min=d.Angle,max=min,hand=0;
                    var contact=c+Vector3.up;var raySide=n*sign;
                    bool solid=Physics.RaycastAll(contact+raySide*.37f,-raySide,.75f,1,QueryTriggerInteraction.Ignore).Any(h=>h.collider.transform.IsChildOf(d.transform));
                    walker.TestGait=GroundGait.Walk;
                    yield return PWalk(end,d.DoorId+" side="+sign,false,()=>{min=Mathf.Min(min,d.Angle);max=Mathf.Max(max,d.Angle);if(motion)hand=Mathf.Max(hand,motion.Reach);});
                    bool ok=started&&solid&&pollosArrived&&Vector3.Dot(transform.position-c,-raySide)>.3f&&(sign>0?-min:max)>27f;
                    Check(ok,$"Pollos physical leaf {d.DoorId} side={sign} closed={started} latched-solid={solid} angle={min:F2}..{max:F2} reach={hand:F3}");
                    if(ok)passed++;
                    // Clear the swing only after the actual traversal measurement.
                    var clear=PW(0,-.05f,-11f);
                    yield return Place(clear.x,clear.z,0,clear.y);
                    float last=Mathf.Abs(d.Angle),rebound=0;bool returning=false;
                    for(float t=0;t<2.1f;t+=Step){yield return null;var cur=Mathf.Abs(d.Angle);if(cur<last-.025f)returning=true;if(returning)rebound=Mathf.Max(rebound,cur-last);last=cur;}
                    Check(last<.35f&&rebound<.35f,$"Pollos auto-return {d.DoorId} side={sign}, final={last:F3} max rebound={rebound:F3}");
                }
            }
            Check(passed==2*doors.Length,"Pollos crossed ALL physical leaves both sides, no unavailable/skipped endpoints: "+passed+"/"+(2*doors.Length));
        }
        static Vector3 PNormal(SaulOfficePane p){var s=p.Query.size;var n=s.x<=s.y&&s.x<=s.z?Vector3.right:s.z<=s.y?Vector3.forward:Vector3.up;return p.Query.transform.TransformDirection(n).normalized;}
        bool PQuery(SaulOfficePane p,Vector3 n,int mask,Collider expect,out RaycastHit hit)
        {
            Vector3 at=p.Query.transform.TransformPoint(p.Query.center);return Physics.Raycast(at+n*.13f,-n,out hit,.26f,mask,QueryTriggerInteraction.Ignore)&&hit.collider==expect;
        }
        IEnumerator PGlass(SaulOfficePane[] panes)
        {
            yield return PF6(4);yield return Hold(Vector2.zero,.35f);
            bool Live(Collider c)=>c&&c.enabled&&c.gameObject.activeInHierarchy;
            bool Visible(Renderer r)=>r&&r.enabled&&r.gameObject.activeInHierarchy;
            var usable=panes.All(p=>p.Query&&p.Movement&&p.Glass&&!p.IsBroken);
            Check(usable&&panes.Select(p=>p.Query).Distinct().Count()==panes.Length&&panes.Select(p=>p.Movement).Distinct().Count()==panes.Length&&panes.Select(p=>p.Glass).Distinct().Count()==panes.Length,"Pollos independent pane query/solid/render ownership count="+panes.Length);
            if(!usable)yield break;
            var fragile=new HashSet<Renderer>(panes.Select(p=>(Renderer)p.Glass).Concat(panes.SelectMany(p=>p.Lettering).Cast<Renderer>()));
            var frames=pollosSite.GetComponentsInChildren<Renderer>(false).Where(r=>Visible(r)&&!fragile.Contains(r)).ToArray();
            var fixedColl=pollosSite.GetComponentsInChildren<Collider>().Where(c=>Live(c)&&!panes.Any(p=>p.Query==c||p.Movement==c)).ToArray();
            var broken=new HashSet<SaulOfficePane>();
            bool Correct()=>panes.All(p=>p.IsBroken==broken.Contains(p)&&Live(p.Query)!=p.IsBroken&&Live(p.Movement)!=p.IsBroken&&Visible(p.Glass)!=p.IsBroken&&p.Lettering.All(r=>Visible(r)!=p.IsBroken))&&frames.All(Visible)&&fixedColl.All(Live);
            Physics.SyncTransforms();
            foreach(var p in panes){var n=PNormal(p);bool ok=true;foreach(float side in new[]{1f,-1f})ok&=PQuery(p,n*side,1,p.Movement,out _)&&PQuery(p,n*side,1<<Revolver.TargetLayer,p.Query,out _);
                Check(ok,"Pollos pre-hit BOTH actual physical/query faces "+p.Query.name);}
            // Real game input (with the genuine aim, muzzle, impact and ammo pipeline)
            // on a fixed exterior pane; the exhaustive pass below is a contact-sheet test, not fake reticle input.
            var wheel=walker.menu.Wheel;wheel.Begin();wheel.Point(Vector2.one*4);wheel.End(true);
            SaulOfficePane choice=null;Vector3 normal=default,stand=default;
            foreach(var p in panes.OrderByDescending(p=>p.Query.bounds.size.magnitude)){
                if(p.GetComponentInParent<SaulOfficeDoor>())continue;
                var point=p.Query.transform.TransformPoint(p.Query.center);
                foreach(var dir in new[]{PNormal(p),-PNormal(p)}){
                    var raw=point+dir*2.7f;raw.y=pollosSite.position.y+.12f;
                    if(!PStand(raw,out var f))continue;
                    bool approach=Physics.Raycast(f+Vector3.up*1.52f,(point-f-Vector3.up*1.52f).normalized,out var h,4f,1<<Revolver.TargetLayer,QueryTriggerInteraction.Ignore)&&h.collider==p.Query;
                    if(!approach)continue;choice=p;stand=f;normal=dir;break;
                }if(choice)break;
            }
            Check(choice,"Pollos accessible fixed pane for reticle test");
            if(choice){
                float yaw=Mathf.Atan2(-normal.x,-normal.z)*Mathf.Rad2Deg;
                yield return Place(stand.x,stand.z,yaw,stand.y);walker.SetOrbit(yaw,8,2.38f);walker.TestAim=true;yield return Hold(Vector2.zero,.70f);yield return GlassAmmo();
                yield return AimAtVisiblePoint(choice.Query.transform.TransformPoint(choice.Query.center),"Pollos player target "+choice.Query.name);
                if(centered){yield return PlayerFire(choice.Query.name);yield return Hold(Vector2.zero,.36f);}
                if(choice.IsBroken)broken.Add(choice);
                Check(choice.IsBroken&&Correct(),"Pollos player shot took only "+choice.Query.name+"; neighbours/frames preserved");
            }
            walker.TestAim=walker.TestFire=walker.TestReload=false;walker.TestLook=Vector2.zero;wheel.FreeHand();
            using(var handler=new SaulOfficeGlass()){
                foreach(var p in panes.OrderBy(x=>x.Query.name)){
                    if(broken.Contains(p))continue;var n=PNormal(p);if((broken.Count&1)==1)n=-n;
                    bool hit=PQuery(p,n,1<<Revolver.TargetLayer,p.Query,out var contact);
                    bool success=hit&&handler.TryBreak(contact,-n);if(success)broken.Add(p);
                    Check(success&&Correct(),"Pollos independent game contact; only intended glass removed: "+p.Query.name);
                    if(!success)continue;
                    if((broken.Count%8)==0)yield return null;
                }
                Check(broken.Count==panes.Length&&Correct(),"Pollos all distinct panes cleared; initial fixed frames/renderers/colliders still live: "+broken.Count+"/"+panes.Length);
            }
        }

        IEnumerator PSeats()
        {
            yield return PF6(4);var all=pollosSite.GetComponentsInChildren<PollosSeat>(true);
            Check(all.Length==22,"Pollos complete real seat inventory "+all.Length);
            string Kind(PollosSeat s)=>(s.name.IndexOf("BOOTH",StringComparison.OrdinalIgnoreCase)>=0||s.name.IndexOf("DINB",StringComparison.OrdinalIgnoreCase)>=0)?"booth":(s.name.IndexOf("OFFICE",StringComparison.OrdinalIgnoreCase)>=0||s.name.IndexOf("SVC_",StringComparison.OrdinalIgnoreCase)>=0)?"office":"chair";
            var groups=all.GroupBy(Kind).ToArray();
            Check(groups.Length==3,"Pollos real chairs, booths and office seats: "+string.Join(",",groups.Select(g=>g.Key+"="+g.Count())));
            bool Approach(Vector3 stance,Vector3 direction,Vector3 forward,out Vector3 start)
            {
                // Pick a separate real floor point along the aisle before pressing E.
                // The actor must cover this distance with the normal walking motor.
                foreach(var dist in new[]{.72f,.55f,.39f})
                    foreach(var offset in new[]{direction,(direction+forward*.68f).normalized,(direction-forward*.68f).normalized,forward,-forward})
                    {
                        if(!PStand(stance+offset*dist,out start)||Mathf.Abs(start.y-stance.y)>.07f)continue;
                        var path=stance-start;path.y=0;var r=pollosBody.radius-.024f;
                        if(path.sqrMagnitude<.1f || Physics.CapsuleCastAll(start+Vector3.up*(r+.048f),start+Vector3.up*(pollosBody.height-r+.025f),r,path.normalized,path.magnitude,1,QueryTriggerInteraction.Ignore)
                          .Any(hit=>!hit.collider.transform.IsChildOf(transform)&&Mathf.Abs(hit.normal.y)<.69f))continue;
                        return true;
                    }
                start=default;return false;
            }
            var successful=new List<PollosSeat>();
            // Every actual cushion is tested for Walter. A second independent
            // pass on one seat of each class tests Jesse's different anatomy.
            for(int hero=0;hero<2;hero++){
                yield return PHero(hero!=0);yield return PF6(4);
                var targets=hero==0?all.OrderBy(s=>s.name).ToArray():successful.GroupBy(Kind).Select(g=>g.First()).ToArray();
                var ankles=GetComponentsInChildren<Transform>().Where(t=>t.name=="WW_FootL"||t.name=="WW_FootR").ToArray();
                var pelvis=GetComponentsInChildren<Transform>().FirstOrDefault(t=>t.name=="WW_Hips");
                int passed=0;
                foreach(var s in targets){
                    bool verified=false;var box=s.GetComponent<BoxCollider>();string id=(hero==0?"Walter":"Jesse")+"/"+Kind(s)+"/"+s.name;
                    if(!box){Check(false,"Pollos missing actual seat collision "+id);continue;}
                    var cushion=s.Cushion;var fw=s.Direction;var side=Vector3.Cross(Vector3.up,fw);
                    float width=Mathf.Abs(side.x)*box.bounds.extents.x+Mathf.Abs(side.z)*box.bounds.extents.z;
                    var candidates=new List<(Vector3 stance,Vector3 start,string side)>();
                    foreach(float sign in new[]{1f,-1f})foreach(float extra in new[]{0f,.17f}){
                        var raw=cushion+side*sign*(width+pollosBody.radius+.065f+extra)+fw*Mathf.Min(.065f,s.Depth*.16f);
                        raw.y=pollosSite.position.y+.115f;
                        if(PStand(raw,out var f)&&Approach(f,side*sign,fw,out var from))
                            candidates.Add((f,from,"side "+sign+" extra "+extra));
                    }
                    var front=cushion+fw*(s.Depth*.5f+pollosBody.radius+.058f);front.y=pollosSite.position.y+.115f;
                    if(PStand(front,out var fFront)&&Approach(fFront,fw,side,out var sFront))
                        candidates.Add((fFront,sFront,"front"));
                    Debug.Log($"POLLOS Seat {id} n approaches={candidates.Count} cushion={pollosSite.InverseTransformPoint(cushion):F3}");
                    foreach(var c in candidates){
                        float yaw=Mathf.Atan2(-fw.x,-fw.z)*Mathf.Rad2Deg;
                        yield return Place(c.start.x,c.start.z,yaw,c.start.y);
                        walker.TestGait=GroundGait.Walk;
                        yield return PWalk(c.stance,id+" "+c.side,false);
                        if(!pollosArrived)continue;
                        walker.SetOrbit(yaw,10,2.1f);yield return Hold(Vector2.zero,.25f);
                        UseHatch=true;yield return null;UseHatch=false;
                        yield return Hold(Vector2.zero,.12f);
                        for(float t=0;t<3&&walker.WorldSeatActive&&!walker.menu.FurniturePhoneAllowed;t+=Step)yield return null;
                        if(!walker.WorldSeatActive){Debug.Log("POLLOS Seat interaction rejected "+id+" from "+c.side);continue;}
                        var actual=walker.WorldSeatCollider;
                        if(actual!=box){
                            Debug.Log("POLLOS Seat E selected "+(actual?actual.name:"none")+" instead of "+id+" from "+c.side);
                            UseHatch=true;yield return null;UseHatch=false;yield return Hold(Vector2.zero,1.3f);
                            if(walker.WorldSeatActive){Check(false,"Pollos wrong-seat recovery "+id);yield break;}
                            continue;
                        }
                        bool fit=walker.SeatSupportData(out var l,out var r,out var at,out var facing,out _)
                            &&Mathf.Abs(at.y-cushion.y)<.08f&&Mathf.Abs(Vector3.Dot(at-cushion,fw))<.08f
                            &&Mathf.Abs(Vector3.Dot(at-cushion,side))<=width+.015f&&Vector3.Dot(facing,fw)>.98f
                            &&Mathf.Abs(l.y-c.stance.y)<.16f&&Mathf.Abs(r.y-c.stance.y)<.16f;
                        bool mesh=pelvis&&ankles.Length==2&&pelvis.position.y-cushion.y>=.01f&&pelvis.position.y-cushion.y<.27f
                            &&PFlat(pelvis.position-at).magnitude<.13f&&ankles.All(t=>t.position.y-c.stance.y>=.015f&&t.position.y-c.stance.y<=.21f);
                        verified=fit&&mesh&&pollosBody.isGrounded&&walker.menu.FurniturePhoneAllowed;
                        Check(verified,$"Pollos actual seat {id} approach={c.side}, selected={actual.name}, foot support={fit}, hip gap={(pelvis?pelvis.position.y-cushion.y:-10):F3}, seated={walker.menu.FurniturePhoneAllowed}");
                        if(verified&&((hero==0&&!successful.Any(x=>Kind(x)==Kind(s)))||hero==1)){
                            walker.SetOrbit(yaw+135f,12,2.0f);
                            yield return CaptureActualCamera("Seat_"+(hero==0?"Walter":"Jesse")+"_"+Kind(s));
                        }
                        UseHatch=true;yield return null;UseHatch=false;yield return Hold(Vector2.zero,1.35f);
                        Check(!walker.WorldSeatActive&&pollosBody.enabled&&pollosBody.isGrounded&&!walker.menu.HandsBusy,"Pollos natural rise "+id);
                        if(walker.WorldSeatActive)yield break;
                        break;
                    }
                    Check(verified,"Pollos usable authored seat "+id);
                    if(verified){passed++;if(hero==0)successful.Add(s);}
                }
                Check(targets.Length>0&&passed==targets.Length&&(hero==0||targets.Length==3),$"Pollos actual chair/booth/office interaction {(hero==0?"Walter exhaustive":"Jesse per-class")} {passed}/{targets.Length}");
            }
        }

    }
}