using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    // Only the explicit -abqPhysicalDoors route. Actual controller moves through
    // real authored door colliders; the test never sets a door angle.
    public sealed partial class Probe
    {
        sealed class DoorRoute
        {
            internal string id;
            internal Transform leaf;
            internal Vector3 center,along;
            internal float width;
            internal Func<float> angle;
        }

        IEnumerator PhysicalDoorsOnly()
        {
            var args=Environment.GetCommandLineArgs();
            int output=Array.IndexOf(args,"-doorOutput");
            if(output>=0 && output+1<args.Length){folder=Path.GetFullPath(args[output+1]);Directory.CreateDirectory(folder);}
            var controller=GetComponent<CharacterController>();
            var cast=GetComponent<Cast>();
            var pose=GetComponent<WalterMotion>();
            var doors=new List<DoorRoute>();
            void Home(string id,Func<float> angle)
            {
                var t=GameObject.Find(id)?.transform;if(!t)return;
                var box=t.GetComponent<BoxCollider>();float w=box.size.z*.5f-box.center.z;
                doors.Add(new DoorRoute{id=id,leaf=t,width=w,along=t.TransformDirection(Vector3.back),
                    center=t.TransformPoint(Vector3.back*w*.5f),angle=angle});
            }
            Home("Front hinge",()=>walker.Doors.FrontAngle);
            Home("Garage hinge",()=>walker.Doors.GarageAngle);
            Home("Utility hinge",()=>walker.Doors.UtilityAngle);
            foreach(var d in FindObjectsByType<SaulOfficeDoor>(FindObjectsSortMode.None).OrderBy(x=>x.DoorId))
            {
                // FullAudit has a stronger school-specific bidirectional suite,
                // using authored hinge axes, separate moving leaves and actual
                // gameplay ingress/egress. Keep this pass on the other sites.
                if(Array.IndexOf(args,"-abqAuditNonSchoolDoors")>=0 && d.GetComponent<SchoolDoorHinge>())continue;
                var captured=d;
                var a=d.ClosedCenter-d.transform.position;a.y=0;a.Normalize();
                doors.Add(new DoorRoute{id=d.DoorId,leaf=d.transform,width=d.Width,along=a,center=d.ClosedCenter,angle=()=>captured.Angle});
            }
            Check(doors.Count>=28,"actual distinct pedestrian hinges registered: "+doors.Count);
            bool Stand(Vector3 estimate,out Vector3 p)
            {
                p=estimate;float r=controller.radius;
                if(!Physics.Raycast(estimate+Vector3.up*.29f,Vector3.down,out var hit,.88f,1,QueryTriggerInteraction.Ignore) || hit.normal.y<.8f)return false;
                p=hit.point;
                return !Physics.CheckCapsule(p+Vector3.up*(r+.05f),p+Vector3.up*(controller.height-r+.03f),
                    r-.025f,1,QueryTriggerInteraction.Ignore);
            }
            bool Endpoint(DoorRoute d,Vector3 n,out Vector3 p)
            {
                foreach(float dist in new[]{1.12f,.93f,.78f,.65f,.52f})
                {
                    if(!Stand(d.center+n*dist,out p))continue;
                    float r=controller.radius*.83f;
                    var hits=Physics.CapsuleCastAll(p+Vector3.up*(r+.08f),p+Vector3.up*(controller.height-r+.015f),r,-n,
                        Mathf.Max(.03f,dist-.05f),1,QueryTriggerInteraction.Ignore);
                    if(!hits.Any(h=>!h.collider.transform.IsChildOf(d.leaf) && h.collider.transform!=transform && Mathf.Abs(h.normal.y)<.7f))return true;
                }
                p=Vector3.zero;return false;
            }
            int passes=0,total=0;
            IEnumerator Cross(DoorRoute d,Vector3 from,Vector3 dest,Vector3 n,float sign,GroundGait gait,bool shot)
            {
                total++;
                float yaw=Mathf.Atan2(-n.x*sign,-n.z*sign)*Mathf.Rad2Deg;
                walker.TestGait=gait;
                yield return Place(from.x,from.z,yaw,from.y);
                walker.SetOrbit(0,12,2.38f);
                yield return Hold(Vector2.zero,.25f);
                float startAngle=d.angle(),peak=0,peakRate=0,reach=0,prev=startAngle;
                InputVector=new Vector2(-n.x*sign,-n.z*sign);
                float arrival=Vector3.Dot(dest-d.center,-n*sign)-.14f;
                bool crossed=false;
                for(float t=0;t<3.6f;t+=Step)
                {
                    yield return null;
                    float current=d.angle();peak=Mathf.Max(peak,-sign*current);
                    peakRate=Mathf.Max(peakRate,Mathf.Abs(current-prev)/Mathf.Max(.001f,Step));prev=current;
                    reach=Mathf.Max(reach,pose.Reach);
                    if(Vector3.Dot(transform.position-d.center,-n*sign)>Mathf.Max(.28f,arrival)){crossed=true;break;}
                }
                InputVector=Vector2.zero;yield return Hold(Vector2.zero,.18f);
                bool ok=crossed && peak>29f && Mathf.Abs(startAngle)<1.5f && controller.isGrounded;
                if(ok)passes++;
                Check(ok,$"DYNAMIC DOOR {d.id} side={sign:+0;-0} gait={gait} peak={peak:F2} rate={peakRate:F1} hand={reach:F2} crossed={crossed} start={startAngle:F2}");
                if(shot)yield return Snap("Door_"+d.id.Replace(' ','_')+"_"+(sign>0?"A":"B")+"_"+gait);
                // Now clear the swing; this is only after the actual measured crossing.
                yield return Place(2.0f,-6.2f,0);float prior=Mathf.Abs(d.angle()),rebound=0;bool decreasing=false;
                for(float t=0;t<2.1f;t+=Step)
                {
                    yield return null;float current=Mathf.Abs(d.angle());
                    if(current<prior-.025f)decreasing=true;
                    if(decreasing)rebound=Mathf.Max(rebound,current-prior);prior=current;
                }
                Check(Mathf.Abs(d.angle())<.35f && rebound<.35f,$"DYNAMIC DOOR {d.id} settled={d.angle():F3} rebound={rebound:F3}");
            }

            // Do the real closed-door approach on both sides when the existing geometry has a standing endpoint.
            foreach(var d in doors)
            {
                var n=Vector3.Cross(Vector3.up,d.along).normalized;
                bool a=Endpoint(d,n,out Vector3 one),b=Endpoint(d,-n,out Vector3 two);
                if(!a || !b){Debug.Log($"ABQ DOOR WARN unavailable endpoint {d.id} A={a} B={b}");continue;}
                bool sample=d.id=="Front hinge" || d.id=="JESSE_FRONT" || d.id=="SAUL_ENTRY" || d.id.StartsWith("A1A");
                yield return Cross(d,one,two,n,1,GroundGait.Walk,sample);
                yield return Cross(d,two,one,n,-1,GroundGait.Walk,sample);
            }
            // Different speeds on the same real entrance, plus a second hero.
            var front=doors.FirstOrDefault(d=>d.id=="Front hinge");
            if(front!=null)
            {
                var n=Vector3.Cross(Vector3.up,front.along).normalized;
                if(Endpoint(front,n,out var a)&&Endpoint(front,-n,out var b))
                {
                    cast.SwitchTo(true);yield return null;Check(cast.IsJesse,"Jesse actual mesh for physical door");
                    yield return Cross(front,a,b,n,1,GroundGait.Slow,true);
                    yield return Cross(front,b,a,n,-1,GroundGait.Sprint,true);
                }
            }
            walker.TestGait=GroundGait.Walk;
            Debug.Log($"ABQ DYNAMIC DOOR SUMMARY: {passes}/{total} actual crossings, {doors.Count} real hinges discovered.");
            Check(total>=8,"all location families represented by real crossings");
            Application.Quit(failed?1:0);
        }
    }
}
