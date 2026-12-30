using System;
using System.Collections;
using System.Linq;
using UnityEngine;

namespace ABQ
{
    // Explicit QA entry point only; nothing is attached, registered or run in a normal game.
    public static class SchoolDoorPlayCheck
    {
        const float Dt=1f/60f;
        static void SetFeet(CharacterController cc,Vector3 feet,Quaternion rotation)
        {
            cc.enabled=false;cc.transform.SetPositionAndRotation(feet,rotation);cc.enabled=true;
            Physics.SyncTransforms();
        }
        static bool Floor(Vector3 near,out Vector3 feet)
        {
            var found=Physics.RaycastAll(near+Vector3.up*.39f,Vector3.down,.96f,1,QueryTriggerInteraction.Ignore)
                .Where(h=>h.normal.y>.65f && h.collider is not CharacterController).OrderBy(x=>x.distance).ToArray();
            feet=found.Length>0?found[0].point+Vector3.up*.016f:near;
            return found.Length>0;
        }
        static Vector3 Tick(CharacterController cc,Vector3 v)
        {
            if(SaulOfficeDoor.TickAll(cc.transform,v,cc.radius,Dt))Physics.SyncTransforms();
            return Vector3.zero;
        }
        static bool SurfaceHit(BoxCollider box,Vector3 alongNormal)
        {
            var middle=box.transform.TransformPoint(box.center);
            return box.Raycast(new Ray(middle+alongNormal*.5f,-alongNormal),out var hit,1f)
                && Vector3.Dot(hit.normal,alongNormal)>.98f;
        }
        static bool AjarBodyBlock(CharacterController cc,BoxCollider slab)
        {
            var t=cc.transform;var saved=t.position;var rot=t.rotation;
            var h=slab.transform;var p=Centre(h,slab);
            bool pass=true;
            try
            {
                foreach(float side in new[]{1f,-1f})
                {
                    Vector3 n=h.right*side;
                    SetFeet(cc,p+n*(cc.radius+slab.size.x*.5f+.09f),Quaternion.LookRotation(-n));
                    for(int i=0;i<8;i++)cc.Move(-n*.055f);
                    pass&=Vector3.Dot(t.position-p,n)>cc.radius-cc.skinWidth-.055f && SurfaceHit(slab,n);
                }
            }
            finally{SetFeet(cc,saved,rot);}
            return pass;
        }
        static Vector3 Centre(Transform leaf,BoxCollider box)
        {
            var p=box.center;
            // Put the capsule through the leaf half, not through the shared seam
            // of double doors, and keep enough clearance at the narrowest hinge.
            p.z=box.center.z+.075f*box.size.z;p.y=0;
            return leaf.TransformPoint(p);
        }
        static string CollisionWitness(BoxCollider box,CharacterController cc)
        {
            var t=box.transform;
            // Main visible slab only: exclude hinge pin, bevels, fanlight and threshold.
            var half=box.size*.5f;half.z-=.075f;half.y-=.12f;half.x*=.8f;
            return string.Join(" | ",Physics.OverlapBox(t.TransformPoint(box.center),half,t.rotation,1,
                    QueryTriggerInteraction.Ignore)
                .Where(c=>c && c!=cc && !c.transform.IsChildOf(t) && !c.transform.IsChildOf(cc.transform))
                .Select(c=>c.name).Distinct().Take(2));
        }
        public static IEnumerator Run(GameObject school,CharacterController player,Action<bool,string> check,bool includeGameplay=true)
        {
            var t=player.transform;
            var saved=t.position;var rotation=t.rotation;
            var walker=player.GetComponent<Walk>();
            var gait=walker?walker.TestGait:GroundGait.Walk;
            var savedInput=Probe.InputVector;
            var roots=school.GetComponentsInChildren<Transform>().Where(x=>x.name.StartsWith("SCHOOLDoor_",StringComparison.Ordinal)).ToArray();
            check(roots.Length==20,"SCHOOL_DOORS physical leaves="+roots.Length+" expected 20");
            int count=roots.Count(x=>x.GetComponent<SaulOfficeDoor>());
            check(count==17,"SCHOOL_DOORS public leaves="+count+" expected 17");
            int limited=roots.Count(x=>x.GetComponent<SchoolDoorHinge>());
            check(limited==17,"SCHOOL_DOORS centred two-direction spindle settings="+limited+" expected 17");
            var warm=roots.FirstOrDefault(x=>x.name=="SCHOOLDoor_ENTRY_L");
            try
            {
                Probe.InputVector=Vector2.zero;
                foreach(var leaf in roots)
                {
                    var box=leaf.GetComponent<BoxCollider>();var swing=leaf.GetComponent<SaulOfficeDoor>();
                    bool solid=box && !box.isTrigger && box.enabled && leaf.GetComponentsInChildren<Collider>().Length==1;
                    check(solid,"SCHOOL_DOOR attached solid "+leaf.name);
                    if(!solid)continue;
                    var centre=Centre(leaf,box);var n=leaf.right;
                    bool shut=!swing || Mathf.Abs(swing.Angle)<.09f;
                    check(shut && SurfaceHit(box,n) && SurfaceHit(box,-n),"SCHOOL_DOOR closed two-sided surface "+leaf.name);
                    foreach(float side in new[]{1f,-1f})
                    {
                        Vector3 towards=-side*n;
                        bool floor=Floor(centre-towards*.72f,out var from);
                        var facing=Quaternion.LookRotation(towards);
                        SetFeet(player,from,facing);
                        // First push only the real player capsule (NO door tick).
                        // Neither a closed solid nor a locked door may pass the body.
                        for(int i=0;i<32;i++)player.Move(towards*.045f);
                        float stopped=Vector3.Dot(t.position-centre,-towards);
                        check(floor && stopped>.10f,"SCHOOL_DOOR closed block "+leaf.name+" side="+side+" floor="+floor+" halt="+stopped.ToString("F3"));
                        if(!swing)continue;
                        for(int stationary=0;stationary<24;stationary++)Tick(player,Vector3.zero);
                        check(Mathf.Abs(swing.Angle)<.09f,"SCHOOL_DOOR no proximity opening "+leaf.name+" side="+side);
                        SetFeet(player,from,facing);
                        float furthest=0,peak=0,wrongSide=0,back=0,progress=Vector3.Dot(t.position-centre,towards);bool ajar=false,testedAjar=false,leak=false;string witness="";
                        for(int i=0;i<240;i++)
                        {
                            Vector3 v=towards*1.65f;
                            var adjustment=Tick(player,v);
                            player.Move((v+adjustment+Vector3.down*.5f)*Dt);
                            float a=Mathf.Abs(swing.Angle);peak=Mathf.Max(peak,a);
                            Vector3 p=t.position;
                            float advance=Vector3.Dot(p-centre,towards);furthest=Mathf.Max(furthest,advance);
                            wrongSide=Mathf.Max(wrongSide,side*swing.Angle);back=Mathf.Max(back,progress-advance);progress=Mathf.Max(progress,advance);
                            if(a>8 && a<65)
                            {
                                if(!testedAjar && a>=20){
                                    testedAjar=true;ajar=AjarBodyBlock(player,box);
                                }
                                if(witness.Length==0)witness=CollisionWitness(box,player);
                            }
                            if(advance>.08f && peak<15f)leak=true;
                            if(advance>.72f)break;
                        }
                        check(ajar && !leak && peak>30f && furthest>.48f && wrongSide<.5f && back<.025f,
                            $"SCHOOL_DOOR physical cross {leaf.name} side={side} peak={peak:F1} advance={furthest:F2} ajar={ajar} noEarlyCross={!leak} WrongDirection={wrongSide:F2} Retreat={back:F3}");
                        check(witness.Length==0,"SCHOOL_DOOR frame sweep "+leaf.name+" side="+side+" contacts="+witness);
                        // Keep the player clear while the existing damped spring settles.
                        SetFeet(player,saved,rotation);
                        for(int i=0;i<280;i++)Tick(player,Vector3.zero);
                        check(Mathf.Abs(swing.Angle)<.10f,"SCHOOL_DOOR settled "+leaf.name+" angle="+swing.Angle.ToString("F3"));
                        // Two displaced approach lanes beyond the centre route. Limit
                        // offsets only by the actual capsule/doorway clear width.
                        float spread=Mathf.Clamp((box.size.z-.61f)*.38f,.04f,.16f);
                        foreach(float lane in new[]{-spread,spread}){
                            Vector3 target=centre+leaf.forward*lane;
                            bool grounded=Floor(target-towards*.72f,out var offsetStart);
                            SetFeet(player,offsetStart,facing);
                            float best=Vector3.Dot(t.position-target,towards),retreat=0,bad=0,opening=0;
                            for(int i=0;i<240;i++){
                                Tick(player,towards*1.65f);
                                player.Move((towards*1.65f+Vector3.down*.5f)*Dt);
                                float current=Vector3.Dot(t.position-target,towards);
                                retreat=Mathf.Max(retreat,best-current);best=Mathf.Max(best,current);
                                bad=Mathf.Max(bad,side*swing.Angle);opening=Mathf.Max(opening,-side*swing.Angle);
                                if(best>.72f)break;
                            }
                            check(grounded && retreat<.025f && bad<.5f && opening>25f && best>.48f,
                                $"SCHOOL_DOOR offset cross {leaf.name} side={side} lane={lane:F2} opening={opening:F1} advance={best:F2} wrong={bad:F2} retreat={retreat:F3}");
                            SetFeet(player,saved,rotation);
                            for(int i=0;i<280;i++)Tick(player,Vector3.zero);
                        }
                    }
                }
                if(includeGameplay && warm && walker && Probe.Active)
                {
                    // Independent live gait: here we do NOT call the hinge solver. Walk.Update
                    // handles contact, the hand, movement and the visible leaf together.
                    var hand=player.GetComponent<WalterMotion>();
                    foreach(var door in roots.Where(r=>r.name=="SCHOOLDoor_ENTRY_L" || r.name=="SCHOOLDoor_ENTRY_R" || r.name=="SCHOOLDoor_LAB"))
                    foreach(float side in new[]{1f,-1f})
                    {
                        var box=door.GetComponent<BoxCollider>();var sw=door.GetComponent<SaulOfficeDoor>();
                        Vector3 centre=Centre(door,box),n=door.right*side;
                        Floor(centre+n*1.1f,out var start);
                        SetFeet(player,start,Quaternion.LookRotation(-n));
                        walker.SetOrbit(0,10,2.38f);walker.TestGait=GroundGait.Walk;
                        for(int i=0;i<8;i++)yield return null;
                        float peak=0,reach=0,advance=Vector3.Dot(t.position-centre,-n),progress=advance,back=0,wrong=0;
                        Probe.InputVector=new Vector2(-n.x,-n.z);
                        for(float elapsed=0;elapsed<4.2f;elapsed+=Mathf.Clamp(Time.deltaTime,.001f,.12f))
                        {
                            yield return null;
                            peak=Mathf.Max(peak,-side*sw.Angle);wrong=Mathf.Max(wrong,side*sw.Angle);
                            if(hand)reach=Mathf.Max(reach,hand.Reach);
                            advance=Vector3.Dot(t.position-centre,-n);
                            back=Mathf.Max(back,progress-advance);progress=Mathf.Max(progress,advance);
                            if(advance>.8f)break;
                        }
                        Probe.InputVector=Vector2.zero;
                        check(advance>.48f && peak>30 && reach>.015f && wrong<.5f && back<.035f,
                            $"SCHOOL_DOOR live Walk.Update {door.name} side={side} advance={advance:F2} angle={peak:F1} hand={reach:F3} WrongDirection={wrong:F2} Retreat={back:F3}");
                        SetFeet(player,saved,rotation);
                        for(float elapsed=0;elapsed<3.2f;elapsed+=Mathf.Clamp(Time.deltaTime,.001f,.12f))yield return null;
                        check(Mathf.Abs(sw.Angle)<.65f,"SCHOOL_DOOR live spring returned to shut "+sw.Angle.ToString("F3"));
                    }
                }
                else if(includeGameplay)check(false,"SCHOOL_DOOR live gameplay test requires -abqTest and actual active Walk");
            }
            finally
            {
                if(walker)walker.TestGait=gait;
                Probe.InputVector=savedInput;
                SetFeet(player,saved,rotation);
            }
        }
    }
}







