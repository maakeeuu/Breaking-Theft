using System;
using System.Collections;
using UnityEngine;
namespace ABQ
{
    // Only allocated by the explicit on-foot fall probe. Compare actual world-space mass
    // properties against C04's original single-collider layout AFTER closing all film chapters.
    // The reference lives in a separate, never-simulated scene and never enters the game world.
    internal sealed class FootFallFrameAudit
    {
        sealed class Measure{
            internal string Name;internal Rigidbody Body,Parent;internal CapsuleCollider Shape;
            internal Vector3 At,Segment,Mid,A,B,COM,IX,IY,IZ;internal Quaternion Previous;
            internal float Radius,ExpectedMass,Mass,Volume,AnglePeak;internal bool Owned;internal int Steps;
        }
        internal readonly FootFallConstraintLab Lab=new FootFallConstraintLab();
        readonly Measure[] set=new Measure[6];int count;
        internal void SetSource(string id,Rigidbody body,Rigidbody parent,CapsuleCollider shape,Vector3 at,Vector3 segment,float radius,float mass){
            if(count>=set.Length)throw new System.InvalidOperationException("Duplicate pedestrian leg body");
            set[count++]=new Measure{Name=id,Body=body,Parent=parent,Shape=shape,At=at,Segment=segment,Radius=radius,ExpectedMass=mass};
        }
        static Vector3 Inertia(Rigidbody b,Vector3 v){
            Quaternion axes=b.rotation*b.inertiaTensorRotation;
            return axes*Vector3.Scale(b.inertiaTensor,Quaternion.Inverse(axes)*v);
        }
        static float Volume(CapsuleCollider c){
            float r=c.radius,h=Mathf.Max(0,c.height-2*r);
            return Mathf.PI*r*r*(h+4f*r/3f);
        }
        static void Ends(CapsuleCollider s,out Vector3 mid,out Vector3 a,out Vector3 b){
            mid=s.transform.TransformPoint(s.center);
            var extent=s.transform.TransformDirection(Vector3.up)*Mathf.Max(0,s.height*.5f-s.radius);
            a=mid-extent;b=mid+extent;
        }
        internal void TakeSnapshot(){
            for(int i=0;i<count;i++){var m=set[i];var r=m.Body;
                Ends(m.Shape,out m.Mid,out m.A,out m.B);m.Mass=r.mass;m.Volume=Volume(m.Shape);
                m.COM=r.worldCenterOfMass;m.IX=Inertia(r,Vector3.right);m.IY=Inertia(r,Vector3.up);m.IZ=Inertia(r,Vector3.forward);
                m.Owned=m.Shape.attachedRigidbody==r && m.Shape.gameObject.layer==r.gameObject.layer;
                m.Previous=Quaternion.Inverse(m.Parent.rotation)*r.rotation;
            }
        }
        internal void ObserveFixed(float t){
            for(int i=0;i<count;i++){var m=set[i];Quaternion q=Quaternion.Inverse(m.Parent.rotation)*m.Body.rotation;
                m.AnglePeak=Mathf.Max(m.AnglePeak,Quaternion.Angle(m.Previous,q));m.Previous=q;m.Steps++;
            }
        }
        internal bool CompareAfterFilm(){
            if(count!=6)return false;
            var phase=UnityEngine.SceneManagement.SceneManager.CreateScene("PhaseIII_leg_reference",
                new UnityEngine.SceneManagement.CreateSceneParameters(UnityEngine.SceneManagement.LocalPhysicsMode.Physics3D));
            bool ok=true;
            try{
                foreach(var m in set){
                    var obj=new GameObject("Original physical "+m.Name);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj,phase);obj.layer=2;
                    obj.transform.SetPositionAndRotation(m.At,Quaternion.FromToRotation(Vector3.up,m.Segment.normalized));
                    var rb=obj.AddComponent<Rigidbody>();rb.mass=m.ExpectedMass;
                    var c=obj.AddComponent<CapsuleCollider>();c.direction=1;c.radius=m.Radius;
                    c.center=Vector3.up*(m.Segment.magnitude*.5f);c.height=Mathf.Max(2*m.Radius,m.Segment.magnitude+.65f*m.Radius);
                    rb.ResetCenterOfMass();rb.ResetInertiaTensor();rb.inertiaTensor*=1.22f;
                    Ends(c,out var mid,out var a,out var b);
                    float ctr=Vector3.Distance(mid,m.Mid),end=Mathf.Max(Vector3.Distance(a,m.A),Vector3.Distance(b,m.B));
                    float com=Vector3.Distance(rb.worldCenterOfMass,m.COM),mass=Mathf.Abs(rb.mass-m.Mass),vol=Mathf.Abs(Volume(c)-m.Volume);
                    float inertia=Mathf.Max(Vector3.Distance(Inertia(rb,Vector3.right),m.IX),Mathf.Max(Vector3.Distance(Inertia(rb,Vector3.up),m.IY),Vector3.Distance(Inertia(rb,Vector3.forward),m.IZ)));
                    bool equal=m.Owned&&m.Steps>=3&&ctr<.00015f&&end<.00015f&&com<.00015f&&vol<.000001f&&mass<.00001f&&inertia<.0004f;
                    ok&=equal;
                    Debug.Log(System.FormattableString.Invariant($"PHASEIII_PHYSICAL_FORM bone={m.Name} massKg={m.Mass:F6} volumeM3={m.Volume:F8} centerErrorM={ctr:F7} endpointsErrorM={end:F7} comErrorM={com:F7} massErrorKg={mass:F7} volumeErrorM3={vol:F9} inertiaWorldMaxColumnErrorKgM2={inertia:F8} owner={m.Owned} firstFixedRelativePeakDeg={m.AnglePeak:F2} fixedSamples={m.Steps} equal={equal}"));
                }
            }finally{UnityEngine.SceneManagement.SceneManager.UnloadSceneAsync(phase);}
            return ok;
        }
    }

    public sealed partial class Probe
    {
        // Preserve the original synchronous still in non-film probes. In film mode the existing
        // native-window recorder owns the pixels; blocking here would corrupt the motion being judged.
        void BodyStill(string name)
        {
            if(!PhaseIIFilm.Active){SaveFrame(name);return;}
            Debug.Log(FormattableString.Invariant($"PHASEIII_BODY_STILL name={name} utc={DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} frame={Time.frameCount} game={Time.timeAsDouble:F6} real={Time.realtimeSinceStartupAsDouble:F6}"));
        }
        // Test-flag only, never created in ordinary play. Inputs pass through Walk.Move:
        // no calls to Observe, StartGround, Grade, Damage, or synthetic "passed" states.
        IEnumerator BodyDynamicsOnly()
        {
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phaseJesse")>=0){var cast=GetComponent<Cast>();cast.SwitchTo(true);yield return null;Check(cast.IsJesse,"Jesse actual mesh bound for physical response");}
            float initialFixedStep=Time.fixedDeltaTime;
            var c=GetComponent<CharacterController>();var d=walker.Dynamics;
            var centre=new Vector3(75,38,78);
            float oldViewFov=walker.view.fieldOfView;PhaseIIReviewCamera filmCamera=null;
            if(PhaseIIFilm.Active){filmCamera=walker.view.gameObject.AddComponent<PhaseIIReviewCamera>();filmCamera.cam=walker.view;filmCamera.subject=transform;filmCamera.yaw=65;filmCamera.distance=3.72f;foreach(var b in transform.Find("Walter").GetComponentsInChildren<Transform>(true))if(b.name=="WW_Hips"){filmCamera.bone=b;break;}}
            var shader=Shader.Find("HDRP/Lit");
            if(!shader){Check(false,"body QA material shader missing");Application.Quit(1);yield break;}
            Material Paint(string label,Color c)
            {
                var m=new Material(shader){name="Body QA "+label};
                m.SetColor("_BaseColor",c);m.SetFloat("_Smoothness",.19f);return m;
            }
            var concrete=Paint("concrete",new Color(.31f,.34f,.36f));
            var padding=Paint("padding",new Color(.17f,.33f,.46f));
            GameObject Fixture(string label,Vector3 position,Vector3 scale)
            {
                var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
                o.name="Body QA "+label;o.transform.position=position;o.transform.localScale=scale;
                o.GetComponent<MeshRenderer>().sharedMaterial=label=="platform"?concrete:padding;return o;
            }
            var floor=Fixture("platform",centre-Vector3.up*.25f,new Vector3(18,.5f,18));
            void Place(Vector3 offset)
            {
                InputVector=Vector2.zero;c.enabled=false;transform.SetPositionAndRotation(centre+offset,Quaternion.identity);
                c.enabled=true;Physics.SyncTransforms();walker.SetOrbit(0,12,3.2f);
            }
            walker.TestGait=GroundGait.Walk;
            yield return Hold(Vector2.zero,.45f);
            Place(Vector3.up*.08f);
            yield return Hold(Vector2.zero,.5f);
            var fixedWall=Fixture("wall",centre+new Vector3(0,.88f,1.3f),new Vector3(2f,1.75f,.15f));
            Physics.SyncTransforms();
            int hp=walker.Health.Hp, counts=d.ReactionCount;
            yield return Hold(Vector2.up,1.8f);
            Check(c.enabled && !walker.Fall.Active && walker.Health.Hp==hp &&
                d.ReactionCount-counts<=1 && transform.position.z<fixedWall.transform.position.z,
                "body: sustained walking into static scenery does not fling, drain HP or repeatedly apply one contact");
            fixedWall.SetActive(false);Destroy(fixedWall);
            yield return Hold(Vector2.zero,.55f);
            IEnumerator MovingFixture(float towards,bool balance,bool incomingAtRest=false)
            {
                Place(new Vector3(0,.05f,-2));yield return Hold(Vector2.zero,.45f);
                int initial=d.ReactionCount,stepped=d.CatchCount,ticks=d.LocalSolverTicks,hpBefore=walker.Health.Hp;
                var mover=Fixture("sliding padded load",centre+new Vector3(.06f,.78f,.1f),new Vector3(.97f,1.28f,.22f));
                var rb=mover.AddComponent<Rigidbody>();rb.mass=1800;rb.useGravity=false;rb.linearDamping=0;
                rb.constraints=RigidbodyConstraints.FreezeRotation|RigidbodyConstraints.FreezePositionY|RigidbodyConstraints.FreezePositionX;
                rb.interpolation=RigidbodyInterpolation.Interpolate;rb.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
                Physics.SyncTransforms();rb.linearVelocity=Vector3.back*towards;
                InputVector=incomingAtRest?Vector2.zero:Vector2.up;
                bool entered=false,balanced=false,clearStep=false;int supportCount=0,physicalParts=0;
                float outside=0,observedImpulse=0,observedSpeed=0;BodyMode observed=BodyMode.Animated;
                float humanMass=GetComponent<Cast>().IsJesse?68.4f:74.48f;
                for(float t=0;t<3f;t+=Step)
                {
                    if(d.ReactionCount>initial || walker.Fall.Active)
                    {
                        entered=true;observed=d.Mode;balanced=observed==BodyMode.ActiveBalance;
                        observedImpulse=d.LastImpulse;supportCount=d.LastSupportCount;outside=d.LastCaptureOutside;
                        observedSpeed=rb.linearVelocity.magnitude;physicalParts=d.PhysicalParts;clearStep=d.LastStepClear;
                        Debug.Log($"ABQ BODY contact fixture={(incomingAtRest?"standing":balance?"walking strong":"walking moderate")} mode={observed} impulse={observedImpulse:F1} parts={physicalParts} supports={supportCount} outside={outside:F3} stepClear={d.LastStepClear} query={d.LastFromMovingQuery} actualObjectSpeed={observedSpeed:F2} fixtureInitialSpeed={towards:F2}");
                        break;
                    }
                    yield return null;
                }
                InputVector=Vector2.zero;var contactPosition=transform.position;
                walker.SetOrbit(47,15,3.2f);
                yield return Hold(Vector2.zero,.17f);
                yield return new WaitForEndOfFrame();
                if(entered && observed==BodyMode.PartialRagdoll && !balance)BodyStill("Animation_PartialArm");
                if(balanced)BodyStill(incomingAtRest?"Animation_StandingBalance":"Animation_BalanceStep");
                else if(incomingAtRest && observed==BodyMode.PhysicalReaction)BodyStill("Animation_StandingBrush");
                else if(incomingAtRest && observed==BodyMode.PartialRagdoll)BodyStill("Animation_StandingPartial");
                mover.SetActive(false);Destroy(mover);
                yield return Hold(Vector2.zero,1.1f);
                bool recovered=entered && !walker.Fall.Active && d.Mode==BodyMode.Animated && c.enabled && walker.Health.Hp==hpBefore;
                if(incomingAtRest)
                {
                    // PhysX may brake the incoming body before our first contact
                    // sample (.89 m/s in run 04), or sample the initial real speed
                    // (3.55 m/s in run 05). Verify actual response invariants, not
                    // a nominal fixture launch speed or a chosen animation label.
                    float transfer=observedImpulse/humanMass;
                    float displacement=Vector3.Distance(contactPosition,transform.position);
                    bool measured=recovered && observedSpeed>0 && transfer>=.68f &&
                        transfer<=observedSpeed+.035f && supportCount==2;
                    bool localDrive=physicalParts==2 && d.LocalSolverTicks>ticks && d.PeakAppliedDeflection>1f;
                    bool valid;
                    string required;
                    if(transfer<2.15f)
                    {
                        required="light local reaction";
                        valid=observed==BodyMode.PhysicalReaction && physicalParts==0 &&
                            d.LocalSolverTicks==ticks && d.CatchCount==stepped && displacement<.055f;
                    }
                    else if(transfer>=3.3f && outside>.09f)
                    {
                        required="loaded balance and motor catch";
                        valid=transfer<6.8f && clearStep && balanced && localDrive &&
                            d.CatchCount>stepped && displacement>.025f;
                    }
                    else
                    {
                        required="bounded partial reaction";
                        valid=observed==BodyMode.PartialRagdoll && localDrive &&
                            d.CatchCount==stepped && displacement<.055f;
                    }
                    Check(measured && valid,
                        $"body: standing two-sole measured contact, transfer={transfer:F2} m/s, actual object={observedSpeed:F2} m/s, outside={outside:F3}, motor displacement={displacement:F3}; expected={required}, observed={observed}");
                }
                else
                {
                    bool correctMode=balance?balanced:observed==BodyMode.PartialRagdoll;
                    Check(recovered && correctMode && observedImpulse>0 && physicalParts==2 && d.LocalSolverTicks>ticks &&
                        d.PeakAppliedDeflection>1f,
                        $"body: real sliding collider, {(balance?"strong walking":"moderate walking")}, response={observed}, visible rotation={d.PeakAppliedDeflection:F1}, support={supportCount}, outside={outside:F3}, returns to animation");
                    if(balance)
                        Check(balanced && supportCount>0 && outside>.09f && clearStep && d.CatchCount>stepped &&
                            Vector3.Distance(contactPosition,transform.position)>.025f,
                            "body: real capture step used the colliding motor, no root override");
                }
            }
            PhaseIIFilm.Mark(17,true);
            yield return MovingFixture(1.95f,false);
            // The former 3.55 m/s walking fixture spanned both sides of the actual
            // capture boundary (.088 m and .123 m) as gait phase varied. Use the
            // same physically incoming test with stronger load, deliberately
            // separated from that transition; no production tuning is involved.
            // 4.40 + 1.39 m/s of walk times the mass ratio is about 5.56 m/s,
            // below the unconditional full-ragdoll threshold of 6.8 m/s.
            yield return MovingFixture(4.40f,true);
            yield return MovingFixture(3.55f,true,true);
            PhaseIIFilm.Mark(17,false);PhaseIIFilm.Mark(18,true);
            Place(new Vector3(0,3.0f,0));InputVector=Vector2.zero;walker.SetOrbit(52f,15f,3.2f);
            PhaseIIFilm.Mark(31,true,"unsupported fall and takeover");bool splitFilm=false;
            int falls=d.FullCount;bool saw=false,rise=false,regained=false;float mass=0;int ticksFull=0,parts=0;
            bool fallFrame=false,riseFrame=false;float handoff=0,protection=0,palm=0,firstHand=-1,braceTilt=0;int palmMask=0;
            var windows=new System.Collections.Generic.List<float>[4];for(int i=0;i<windows.Length;i++)windows[i]=new System.Collections.Generic.List<float>(100);
            double previousWall=Time.realtimeSinceStartupAsDouble,firstNormalWall=-1;int previousFrame=Time.frameCount,previousBand=0;bool sawFine=false;
            for(float t=0;t<10f;t+=Step)
            {
                double nowWall=Time.realtimeSinceStartupAsDouble;float activeStep=Time.fixedDeltaTime;
                int band=activeStep<.006f?1:activeStep<.015f?2:sawFine?3:0;
                if(band==1)sawFine=true;if(band==3&&firstNormalWall<0)firstNormalWall=nowWall;
                // Coroutines may resume across multiple frames around a marker. Retain only
                // same-band consecutive Update samples; never label a capture PTS as frame time.
                if(band==previousBand && Time.frameCount==previousFrame+1 && (band!=3||nowWall-firstNormalWall<=.65))
                    windows[band].Add((float)((nowWall-previousWall)*1000.0));
                previousFrame=Time.frameCount;previousWall=nowWall;previousBand=band;
                if(walker.Fall.OnFootFall)
                {
                    handoff=Mathf.Max(handoff,walker.Fall.HandoffVelocityError);protection=Mathf.Max(protection,walker.Fall.ProtectiveExcursion);palm=Mathf.Max(palm,walker.Fall.PeakPalmCorrection);palmMask|=walker.Fall.RecoveryPalmMask;
                    if(walker.Fall.FirstHandLoadAge>=0)firstHand=walker.Fall.FirstHandLoadAge;
                    braceTilt=Mathf.Max(braceTilt,walker.Fall.PeakChestTiltAtBrace);
                    if(walker.Fall.GettingUp&&!splitFilm){PhaseIIFilm.Mark(31,false);PhaseIIFilm.Mark(32,true,"confirmed getting-up to motor control");splitFilm=true;}
                    saw=true;rise|=walker.Fall.GettingUp;mass=walker.Fall.BodyMass;
                    ticksFull=Mathf.Max(ticksFull,walker.Fall.DrivenTicks);parts=walker.Fall.PartCount;
                    if(c.enabled)Check(false,"body: capsule stayed disabled while full rig owned root");
                    if(!fallFrame && !walker.Fall.GettingUp && walker.Fall.FallAge>.31f)
                    {fallFrame=true;yield return new WaitForEndOfFrame();BodyStill("Animation_Body_Fall");}
                    else if(walker.Fall.GettingUp && !riseFrame)
                    {riseFrame=true;yield return new WaitForEndOfFrame();BodyStill("Animation_Body_Rise");}
                }
                if(saw && !walker.Fall.Active && c.enabled){regained=true;break;}
                yield return null;
            }
            Check(saw && d.FullCount==falls+1 && parts==17 && mass>67 && mass<76 && ticksFull>0,
                $"body: unsupported hard landing created one 17-segment muscle-driven rig (parts={parts}, mass={mass:F2}, ticks={ticksFull})");
            Check(!walker.Health.Dead && rise && regained,"body: authentic contact, settle, local clearance, rise, then capsule reacquired");
            yield return Hold(Vector2.up,.60f);Check(c.enabled && c.isGrounded,"body: walking works after get-up");
            Debug.Log(FormattableString.Invariant($"PHASEII_BODY handoffVelocityErrorMps={handoff:F4} protectiveTargetDeg={protection:F3} recoveryPalmMask={palmMask} peakPalmCorrectionM={palm:F4} firstTruePalmGroundAgeS={firstHand:F3} maxChestTiltAtProtectiveCommandDeg={braceTilt:F2}"));
            if(filmCamera){filmCamera.enabled=false;Destroy(filmCamera);walker.view.fieldOfView=oldViewFov;}
            if(splitFilm)PhaseIIFilm.Mark(32,false);else PhaseIIFilm.Mark(31,false);PhaseIIFilm.Mark(18,false);
            Check(sawFine && Mathf.Abs(initialFixedStep-Time.fixedDeltaTime)<.000001f,"body: high-energy pedestrian contact uses transient solver step and restores exact initial world interval");
            for(int i=0;i<windows.Length;i++){var w=windows[i];w.Sort();float P(float p)=>w.Count>0?w[Mathf.Clamp(Mathf.CeilToInt(w.Count*p)-1,0,w.Count-1)]:float.NaN;
                Debug.Log(FormattableString.Invariant($"PHASEIII_FALL_WALL band={i} samples={w.Count} medianMs={P(.5f):F3} p95Ms={P(.95f):F3} worstMs={P(1f):F3}"));
            }
            if(walker.Fall.FootFrameAudit!=null)Check(walker.Fall.FootFrameAudit.CompareAfterFilm(),
                "body: six stable-frame capsules preserve world geometry, rigidbody ownership, mass, COM and full world inertia of old shape");
            walker.Fall.FootFrameAudit?.Lab.ReplayAfterFilm();
            InputVector=Vector2.zero;floor.SetActive(false);Destroy(floor);Destroy(concrete);Destroy(padding);
            Debug.Log($"ABQ BODY DYNAMICS complete. Passed = {!failed}");
            Application.Quit(failed?1:0);
        }
    }
}
