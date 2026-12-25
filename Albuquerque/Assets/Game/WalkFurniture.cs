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
        Vector3 seatSurface,seatForward,seatStance;
        float seatClock,seatFrame,seatQuery,seatDepth;
        bool rising;
        internal bool WorldSeatActive { get; private set; }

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
                if(seatHits[i] is not BoxCollider seat ||
                    !SeatHeight(seat.name,out float h,out float depth,out var local))continue;
                // The assembler's proxy has an FBX pre-rotation; its parent is
                // the landmark coordinate frame. Do not treat proxy.forward as front.
                var facing=seat.transform.parent.TransformDirection(local);
                facing=Vector3.ProjectOnPlane(facing,Vector3.up).normalized;
                var b=seat.bounds;var cushion=b.center;
                cushion.y=b.min.y+h;cushion+=facing*.027f;
                Vector3 side=Vector3.Cross(Vector3.up,facing);
                Vector3 delta=feet-cushion;delta.y=0;
                if(Vector3.Dot(delta,facing)<depth*.39f)continue;
                float width=Mathf.Abs(side.x)*b.extents.x+Mathf.Abs(side.z)*b.extents.z;
                cushion+=side*Mathf.Clamp(Vector3.Dot(delta,side),-Mathf.Max(0,width-.34f),Mathf.Max(0,width-.34f));
                var stance=cushion+facing*(depth*.5f+body.radius+.058f);
                if(!SurfaceAt(stance+Vector3.up*.23f,h+.46f,out var floor) || floor.collider==seat ||
                    Mathf.Abs(floor.point.y-feet.y)>.16f)continue;
                stance.y=floor.point.y+.02f;
                // Refuse a trapped/tucked-in chair instead of moving a solid table or player.
                if(Physics.CheckCapsule(stance+Vector3.up*(body.radius+.035f),
                    stance+Vector3.up*(body.height-body.radius),Mathf.Max(.08f,body.radius-.02f),
                    World,QueryTriggerInteraction.Ignore) || !ClearTraverseSegment(feet,stance))continue;
                float d=Vector3.Distance(feet,stance);
                if(d>best || d>.85f || delta.sqrMagnitude>2.1f)continue;
                best=d;selected=seat;at=cushion;fwd=facing;stand=stance;chosenDepth=depth;
            }
            if(!selected)return false;
            menu.MovementHint="E   Сесть";
            if(!use)return false;
            seatFurniture=selected;seatSurface=at;seatForward=fwd;seatStance=stand;seatDepth=chosenDepth;
            WorldSeatActive=true;rising=false;seatClock=seatFrame=0;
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
                seatFrame=Mathf.MoveTowards(seatFrame,rising?0:1,dt/(rising?.56f:.67f));
            menu.FurniturePhoneAllowed=seatFrame>=.99f && !rising && body.isGrounded;
            motion.FurniturePose(seatSurface,seatDepth,seatFrame,dt);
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
        sealed partial class Limb
        {
            internal void Sit(Vector3 pelvis,float w,float ahead,bool phone)
            {
                var shoe=pelvis+new Vector3(Side*.152f,-pelvis.y+.103f,ahead);
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,shoe,new Vector3(Side*.18f,.31f,1),w);
                foot.Mix(Quaternion.identity,w);
                if(!phone)
                {
                    // Rest the palm on the bent thigh rather than letting it
                    // descend into the upholstered arm/base of the actual seat.
                    var palm=pelvis+new Vector3(Side*.135f,.015f,.22f);
                    ReachPalm(palm,Vector3.down,w);
                }
            }
        }
        internal void FurniturePose(Vector3 cushion,float depth,float progress,float dt)
        {
            Drive(0,dt);
            if(!firstBound() || progress<=.0001f)return;
            float w=Ease(progress);
            var pad=transform.InverseTransformPoint(cushion)+Vector3.up*.105f;
            hips.Position=Vector3.Lerp(hips.Rest,pad,w);
            float brace=Mathf.Sin(w*Mathf.PI);
            spine.Mix(Quaternion.Euler(12+13*brace,0,0),w);
            chest.Mix(Quaternion.Euler(4+16*brace,0,0),w);
            // The ankle must clear the measured front of the solid sofa base
            // (0.41-0.47 m from centre); heels need another ~10 cm.
            float ahead=Mathf.Max(.40f,depth*.5f+.105f);
            bool usingPhone=PhonePose>.001f;
            first.Sit(pad,w,ahead,usingPhone&&first.Side>0);
            second.Sit(pad,w,ahead,usingPhone&&second.Side>0);
            if(Handset && PhonePose>.001f)
            {
                float held=Ease(PhonePose);
                var right=first.Side>0?first:second;
                // Re-establish prop relative to the lowered wrist before call layer.
                Quaternion r=Handset.localRotation;
                Vector3 p=Vector3.Lerp(Handset.localPosition, pad+new Vector3(.20f,.30f,.29f),held*w);
                right.DeviceContact(this,p,r);
                FinishInteractionPose(false);
            }
        }
        bool firstBound()=>hips!=null && first!=null && second!=null;
    }
}
