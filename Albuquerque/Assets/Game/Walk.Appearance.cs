using UnityEngine;

namespace ABQ
{
    public sealed partial class Walk
    {
        HeroCheckpoint? npcReturn;
        bool npcOwnerQuiet;
        float npcOwnerSneak,npcOwnerHeight,npcOwnerRadius,npcOwnerStep;
        Vector3 npcOwnerCenter;
        internal bool NpcSandbox=>npcReturn.HasValue;
        internal bool MayOpenAppearanceMenu=>NpcSandbox || (CanSwitchHero && body.isGrounded &&
            !access.Below && !Keys.InHand && !Cash.InHand && !menu.WalletOpen && !menu.Wheel.Equipped &&
            !Weapon.Drawn && !Weapon.Reloading && !Weapon.Aiming && !menu.Selector.Active && !menu.Phone.Visible);

        internal bool SelectAppearance(CharacterAppearance appearance)
        {
            if(!MayOpenAppearanceMenu || !actorCast.HasAppearance(appearance))return false;
            if(actorCast.Appearance==appearance)return true;
            if(appearance==CharacterAppearance.Walter || appearance==CharacterAppearance.Jesse)
            {
                if(NpcSandbox)ExitNpcSandbox();
                bool jesse=appearance==CharacterAppearance.Jesse;
                // F5 is a developer selection; the story's Left Alt performs
                // the full cinematic and owns its existing control contract.
                return actorCast.IsJesse==jesse || actorCast.SwitchTo(jesse);
            }
            float newHeight=Mathf.Clamp(actorCast.AppearanceHeight(appearance)+.025f,1.52f,2.1f);
            if(!FitNpcCapsule(newHeight))return false;
            var previousMotion=actorCast.NpcMotion;
            if(!NpcSandbox)
            {
                Physics.SyncTransforms();
                if(!SupportedCheckpoint(CurrentCheckpoint))return false;
                if(!actorCast.ShowNpcAppearance(appearance))return false;
                npcReturn=CurrentCheckpoint;
                npcOwnerQuiet=quiet;npcOwnerSneak=motion.Sneak;
                npcOwnerHeight=body.height;npcOwnerCenter=body.center;npcOwnerRadius=body.radius;npcOwnerStep=body.stepOffset;
                Health.SandboxAppearance(true);
                // No owner progression, prop changes, map route movement, or
                // third hero slot while the visual test controls this capsule.
                quiet=false;menu.Quiet=false;menu.MovementHint=menu.HatchHint=null;
                velocity=Vector3.zero;turnRate=0;vertical=-1.5f;
                TestAim=TestFire=TestReload=TestDropWeapon=TestTakeWeapon=false;TestLook=Vector2.zero;
            }
            else if(!actorCast.ShowNpcAppearance(appearance))return false;
            if(previousMotion)previousMotion.OnStep-=sound.Step;
            actorCast.NpcMotion.OnStep+=sound.Step;
            ApplyNpcCapsule(newHeight);
            actorCast.NpcMotion.Air=Jumping?Mathf.Clamp01(.5f-.5f*vertical/Mathf.Max(.1f,launchSpeed)):-1;
            actorCast.NpcMotion.Sneak=quiet?1f:0;
            actorCast.NpcMotion.Land=0;actorCast.NpcMotion.Drive(0,.01f);
            DisplayOrbit(0f);
            UnityEngine.Rendering.HighDefinition.HDCamera.GetOrCreate(view).Reset();
            return true;
        }

        bool FitNpcCapsule(float height)
        {
            if(height<=body.height+.001f)return true;
            float bottom=body.center.y-body.height*.5f;
            float radius=body.radius-body.skinWidth-.014f;
            Vector3 currentTop=transform.position+Vector3.up*(bottom+body.height-body.radius);
            return !Physics.SphereCast(currentTop,radius,Vector3.up,out _,height-body.height,
                World,QueryTriggerInteraction.Ignore);
        }

        void ApplyNpcCapsule(float height)
        {
            float bottom=body.center.y-body.height*.5f;
            body.height=height;
            body.center=Vector3.up*(bottom+height*.5f);
            Physics.SyncTransforms();
        }

        internal void ExitNpcSandbox()
        {
            if(!NpcSandbox)return;
            var checkpoint=npcReturn.Value;
            npcReturn=null;
            if(actorCast.NpcMotion)actorCast.NpcMotion.OnStep-=sound.Step;
            actorCast.HideNpcAppearance();
            Health.SandboxAppearance(false);
            // Simulation was suspended for the underlying owner. In the
            // unlikely case an external body invalidated its saved floor,
            // use that same hero's verified home, never the other hero.
            Physics.SyncTransforms();
            if(!SupportedCheckpoint(checkpoint))
                checkpoint=FindHome(actorCast.IsJesse)??checkpoint;
            Relocate(checkpoint);
            body.height=npcOwnerHeight;body.radius=npcOwnerRadius;body.center=npcOwnerCenter;body.stepOffset=npcOwnerStep;
            Physics.SyncTransforms();
            quiet=npcOwnerQuiet;menu.Quiet=quiet;motion.Sneak=npcOwnerSneak;
            motion.Drive(0,.01f);
            DisplayOrbit(0f);
        }

        void AdvanceNpcSandbox(float elapsed)
        {
            if(menu.Paused || menu.Choosing || elapsed<=0f)return;
            var rig=actorCast.NpcMotion;
            if(!rig){ExitNpcSandbox();return;}
            // The same controller, ground/capsule collision, look controls and
            // motion curves as the heroes. Story interactions and health
            // are deliberately not invoked. No game clock or ledger advance.
            TestAim=TestFire=TestReload=TestDropWeapon=TestTakeWeapon=false;
            Vector2 look=Probe.Active?TestLook:new Vector2(Input.GetAxisRaw("Mouse X"),Input.GetAxisRaw("Mouse Y"));
            TestLook=Vector2.zero;
            yaw+=look.x*2.35f*menu.Sensitivity;
            pitch=Mathf.Clamp(pitch-look.y*1.93f*menu.Sensitivity,-25,54);
            if(!Probe.Active)distance=Mathf.Clamp(distance-Input.mouseScrollDelta.y*.16f,.92f,2.48f);
            Vector2 input=Probe.Active?Probe.InputVector:
                new Vector2((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),
                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            if(!Jumping && (Probe.Active?Probe.ToggleQuiet:Input.GetKeyDown(KeyCode.LeftControl)))quiet=!quiet;
            bool jump=Probe.Active?Probe.Jump:Input.GetKeyDown(KeyCode.Space);
            if(jump && !Jumping && body.isGrounded && Interior.At(transform.position)==InteriorKind.Outside)
            {
                Jumping=true;launchSpeed=vertical=3.98f;
                body.stepOffset=0;
            }
            menu.Quiet=quiet;
            int steps=Mathf.CeilToInt(elapsed/.05f);
            float dt=elapsed/steps;
            for(int i=0;i<steps;i++)
            {
                var old=transform.position;
                rig.Sneak=Mathf.MoveTowards(rig.Sneak,quiet && !Jumping?1f:0f,dt*4.2f);
                sound.StepVolume=Mathf.Lerp(1,.17f,rig.Sneak);
                rig.Land=Mathf.MoveTowards(rig.Land,0f,dt*4.6f);
                Vector3 desired=Quaternion.Euler(0,yaw,0)*new Vector3(input.x,0,input.y).normalized;
                if(desired.sqrMagnitude>.01f)
                {
                    float wanted=Mathf.Atan2(desired.x,desired.z)*Mathf.Rad2Deg;
                    float facing=Mathf.SmoothDampAngle(transform.eulerAngles.y,wanted,ref turnRate,.12f,460,dt);
                    transform.rotation=Quaternion.Euler(0,facing,0);
                    desired*=Mathf.Clamp01(Vector3.Dot(transform.forward,desired));
                }
                else turnRate=0;
                if(!Jumping)
                {
                    velocity=Vector3.MoveTowards(velocity,desired*Mathf.Lerp(1.39f,.76f,rig.Sneak),
                        dt*(desired==Vector3.zero?9f:6.4f));
                    if(body.isGrounded)vertical=-1.5f;
                }
                else if(desired.sqrMagnitude>.01f)velocity=Vector3.MoveTowards(velocity,desired*2.19f,dt*1.24f);
                float mid=vertical-.5f*Gravity*dt;
                vertical=Mathf.Max(-13f,vertical-Gravity*dt);
                var contact=body.Move((velocity+Vector3.up*mid)*dt);
                if((contact&CollisionFlags.Above)!=0)vertical=Mathf.Min(vertical,0);
                if((contact&CollisionFlags.Below)!=0 && vertical<=0)
                {
                    if(Jumping || vertical< -3.2f){rig.Land=Mathf.Clamp01(-vertical/5);sound.Land(rig.Land);velocity*=.72f;}
                    Jumping=false;vertical=-1.5f;body.stepOffset=groundStep;
                }
                rig.Air=Jumping?Mathf.Clamp01(.5f-.5f*vertical/Mathf.Max(.1f,launchSpeed)):-1;
                Vector3 delta=transform.position-old;delta.y=0;
                rig.Drive(Jumping?0:Mathf.Min(1.39f,delta.magnitude/dt),dt);
            }
            Sky.Advance(menu.SkyMinutes,transform.position,elapsed);
            if(transform.position.y<-12f || Mathf.Abs(transform.position.x)>Street.Limit ||
                Mathf.Abs(transform.position.z)>Street.Limit || !float.IsFinite(transform.position.y))ExitNpcSandbox();
        }
    }
}
