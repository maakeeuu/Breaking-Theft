using UnityEngine;

namespace ABQ
{
    public sealed partial class PauseMenu
    {
        internal bool FurniturePhoneAllowed;
    }

    public sealed partial class Walk
    {
        readonly Collider[] seatHits=new Collider[32];
        BoxCollider seatFurniture;
        Vector3 seatSurface,seatForward,seatStance,seatSoleLeft,seatSoleRight;
        float seatClock,seatFrame,seatQuery,seatDepth,seatRiseMix;
        bool rising;
        internal bool WorldSeatActive { get; private set; }
        internal BoxCollider WorldSeatCollider => seatFurniture;

        // Seat proxies in Jesse's house enclose the backrest too. Use the real
        // cushion heights from the source model, not the top of the proxy.
        static bool SeatHeight(string id,out float height,out float depth,out Vector3 localForward)
        {
            height=.5445f;depth=.51f;localForward=Vector3.forward;
            switch(id)
            {
                case "COL_LivingSofa":height=.52f;depth=.88f;return true;
                case "COL_LivingArmchair":height=.52f;depth=.82f;localForward=Vector3.left;return true;
                case "COL_FamilySofa":height=.52f;depth=.94f;return true;
                case "COL_FamilyChair":height=.52f;depth=.90f;localForward=Vector3.right;return true;
                case "COL_NookChairN":case "COL_DiningChairN":case "COL_MasterDeskChair":
                case "COL_NorthBedroomChair":localForward=Vector3.back;return true;
                case "COL_NookChairE":case "COL_DiningChairE0":case "COL_DiningChairE1":
                    localForward=Vector3.left;return true;
                case "COL_DiningChairW0":case "COL_DiningChairW1":case "COL_BayDeskChair":
                    localForward=Vector3.right;return true;
                case "COL_DiningChairS":case "COL_TowerChair":return true;
                default:return false;
            }
        }

        bool TryRestAtFurniture(Vector3 feet,bool use,float dt)
        {
            if(Keys.InHand || Cash.InHand || Weapon.Drawn || menu.HandsBusy ||
                menu.Phone.Open || menu.Phone.Visible || !body.isGrounded || dt<=0)return false;
            seatQuery-=dt;
            // Do not search the city. Broadphase only in the player's 1.4m
            // bubble three to six times/sec, or immediately on an actual E edge.
            if(!use && seatQuery>0)return false;
            seatQuery=.19f;
            int n=Physics.OverlapSphereNonAlloc(feet+Vector3.up*.5f,1.35f,seatHits,1,QueryTriggerInteraction.Ignore);
            float best=1.13f,chosenDepth=0;BoxCollider selected=null;Vector3 at=default,fwd=default,stand=default;
            for(int i=0;i<n;i++)
            {
                if(seatHits[i] is not BoxCollider seat)continue;
                float h,depth; Vector3 facing,cushion;
                var b=seat.bounds;
                if(seat.TryGetComponent<PollosSeat>(out var marker))
                {
                    cushion=marker.Cushion; facing=marker.Direction; depth=marker.Depth;
                    h=cushion.y-b.min.y;
                }
                else
                {
                    if(!SeatHeight(seat.name,out h,out depth,out var local))continue;
                    // Legacy seat proxies have an FBX pre-rotation; their
                    // parent, not the proxy itself, defines the facing axis.
                    facing=seat.transform.parent.TransformDirection(local);
                    facing=Vector3.ProjectOnPlane(facing,Vector3.up).normalized;
                    cushion=b.center;cushion.y=b.min.y+h;cushion+=facing*.027f;
                }
                Vector3 side=Vector3.Cross(Vector3.up,facing);
                Vector3 delta=feet-cushion;delta.y=0;
                float frontal=Vector3.Dot(delta,facing);
                float width=Mathf.Abs(side.x)*b.extents.x+Mathf.Abs(side.z)*b.extents.z;
                float lateral=Vector3.Dot(delta,side);
                if(delta.sqrMagnitude>2.1f || (!marker && frontal<depth*.39f))continue;
                // At a restaurant the tabletop is in front of the chair; the person
                // approaches and rises into a free aisle BESIDE the seat. Never move
                // or disable a table, force the controller through it, or move an old
                // Jesse chair into this branch. Real feet still require real ground.
                if(marker && frontal< -depth*.43f && Mathf.Abs(lateral)<width+.08f)continue;
                float cushionTravel=Mathf.Max(0,width-(marker?.28f:.34f));
                cushion+=side*Mathf.Clamp(lateral,-cushionTravel,cushionTravel);
                bool SampleStance(Vector3 spot,out Vector3 safe)
                {
                    safe=spot;
                    if(!SurfaceAt(spot+Vector3.up*.23f,h+.46f,out var floor) || floor.collider==seat ||
                        Mathf.Abs(floor.point.y-feet.y)>.16f)return false;
                    safe.y=floor.point.y+.02f;
                    return !Physics.CheckCapsule(safe+Vector3.up*(body.radius+.035f),
                        safe+Vector3.up*(body.height-body.radius),Mathf.Max(.08f,body.radius-.02f),
                        World,QueryTriggerInteraction.Ignore) && ClearTraverseSegment(feet,safe);
                }
                var front=cushion+facing*(depth*.5f+body.radius+.058f);
                Vector3 stance=default;
                bool ok=frontal>=depth*.39f && SampleStance(front,out stance);
                if(!ok && marker)
                {
                    float sign=lateral>=0?1f:-1f;
                    float seatCentreOffset=Vector3.Dot(cushion-b.center,side);
                    for(int candidate=0;candidate<4 && !ok;candidate++){
                        float towards=candidate<2?sign:-sign,extra=(candidate%2)*.17f;
                        float t=width-towards*seatCentreOffset+body.radius+.065f+extra;
                        var aisle=cushion+side*(towards*t)+facing*Mathf.Min(.065f,depth*.16f);
                        ok=SampleStance(aisle,out stance);
                    }
                }
                if(!ok)continue;
                float d=Vector3.Distance(feet,stance);
                if(d>best || d>.85f)continue;
                best=d;selected=seat;at=cushion;fwd=facing;stand=stance;chosenDepth=depth;
            }
            if(!selected)return false;
            menu.MovementHint="E   Сесть";
            if(!use)return false;
            var seatAcross=Vector3.Cross(Vector3.up,fwd);
            var heelCentre=at+fwd*Mathf.Max(.40f,chosenDepth*.5f+.105f);
            // Real (independent) sole contacts; a cushion must not conjure a floor
            // under the feet. Slight stagger helps shift onto the standing leg.
            bool OwnFloor(Vector3 x,out Vector3 hit)
            {
                hit=default;x.y=stand.y+.21f;
                if(!SurfaceAt(x,.52f,out var floor)||floor.collider==selected||
                    Mathf.Abs(floor.point.y-stand.y)>.16f)return false;
                hit=floor.point;return true;
            }
            if(!OwnFloor(heelCentre-seatAcross*.15f-fwd*.018f,out seatSoleLeft) ||
               !OwnFloor(heelCentre+seatAcross*.15f+fwd*.018f,out seatSoleRight))return false;
            seatFurniture=selected;seatSurface=at;seatForward=fwd;seatStance=stand;seatDepth=chosenDepth;
            WorldSeatActive=true;rising=false;seatRiseMix=seatClock=seatFrame=0;motion.BeginFurnitureContact();
            velocity=Vector3.zero;vertical=-1.5f;turnRate=0;menu.HandsBusy=true;
            ground.Reset();motion.ResetFootContacts();
            return true;
        }

        bool AdvanceSeat(float dt)
        {
            if(!WorldSeatActive)return false;
            if(!seatFurniture || !body.enabled || Health.Dead || Fall.Active){FinishSeat();return true;}
            if(dt<=0)return true;
            seatClock+=dt;
            bool phone=menu.Phone.Visible || menu.Phone.Open;
            bool exit=Probe.Active?Probe.UseHatch:
                Input.GetKeyDown(KeyCode.E)||Input.GetKeyDown(KeyCode.Space)||
                Input.GetKey(KeyCode.W)||Input.GetKey(KeyCode.S)||Input.GetKey(KeyCode.A)||Input.GetKey(KeyCode.D);
            if(!phone && exit && seatClock>.12f)rising=true;
            var priorRoot=transform.position;
            if(!rising)
            {
                Vector3 next=Vector3.MoveTowards(transform.position,seatStance,dt*1.65f);
                if(!ClearTraverseSegment(transform.position,next)){rising=true;}
                else body.Move(next-transform.position);
            }
            // Maintain actual Below contact while aligning, sitting and rising.
            // A zero horizontal Move alone does not report ground support.
            body.Move(Vector3.down*.035f);
            if(seatFrame>.98f && !body.isGrounded)rising=true;
            var facing=Quaternion.LookRotation(seatForward);
            transform.rotation=Quaternion.RotateTowards(transform.rotation,facing,dt*260f);
            if(rising || (transform.position-seatStance).sqrMagnitude<.034f && Quaternion.Angle(transform.rotation,facing)<14)
                seatFrame=Mathf.MoveTowards(seatFrame,rising?0:1,dt/(rising?.74f:.91f));
            menu.FurniturePhoneAllowed=seatFrame>=.99f && !rising && body.isGrounded;
            seatRiseMix=Mathf.MoveTowards(seatRiseMix,rising?1:0,dt*6.2f);
            float align=Vector3.ProjectOnPlane(transform.position-priorRoot,Vector3.up).magnitude/dt;
            motion.FurniturePose(seatSurface,seatSoleLeft,seatSoleRight,seatDepth,seatFrame,seatRiseMix,align,dt);
            menu.MovementHint=phone?null:"E   Встать";
            if(rising && seatFrame<=0)FinishSeat();
            return true;
        }

        void FinishSeat()
        {
            WorldSeatActive=false;seatFurniture=null;seatFrame=0;
            menu.FurniturePhoneAllowed=false;menu.HandsBusy=false;menu.MovementHint=null;
            motion.ResetFootContacts();ground.Reset();
        }
    }

    public sealed partial class WalterMotion
    {
        bool hasSeatEntry;
        internal void BeginFurnitureContact()=>hasSeatEntry=false;
        Vector3 seatEntryLeft,seatEntryRight;
        sealed partial class Limb
        {
            internal Vector3 SeatAnkle=>foot.Position;
            internal void SitSupported(WalterMotion actor,Vector3 pelvis,Vector3 sole,Vector3 fromFloor,float p,float up,
                float brace,bool phone)
            {
                // Step the feet back separately BEFORE loading the chair; the
                // result remains anchored while the pelvis moves and rises.
                float to=SmoothBand(Side<0?.0f:.12f,Side<0?.25f:.37f,p);
                float from=1-SmoothBand(Side<0?.76f:.65f,Side<0?1:.91f,1-p);
                float q=Mathf.Lerp(to,from,up);
                var finish=actor.transform.InverseTransformPoint(sole)+Vector3.up*.103f;
                // Start from the last actual aligned ankle, not bind pose on
                // the frame the chair takes ownership. On exit it hands back
                // to the current standing pose instead of an old world point.
                var initial=Vector3.Lerp(actor.transform.InverseTransformPoint(fromFloor),foot.Rest,up);
                var shoe=Vector3.Lerp(initial,finish,q);
                float swing=.047f*4f*q*(1-q);
                shoe.y+=swing;
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,shoe,new Vector3(Side*.17f,.22f,1),1);
                foot.Rotate(Quaternion.Euler(-6f*4*q*(1-q),0,0));
                if(!phone)
                {
                    var knee=shin.Position;
                    // During forward transfer a real thigh acts as a brace;
                    // at rest the palms sit over the lap, not inside armrests.
                    var palm=Vector3.Lerp(pelvis+new Vector3(Side*.135f,.015f,.22f),
                        knee+new Vector3(-Side*.018f,.063f,-.044f),brace);
                    float grip=SmoothBand(.13f,.61f,p);
                    ReachPalm(palm,Vector3.down,grip);
                    if(actor.cast)actor.cast.SetAnatomyGrip(Side<0,AnatomyGrip.Support,brace*grip);
                }
            }
        }
        internal void FurniturePose(Vector3 cushion,Vector3 soleLeft,Vector3 soleRight,float depth,
            float p,float rising,float alignmentSpeed,float dt)
        {
            Drive(p<=.001f?alignmentSpeed:0,dt);
            if(!firstBound())return;
            if(p<=.0001f || !hasSeatEntry){
                seatEntryLeft=transform.TransformPoint((first.Side<0?first:second).SeatAnkle);
                seatEntryRight=transform.TransformPoint((first.Side>0?first:second).SeatAnkle);
                hasSeatEntry=true;if(p<=.0001f)return;
            }
            var pad=transform.InverseTransformPoint(cushion)+Vector3.up*.105f;
            float up=1-p;
            float entryBack=SmoothBand(.10f,.93f,p),entryDrop=SmoothBand(.24f,.89f,p);
            // Rising is NOT simply sitting backwards. Nose over toes, seat-off,
            // leg extension, recover upright (with both feet under load).
            float exitBack=1-SmoothBand(.10f,.88f,up),exitDrop=1-SmoothBand(.24f,.91f,up);
            float bendIn=SmoothBand(.015f,.39f,p)*(1-SmoothBand(.68f,.99f,p));
            float bendOut=SmoothBand(.00f,.24f,up)*(1-SmoothBand(.46f,.89f,up));
            float brace=Mathf.Lerp(bendIn,bendOut,rising);
            float back=Mathf.Lerp(entryBack,exitBack,rising),drop=Mathf.Lerp(entryDrop,exitDrop,rising);
            var rest=hips.Rest;
            Vector3 at=Vector3.Lerp(rest,pad,back);
            at.y=Mathf.Lerp(rest.y,pad.y,drop);
            at.z+=.048f*brace;
            hips.Position=at;
            float fold=Mathf.Lerp(29f,39f,rising)*brace;
            float settle=SmoothBand(.69f,1,p);
            hips.Rotate(Quaternion.Euler(9f*brace-5f*settle,1.3f*brace,1.8f*brace));
            spine.Rotate(Quaternion.Euler(fold*.89f+9f*settle,2f*brace,2.2f*brace));
            chest.Rotate(Quaternion.Euler(fold+4f*settle,3f*brace,2.8f*brace));
            neck.Mix(Quaternion.Euler(9f*brace+4f*settle,0,0),Mathf.Max(brace,settle)*.80f);
            head.Mix(Quaternion.Euler(3f*brace+2f*settle,0,0),Mathf.Max(brace,settle)*.5f);
            // Sample separate authored motor patterns, then place hands and
            // soles on the furniture/floor. An interrupted sit crossfades.
            if(rising<.999f)ApplyActionStudy(StudyAction.Sit,p,.48f*(1-rising)*SmoothBand(0,.15f,p));
            if(rising>.001f)ApplyActionStudy(StudyAction.Rise,up,.46f*rising*(1-SmoothBand(.86f,1,up)));
            bool usingPhone=PhonePose>.001f;
            first.SitSupported(this,at,first.Side<0?soleLeft:soleRight,first.Side<0?seatEntryLeft:seatEntryRight,p,rising,brace,usingPhone&&first.Side>0);
            second.SitSupported(this,at,second.Side<0?soleLeft:soleRight,second.Side<0?seatEntryLeft:seatEntryRight,p,rising,brace,usingPhone&&second.Side>0);
            if(Handset && usingPhone)
            {
                float held=Ease(PhonePose);
                var right=first.Side>0?first:second;
                Quaternion r=Handset.localRotation;
                Vector3 target=Vector3.Lerp(Handset.localPosition,at+new Vector3(.20f,.30f,.29f),held*drop);
                right.DeviceContact(this,target,r,held*drop);FinishInteractionPose(false);
            }
        }
        bool firstBound()=>hips!=null && first!=null && second!=null;
    }
}
