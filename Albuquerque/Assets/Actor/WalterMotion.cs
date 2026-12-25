using System;
using System.Collections.Generic;
using UnityEngine;

namespace ABQ
{
    /// <summary>
    /// Distance-driven gait for the included bind pose. The controller owns the
    /// root transform. Call Drive once per simulation frame, after collision.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WalterMotion : MonoBehaviour
    {
        public event Action OnStep;

        public const string SteeringGrip = "MesaWheel";
        public const string LeftSteeringGrip = "MesaWheelLeft";
        public const string GripName = "W175Grip";
        public float Crouch { get; set; }
        public float Sneak { get; set; }
        internal float Injury;
        public float Bump { get; set; }
        public float Reach { get; set; }
        public float ReachSide { get; set; }
        public Vector3 ReachTarget { get; set; }
        public float Swim { get; set; }
        public float Stroke { get; set; }
        public float Land { get; set; }
        public float Air { get; set; } = -1;
        public float Climb { get; set; } = -1;
        public float PhonePose { get; set; }
        public Transform Handset { get; set; }
        public const string RevolverGripName = "LCRGrip";
        public Transform Revolver { get; set; }
        public float AimWeight { get; set; }
        public float AimPitch { get; set; }
        public float Kick { get; set; }
        public float ReloadWeight { get; set; }
        internal bool HasKeys, HasCash;
        internal float KeyReach, KeyThrow;
        internal Vector3 KeyTarget;
        internal Vector3 KeyAnchor { get; private set; }
        bool HandlingKeys => HasKeys || HasCash || KeyReach > 0 || KeyThrow > 0;
        internal bool RightHandBusy => HandlingKeys || PhonePose > 0f || (Revolver && Revolver.gameObject.activeSelf);

        const float StepLength = .68f;
        const float Tau = Mathf.PI * 2f;

        // Bind coordinates are expressed in the controller's frame. This makes
        // motion independent of the FBX pre-rotation and the local bone axes.
        sealed class Joint
        {
            readonly WalterMotion actor;
            readonly Transform root;
            readonly Transform bone;
            readonly Quaternion bindRotation;
            public readonly Vector3 Rest;

            public Joint(WalterMotion actor, Transform root, Transform bone)
            {
                this.actor = actor;
                this.root = root;
                this.bone = bone;
                Rest = root.InverseTransformPoint(bone.position);
                bindRotation = Quaternion.Inverse(root.rotation) * bone.rotation;
            }

            public Vector3 Position
            {
                get => root.InverseTransformPoint(bone.position);
                set => bone.position = root.TransformPoint(value);
            }

            Quaternion applied;

            public void Mix(Quaternion target, float weight)
            {
                Rotate(Quaternion.Slerp(applied, target, weight));
            }

            public void Rotate(Quaternion delta)
            {
                applied = delta;
                bone.rotation = actor.poseRotation * delta * bindRotation;
            }

            public Vector3 Offset(Vector3 local) => Position + applied * local;
        }

        sealed class Limb
        {
            readonly Joint thigh, shin, foot, arm, elbow, hand;
            readonly Vector3 upper, lower, bicep, forearm;
            readonly float armLength, forearmLength;
            readonly float upperLength, lowerLength;
            public readonly float Side;
            Vector3 ankle;
            float footPitch;

            public Limb(Func<string, Joint> joint, string suffix)
            {
                thigh = joint("Thigh" + suffix);
                shin = joint("Knee" + suffix);
                foot = joint("Foot" + suffix);
                arm = joint("Arm" + suffix);
                elbow = joint("Elbow" + suffix);
                hand = joint("Hand" + suffix);
                Side = Mathf.Sign(thigh.Rest.x);
                upper = shin.Rest - thigh.Rest;
                lower = foot.Rest - shin.Rest;
                upperLength = upper.magnitude;
                lowerLength = lower.magnitude;
                bicep = elbow.Rest - arm.Rest;
                forearm = hand.Rest - elbow.Rest;
                armLength = bicep.magnitude;
                forearmLength = forearm.magnitude;
            }

            // Preserve a planted foot for half a cycle. During recovery the same
            // velocity at the ends of the Hermite segment prevents a toe snap.
            public float PlaceFoot(float phase, float weight, float stride, float crouch)
            {
                float t = Mathf.Clamp01(2f * phase - 1f);
                float forward = stride * (.475f - 2f * phase + 2f * Ease(t));
                float heel = Ease(1f - phase / .09f) + Ease((phase - .86f) / .12f);
                float roll = Ease((phase - .38f) / .16f) * Ease((.83f - phase) / .17f);
                float rise = Mathf.Sin(t * Mathf.PI);
                footPitch = (19f * roll - 9f * heel) * weight;
                // Use the heel and welt extremities measured in the mesh. Lift
                // the ankle as the shoe pitches around its point of contact.
                float angle = footPitch * Mathf.Deg2Rad;
                float sine = Mathf.Sin(angle);
                float cosine = Mathf.Cos(angle);
                float toeHeight = .0824f * cosine + .204f * sine;
                float heelHeight = .0995f * cosine + (sine > 0f ? .029f : -.081f) * sine;
                float clearance = Mathf.Max(toeHeight, heelHeight) - .0995f;
                float pivot = sine > 0f ? .204f : -.081f;
                float shift = pivot * (1f - cosine) + .089f * sine;
                float width = .093f - .024f * rise + .05f * crouch;
                ankle = Vector3.Lerp(foot.Rest, new Vector3(
                    width * Side, foot.Rest.y + (.067f - .032f * crouch) * rise, forward), weight);
                ankle.z += shift;
                ankle.y += clearance;

                // Restrict the pelvis height so both legs can actually reach the
                // floor. Don't stretch bones to compensate for a long stride.
                Vector3 v = thigh.Position - ankle;
                float reach = upperLength + lowerLength - .001f;
                float vertical = Mathf.Sqrt(Mathf.Max(0f, reach * reach - v.x * v.x - v.z * v.z));
                return Mathf.Max(0f, v.y - vertical);
            }

            // Analytic two-link IK. Targets beyond the reach of a limb are
            // projected onto the reach sphere. Neither bone changes length.
            static void Solve(Joint start, Joint middle, Vector3 u, Vector3 v,
                              float a, float b, Vector3 target, Vector3 pole, float weight)
            {
                Vector3 end = target - start.Position;
                float length = Mathf.Clamp(end.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
                Vector3 axis = end.normalized;
                float along = (a * a - b * b + length * length) / (2f * length);
                float bend = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                Vector3 joint = axis * along + Vector3.ProjectOnPlane(pole, axis).normalized * bend;
                if (weight == 1f)
                {
                    start.Rotate(Quaternion.FromToRotation(u, joint));
                    middle.Rotate(Quaternion.FromToRotation(v, axis * length - joint));
                }
                else
                {
                    start.Mix(Quaternion.FromToRotation(u, joint), weight);
                    middle.Mix(Quaternion.FromToRotation(v, axis * length - joint), weight);
                }
            }

            public void BendLeg(float crouch)
            {
                Solve(thigh, shin, upper, lower, upperLength, lowerLength, ankle,
                    new Vector3(Side * (.12f + .19f * crouch), 0f, 1f), 1f);
                foot.Rotate(Quaternion.Euler(footPitch, 0f, 0f));
            }

            public void Relax(bool sofa,float breath)
            {
                // Leave one knee raised and let the other leg rest on its heel.
                bool bent=sofa?Side<0:Side>0;
                float tuck=bent?(sofa?.31f:.095f):(sofa?.145f:.025f);
                float spread=sofa?(bent?.148f:.032f):.052f*Side;
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,
                    foot.Rest+new Vector3(spread,tuck,-.037f),
                    new Vector3(Side*(sofa?.22f:.55f),0,1),1);
                foot.Rotate(Quaternion.Euler(22,Side*22,Side*7));
                if(Side>0 || sofa)
                {
                    Vector3 palm=new(.026f*Side,1.10f+Side*.067f,(sofa && Side<0?.145f:.178f)+breath*.004f);
                    ReachPalm(palm,new Vector3(-Side,-.25f,0),1);
                }
                else ReachPalm(new Vector3(-.325f,.91f,-.062f),new Vector3(.24f,-1,0),1);
            }

            public void TakeSeat(Pose cabin,Quaternion rim,float seat,float pedal,Transform handset,float phone,VehicleSeatRig rig=null)
            {
                // Bring the right shoe across the sill first. The left stays on
                // the pavement until the driver's weight moves to the cushion.
                bool right=Side>0;
                float step=Ease((seat-(right?.025f:.34f))/.63f);
                float lift=Mathf.Sin(Mathf.PI*step);
                float brake=right?Ease(-pedal*2.7f):0;
                Vector3 shoe=right
                    ? new Vector3(-.287f-.147f*brake,.547f,.639f-.022f*brake)
                    : new Vector3(-.548f,.531f,.637f);
                Vector3 ground=new(-1.47f,.10f,.15f-foot.Rest.x);
                if(rig!=null)
                {
                    // Artist targets are pedal/foot-rest contact surfaces, not
                    // anatomical ankles. Add the measured shoe height and
                    // retreat the right ankle so its sole stays above the mat.
                    shoe=right?Vector3.Lerp(rig.Gas,rig.Brake,brake)+new Vector3(0,.061f-.006f*brake,-.10f)
                        :rig.FootRest+new Vector3(0,.110f,-.09f);
                    ground=rig.Threshold+new Vector3(0,.10f,-foot.Rest.x);
                }
                Vector3 heel=Vector3.Lerp(ground,shoe,step);
                heel.y+=lift*(right?.221f:.298f);
                heel.z+=lift*(right?.044f:.091f);
                Vector3 pole=new(Side*.37f+brake*.27f,.84f*step,1);
                if(rig!=null)
                {
                    // Independent knee bend for the lower dashboard and
                    // narrow cabin. Retain the outside step while boarding.
                    // Preserve real limb lengths. The lowered footwell and
                    // rearward H-point now permit lower, separated knees.
                    Vector3 compact=right?new Vector3(.32f+.30f*brake,.85f-.05f*brake,.24f+.05f*brake):
                        new Vector3(-.49f,.91f,.20f);
                    pole=Vector3.Lerp(pole,compact,step);
                }
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,
                    cabin.position+cabin.rotation*heel,pole,1);
                float pitch=rig==null?(right?-20+5*Mathf.Abs(pedal):-4):(right?-23+3*brake:-15);
                foot.Rotate(cabin.rotation*Quaternion.Euler(pitch*step-9*lift,90*(1-step),0));

                // Brace against the inside door pull before taking the rim.
                // Follow the wheel's tilted axis, so the upper hand also
                // travels forward as it goes over the top of the wheel.
                var wheel=rim*Quaternion.Euler(20.05f,0,Side*28);
                // Wrist offset and curled fingers are baked together in aztek_grip.py.
                var wrist=new Vector3(-.39f,1.043f,.61f)+wheel*new Vector3(Side*.196016f,-.04f,-.067509f);
                Vector3 pull=new(-1.32f,.824f,.54f);
                if(rig!=null)
                {
                    wrist=rig.Wheel+rim*((right?rig.GripR:rig.GripL)-rig.Wheel);
                    wheel=rim*rig.WheelOrientation*Quaternion.Euler(0,0,Side*28);
                    pull=rig.DoorPull;
                }
                float grasp=right?1:Ease((seat-.43f)/.46f);
                float strength=right?Ease((seat-.19f)/.52f):Ease(seat/.22f);
                var target=cabin.position+cabin.rotation*Vector3.Lerp(pull,wrist,grasp);
                bool reading=right && phone>0;
                Quaternion deviceAngle=Quaternion.identity;
                if(reading)
                {
                    // In car coordinates: above and right of the rim, in front of the
                    // cockpit near plane, screen toward the driver's eyes, not the dash.
                    deviceAngle=cabin.rotation*Quaternion.Euler(22,27,-4);
                    var centre=cabin.position+cabin.rotation*(rig==null?new Vector3(-.175f,1.235f,.555f):rig.Wheel+new Vector3(.20f,.19f,-.055f));
                    target=Vector3.Lerp(target,centre+deviceAngle*Wrist,phone);
                    // Retract toward the driver before the handset becomes visible;
                    // a straight wheel-to-screen blend cuts through the tilted rim.
                    float away=.10f*Ease(phone/.14f)*(1-Ease((phone-.22f)/.78f));
                    target-=cabin.rotation*Vector3.forward*away;
                }
                Solve(arm,elbow,bicep,forearm,armLength,forearmLength,target,
                    new Vector3(Side*.55f,-.81f,-.44f),strength);
                var brace=Quaternion.FromToRotation(forearm,target-arm.Position);
                var wristAngle=Quaternion.Slerp(brace,cabin.rotation*wheel*CarryGrip,grasp);
                if(reading)wristAngle=Quaternion.Slerp(wristAngle,deviceAngle*Grip,phone);
                hand.Mix(wristAngle,strength);
                if(reading)
                {
                    // Bind the existing prop to the FINAL seated wrist, not the earlier
                    // standing pose; this also follows IK reach limits on either skin.
                    var rotation=wristAngle*Quaternion.Inverse(Grip);
                    handset.SetLocalPositionAndRotation(hand.Position-rotation*Wrist,rotation);
                }
            }

            void ReachPalm(Vector3 contact, Vector3 direction, float weight)
            {
                Vector3 wrist = contact - direction.normalized * .078f;
                Solve(arm, elbow, bicep, forearm, armLength, forearmLength, wrist,
                    new Vector3(Side * .63f, -.8f, -.58f), weight);
                hand.Mix(Quaternion.FromToRotation(forearm, direction), weight);
            }

            // Support the body while it rolls into a seated/kneeling position and
            // transfers weight to its feet. These are the same IK lengths as walking.
            public void RiseBrace(bool faceUp,float weight)
            {
                float z=faceUp?.31f:.08f;
                var heel=new Vector3(Side*.14f,.106f,z);
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,heel,
                    new Vector3(Side*.2f,.15f,1),weight);
                foot.Mix(Quaternion.identity,weight);
                var palm=new Vector3(Side*.245f,.09f,faceUp?-.285f:.50f);
                ReachPalm(palm,Vector3.down,weight);
            }

            // Moving exit: the left foot and palm find the sill/frame while the
            // right leg stays bent to push; neither foot goes to a standing pose.
            public void BailoutBrace(float gather,float push,VehicleSeatRig rig=null)
            {
                bool left=Side<0;
                var footTarget=Vector3.Lerp(left?new Vector3(-.90f,.29f,.08f):new Vector3(-.53f,.22f,.46f),
                    left?new Vector3(-1.32f,.58f,.06f):new Vector3(-.94f,.54f,.40f),push);
                if(rig!=null)
                {
                    var inner=left?Vector3.Lerp(rig.Seat,rig.Threshold,.48f):rig.FootRest;
                    inner.y=left?.29f:Mathf.Min(.32f,inner.y);
                    var outer=rig.Threshold+new Vector3(left?.12f:.49f,.55f,left?-.09f:.25f);
                    footTarget=Vector3.Lerp(inner,outer,push);
                }
                float blend=Mathf.Clamp01(gather*1.4f);
                Solve(thigh,shin,upper,lower,upperLength,lowerLength,footTarget,
                    new Vector3(-.75f,.23f,left?.65f:.95f),blend);
                foot.Mix(Quaternion.Euler(12f*push,-40f*push,Side*9f),blend);
                var brace=left?new Vector3(-.80f,1.12f,.36f):new Vector3(-.63f,.99f,.47f);
                var release=left?new Vector3(-1.64f,1.04f,.19f):new Vector3(-1.08f,1.15f,.47f);
                if(rig!=null)
                {
                    brace=left?rig.DoorPull:rig.Wheel+new Vector3(-.16f,-.04f,0);
                    release=rig.Threshold+new Vector3(left?-.14f:.40f,left?1.04f:1.15f,left?.04f:.32f);
                }
                var palm=Vector3.Lerp(brace,release,push);
                ReachPalm(palm,left?Vector3.left:new Vector3(-.5f,-.6f,.6f),blend);
            }

            public float BailoutLow=>Mathf.Min(thigh.Position.y-.09f,shin.Position.y-.09f,
                foot.Position.y-.08f,arm.Position.y-.065f,elbow.Position.y-.065f,hand.Position.y-.06f);

            // Both grips curl the index around the same edge in wrist space.
            // The ring hangs from the underside of that finger.
            static readonly Vector3 Ring = new(-.027f, -.119f, .029f);

            public Vector3 HoldKeys(Vector3 target, float reach, float toss, float blend, float swing)
            {
                var wrist = new Vector3(.138f, -.464f, .171f + .065f * swing);
                var twist = Quaternion.Euler(-14f - 6f * swing, 9f, -4f);
                if (toss > 0)
                {
                    // Pass through the release at .75, finishing above it at .84.
                    float back = Ease(toss / .4f);
                    float forward = Ease((toss - .4f) / .44f);
                    wrist = Vector3.Lerp(wrist, new Vector3(.16f, -.365f, -.319f), back);
                    wrist = Vector3.Lerp(wrist, new Vector3(.065f, .022f, .542f), forward);
                    twist = Quaternion.Euler(-14f + 48f * back - 124f * forward, 6f, -8f);
                }
                wrist += arm.Position;
                var contact = Quaternion.Euler(-6f, -10f, 4f);
                wrist = Vector3.Lerp(wrist, target - contact * Ring, reach);
                wrist.y += .12f * Mathf.Sin(Mathf.PI * reach);
                Solve(arm, elbow, bicep, forearm, armLength, forearmLength, wrist,
                    new Vector3(.74f, -.52f, -.63f), blend);
                hand.Mix(Quaternion.Slerp(twist, contact, reach), blend);
                return hand.Offset(Ring);
            }

            public void Action(WalterMotion actor, float air, float impact, float sneak,
                               float water, float effort, float climb, float wave)
            {
                // SwingArm has already attached the prop to this wrist.
                bool holding = Side > 0 && actor.RightHandBusy;
                if (air > 0)
                {
                    bool lead = actor.lead == Side;
                    thigh.Mix(Quaternion.Euler(lead ? -49f : 5f, 0, Side * 4f), air);
                    shin.Mix(Quaternion.Euler(lead ? 19f : 63f, 0, Side * 5f), air);
                    foot.Mix(Quaternion.Euler(lead ? 8f : 60f, 0, 0), air);
                    if (!holding)
                    {
                        arm.Mix(Quaternion.Euler(lead ? 28f : -44f, 0, Side * 23f), air);
                        var reach = Quaternion.Euler(lead ? 0f : -81f, 0, Side * 16f);
                        elbow.Mix(reach, air);
                        hand.Mix(reach, air);
                    }
                }
                if (!holding && impact > 0)
                {
                    arm.Mix(Quaternion.Euler(14f, 0, Side * 28f), impact);
                    var catchFall = Quaternion.Euler(-17f, 0, Side * 36f);
                    elbow.Mix(catchFall, impact);
                    hand.Mix(catchFall, impact);
                }
                if (!holding && sneak > 0)
                {
                    var ready = Quaternion.Euler(-29f + 12f * wave, 0, Side * 8f);
                    elbow.Mix(ready, sneak);
                    hand.Mix(ready, sneak);
                }
                if (water > 0) Paddle(actor.swimCycle, effort, water);
                if (climb > 0) Ladder(actor.transform, actor.Climb, climb);
                if (!holding && actor.Reach > 0 && actor.ReachSide * Side > 0)
                {
                    Vector3 grip = actor.transform.InverseTransformPoint(actor.ReachTarget);
                    ReachPalm(grip, grip - arm.Position, actor.Reach);
                }
                float bracing = Mathf.Clamp01(actor.Bump * Side);
                if (!holding && bracing > 0)
                {
                    arm.Mix(Quaternion.Euler(17f, 0, -Side * 7f), bracing);
                    var tuck = Quaternion.Euler(-58f, Side * -28f, 0);
                    elbow.Mix(tuck, bracing);
                    hand.Mix(tuck, bracing);
                }
            }

            void Paddle(float cycle, float effort, float weight)
            {
                // Both hands sweep out, pull, then come together under the
                // chest. The heels recover on the pull and kick on extension.
                float p = cycle * Tau;
                float scull = Mathf.Sin(p + Side * .42f);
                float sweep = Mathf.Sin(Mathf.PI * Mathf.Clamp01(cycle / .69f));
                float pull = Ease((cycle - .13f) / .42f) - Ease((cycle - .62f) / .38f);
                Vector3 idle = new Vector3(Side * (.44f + .092f * scull),
                    1.24f + .042f * Mathf.Cos(p), .24f - .11f * scull);
                Vector3 swim = new Vector3(Side * (.083f + .547f * sweep * sweep),
                    1.345f - .18f * pull, .768f - .561f * pull);
                Vector3 palm = Vector3.Lerp(idle, swim, effort);
                ReachPalm(palm, new Vector3(Side * (.47f - 1.13f * effort * pull),
                    -.25f - .41f * pull, 1f), weight);

                float fold = Ease((cycle - .26f) / .31f) - Ease((cycle - .62f) / .28f);
                float kick = Mathf.Sin(Mathf.PI * Mathf.Clamp01((cycle - .52f) / .39f));
                Vector3 tread = new Vector3(Side * (.208f + .08f * scull),
                    -.62f + .094f * Side * Mathf.Cos(p), -.15f - .19f * Side * Mathf.Sin(p));
                Vector3 frog = new Vector3(Side * (.028f + .29f * kick),
                    -.287f + .31f * fold, -.742f + .368f * fold);
                Vector3 heel = thigh.Position + Vector3.Lerp(tread, frog, effort);
                Solve(thigh, shin, upper, lower, upperLength, lowerLength, heel,
                    new Vector3(Side * (.58f + fold), -.88f * effort, 1f - .48f * effort), weight);
                foot.Mix(Quaternion.Euler(45f + effort * (83f - 59f * fold), Side * 17f * fold, 0), weight);
            }

            void Ladder(Transform root, float t, float weight)
            {
                // Rails have a radius of 25 cm. Hands alternate along the straight
                // section before sliding around the curved return onto the deck.
                float right = Side > 0 ? 1f : 0f;
                float step = Mathf.Clamp01((t - .18f) / .59f);
                float slide = step - Mathf.Sin(step * Tau * 3 + right * Mathf.PI) / (3 * Tau);
                float arc = Mathf.PI * Ease((t - .32f - .055f * right) / .55f);
                Vector3 palm = new Vector3(10.875f + Side * .285f,
                    Mathf.Min(.371f, .021f + 1.47f * slide) + .257f * Mathf.Sin(arc),
                    14.98f - .25f * Mathf.Cos(arc));
                ReachPalm(root.InverseTransformPoint(palm), new Vector3(0, -.26f, 1),
                    weight * Ease((.91f - t - .044f * right) / .17f));

                // Alternate feet on the 281 mm spaced rungs. Each shoe stays
                // anchored until its next upstroke, with room for the toe.
                float a = Ease((t - .23f - .112f * (1f - right)) / .109f);
                float b = Ease((t - .47f - .112f * (1f - right)) / .109f);
                float c = Ease((t - .716f - .112f * (1f - right)) / .105f);
                float lift = Mathf.Sin(Mathf.PI * (a + b + c));
                float rung = -1.051f - .281f * right + .562f * (a + b);
                Vector3 shoe = new Vector3(10.875f + Side * .125f,
                    Mathf.Lerp(Mathf.Min(-.183f, rung + .025f), .015f, c) + .101f + .116f * Mathf.Abs(lift),
                    14.62f - .102f * Mathf.Abs(lift) + .594f * c);
                Solve(thigh, shin, upper, lower, upperLength, lowerLength, root.InverseTransformPoint(shoe),
                    new Vector3(Side * .73f, 0f, 1f), weight);
                foot.Mix(Quaternion.Euler(11f * Mathf.Abs(lift), 0f, 0f), weight);
            }

            // The hand shape in SourceArt/Recipes/handset_grip.py uses this
            // wrist position and bind-to-device rotation, in metres here.
            static readonly Vector3 Wrist = new Vector3(.065f, -.059f, -.011f);
            static readonly Quaternion Grip =
                Quaternion.AngleAxis(-21f, Vector3.forward) *
                Quaternion.AngleAxis(25f, Vector3.up) *
                Quaternion.LookRotation(Vector3.up, Vector3.right);

            // lcr_grip.py authors the shape in prop space, relative to this wrist.
            static readonly Vector3 CarryWrist = new(.007f, .005f, -.075f);
            static readonly Quaternion CarryGrip = Quaternion.AngleAxis(-90f, Vector3.right);

            public void SwingArm(float wave, float trailing, float weight, float breath, float yaw,
                                 Transform handset, float pose, float crouch, WalterMotion armed)
            {
                // A forward leg is counter-balanced by the opposite arm.
                float swing = wave * (15f - 9f * crouch) * weight;
                float curl = trailing * weight * 6f;
                float spread = Side * (1.25f + 1.1f * weight + breath * .28f + 6f * crouch);
                var shoulder = Quaternion.Euler(swing + .55f * breath + 19f * crouch, yaw, spread);
                var forearm = Quaternion.Euler(swing + curl - 3.5f * weight - 34f * crouch, yaw, spread);
                var wrist = Quaternion.Euler(swing + 1.32f * curl - 2.8f * weight - 29f * crouch, yaw, spread);
                bool holding = Side > 0f && pose > 0f;
                if (holding)
                {
                    // Lift the forearm first, then bring the elbow in. The
                    // shoulder still carries the breath and footfall motion.
                    var sway = Quaternion.Euler(.8f * breath + wave * weight, .36f * yaw, 0f);
                    var reach = Vector3.Lerp(new Vector3(.115f, -.212f, .114f),
                        new Vector3(.071f, -.119f, .222f), crouch);
                    shoulder = Quaternion.Slerp(shoulder, sway * Quaternion.FromToRotation(
                        elbow.Rest - arm.Rest, reach), Ease((pose - .14f) / .86f));
                    forearm = Quaternion.Slerp(forearm, sway * Quaternion.FromToRotation(
                        hand.Rest - elbow.Rest, new Vector3(-.112f, .085f, .255f)), Ease(pose / .95f));
                    wrist = Quaternion.Slerp(wrist, sway * Quaternion.Euler(34f, 18f, -1f) * Grip,
                        Ease(pose / .95f));
                }
                if (armed && Side > 0f)
                {
                    float aim = Mathf.Clamp01(armed.AimWeight);
                    float kick = Mathf.Clamp01(armed.Kick);
                    float reload = Mathf.Clamp01(armed.ReloadWeight);
                    // Carry low, with a damped swing and clearance outside the thigh.
                    float sway = .45f * swing + .6f * breath;
                    shoulder = Quaternion.Euler(sway - 2f + 19f * crouch, yaw, spread + 3f);
                    forearm = Quaternion.Euler(sway - 9f - 34f * crouch, yaw, spread + 2f);
                    var carry = Quaternion.Euler(68f + sway - 29f * crouch, 6f + yaw, -6f);
                    var pitch = Quaternion.AngleAxis(armed.AimPitch, Vector3.right);
                    var upperArm = elbow.Rest - arm.Rest;
                    var lowerArm = hand.Rest - elbow.Rest;
                    shoulder = Quaternion.Slerp(shoulder, Quaternion.FromToRotation(upperArm,
                        pitch * new Vector3(.041f, -.070f + .015f * kick, .25f)), aim);
                    forearm = Quaternion.Slerp(forearm, Quaternion.FromToRotation(lowerArm,
                        pitch * new Vector3(-.109f, .094f + .024f * kick, .249f)), aim);
                    carry = Quaternion.Slerp(carry, pitch, aim);
                    carry *= Quaternion.Euler(-11f * kick, .9f * kick, 1.5f * kick);
                    // Bring the prop across the body and roll it to the side.
                    shoulder = Quaternion.Slerp(shoulder, Quaternion.FromToRotation(upperArm,
                        new Vector3(.049f, -.211f, .130f)), reload);
                    forearm = Quaternion.Slerp(forearm, Quaternion.FromToRotation(lowerArm,
                        new Vector3(-.146f, .034f, .244f)), reload);
                    wrist = Quaternion.Slerp(carry, Quaternion.Euler(9f, -39f, -45f), reload) * CarryGrip;
                }
                arm.Rotate(shoulder);
                elbow.Rotate(forearm);
                hand.Rotate(wrist);
                if (holding)
                {
                    var rotation = wrist * Quaternion.Inverse(Grip);
                    handset.SetLocalPositionAndRotation(hand.Position - rotation * Wrist, rotation);
                }
                else if (armed && Side > 0f)
                {
                    var rotation = wrist * Quaternion.Inverse(CarryGrip);
                    armed.Revolver.SetLocalPositionAndRotation(hand.Position - rotation * CarryWrist, rotation);
                }
            }
        }

        // The controller owns the root. Bone posing only changes its descendants.
        Quaternion poseRotation;
        Joint hips, spine, chest, neck, head;
        Limb first, second;
        Cast cast;
        SkinnedMeshRenderer revolverHand;
        int revolverIndex;
        float holdWheel;
        float lastLeftWheel;
        readonly List<(SkinnedMeshRenderer skin, int both, int left)> wheelGrips = new();
        readonly List<(SkinnedMeshRenderer skin, int index)> grips = new();
        float phase = .25f, walk, seconds, lastYaw, turn;
        bool attempted, jumping;
        float swimCycle, effort, lead;


        static float Ease(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        bool Bind()
        {
            attempted = true;
            cast = GetComponent<Cast>();
            var joints = new Dictionary<string, Transform>();
            foreach (Transform item in GetComponentsInChildren<Transform>(true))
            {
                if (item.name.StartsWith("WW_", StringComparison.Ordinal))
                    joints[item.name.Substring(3)] = item;
            }
            Joint Create(string id) => new Joint(this, transform, joints[id]);
            try
            {
                var a = new Limb(Create, "L");
                var b = new Limb(Create, "R");
                spine = Create("Spine");
                chest = Create("Chest");
                neck = Create("Neck");
                head = Create("Head");
                hips = Create("Hips");
                first = a;
                second = b;
            }
            catch (KeyNotFoundException e)
            {
                Debug.LogError("Walter requires the original skeleton with Optimize Game Objects off. " +
                               e.Message, this);
                return false;
            }
            lastYaw = transform.eulerAngles.y;
            foreach (var renderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (!renderer.sharedMesh) continue;
                int index = renderer.sharedMesh.GetBlendShapeIndex(GripName);
                if (index >= 0) grips.Add((renderer, index));
                int wheel = renderer.sharedMesh.GetBlendShapeIndex(SteeringGrip);
                if (wheel >= 0)
                {
                    int left = renderer.sharedMesh.GetBlendShapeIndex(LeftSteeringGrip);
                    wheelGrips.Add((renderer, wheel, left));
                    if (Probe.Active && left < 0) Debug.LogError("ABQ TEST missing left steering grip on " + renderer.name, this);
                }
                int lcr = renderer.sharedMesh.GetBlendShapeIndex(RevolverGripName);
                if (lcr >= 0)
                {
                    revolverHand = renderer;
                    revolverIndex = lcr;
                }
            }
            if (Probe.Active && wheelGrips.Count < 2)
                Debug.LogError("ABQ TEST missing MesaWheel grip on a driver mesh.", this);
            if (Probe.Active && grips.Count < 2)
                Debug.LogError($"ABQ TEST missing W175Grip. Found {grips.Count} hand meshes for two actors.", this);
            return true;
        }

        // Pose the common skeleton in its own frame, then place the hips on the
        // cushion. The controller and the player's free camera never leave the floor.
        internal void Recline(bool sofa,float dt)
        {
            Drive(0,dt);
            if(hips==null)return;
            poseRotation=transform.rotation;
            float breath=Mathf.Sin(seconds*1.35f);
            hips.Position=hips.Rest;
            hips.Rotate(Quaternion.identity);
            spine.Rotate(Quaternion.Euler(2,0,0));
            chest.Rotate(Quaternion.Euler((sofa?10:12)+breath*.85f,0,0));
            neck.Rotate(Quaternion.Euler(20,sofa?17:-13,0));
            head.Rotate(Quaternion.Euler(16,sofa?28:-26,-5));
            first.Relax(sofa,breath);
            second.Relax(sofa,breath);
            if(sofa)cast.PoseEyes(1,0);
            Vector3 position=sofa?new Vector3(.026f,.625f,-4.122f):new Vector3(13.23f,.889f,5.697f);
            hips.Position=transform.InverseTransformPoint(position);
            hips.Rotate(Quaternion.Inverse(poseRotation)*
                Quaternion.LookRotation(Vector3.up,sofa?Vector3.right:Vector3.forward));
        }

        // Absolute joint pitches fit the measured compact El Camino seat.
        // Keep the head almost level, let the pelvis slide forward on the
        // cushion and settle the back into a low seated slouch. No bone scale
        // or model visibility change; all limb IK contacts remain authored.
        const float ElCaminoHipPitch=20f,ElCaminoSpinePitch=-64f,ElCaminoChestPitch=-58f,
            ElCaminoNeckPitch=30f,ElCaminoHeadPitch=-12f;
        static float ElCaminoSeatFit(float seat,VehicleSeatRig rig)=>rig==null?0:Ease((seat-.38f)/.42f);

        internal void Motorist(float seat,float steer,float pedal,float dt,VehicleSeatRig rig=null)
        {
            holdWheel=100*Ease((seat-.38f)/.48f);
            Drive(0,dt);
            holdWheel=0;
            if(hips==null || seat<=0)return;
            poseRotation=transform.rotation;
            // Car moves the controller from the doorstep to the vehicle origin.
            // Express the fixed contact points in this moving skeletal frame.
            var rotation=Quaternion.Euler(0,90*(seat-1),0);
            var cabin=new Pose(rotation*((rig==null?new Vector3(1.47f,0,-.15f):-rig.Threshold)*(1-seat)),rotation);
            float duck=Ease(seat/.32f)*(1-Ease((seat-.37f)/.54f));
            float breath=Mathf.Sin(seconds*1.35f);
            // Lower the hips before the crown passes under the door frame.
            float fit=ElCaminoSeatFit(seat,rig);
            Vector3 seated=rig==null?new Vector3(-.39f,.695f,.155f):Vector3.Lerp(rig.Seat,rig.Pelvis,fit);
            float height=Mathf.SmoothStep(hips.Rest.y,seated.y,seat/.34f);
            hips.Position=rotation*new Vector3(seated.x*seat,height,seated.z*seat);
            hips.Rotate(Quaternion.Euler(Mathf.Lerp(12*duck-6*seat,ElCaminoHipPitch,fit),0,-6*duck*(1-fit)));
            spine.Rotate(Quaternion.Euler(Mathf.Lerp(34*duck+5*seat,ElCaminoSpinePitch,fit),0,-17*duck*(1-fit)));
            chest.Rotate(Quaternion.Euler(Mathf.Lerp(35*duck+seat*(4+.65f*breath),ElCaminoChestPitch+.35f*breath,fit),
                -8*duck+steer*3,-16*duck*(1-fit)));
            float phone=seat==1f && Handset ? Ease(PhonePose) : 0f;
            neck.Rotate(Quaternion.Euler(Mathf.Lerp(28*duck+11*seat,ElCaminoNeckPitch,fit)+3*phone,
                steer*7+3*phone,-12*duck*(1-fit)));
            head.Rotate(Quaternion.Euler(Mathf.Lerp(17*duck+seat*(2+.4f*breath),ElCaminoHeadPitch+.4f*breath,fit)+6*phone,
                steer*14-14*duck+5*phone,-6*duck*(1-fit)));
            Quaternion rim=Quaternion.AngleAxis(-94*steer,rig==null?new Vector3(0,-.343f,.939f):rig.WheelAxis);
            first.TakeSeat(cabin,rim,seat,pedal,Handset,phone,rig);
            second.TakeSeat(cabin,rim,seat,pedal,Handset,phone,rig);
        }

        // A separate quick dismount, not reverse playback of the parked exit.
        // Root follows the sprung car throughout; the rig braces, gathers its
        // feet on the threshold and pushes out laterally from a crouched seat.
        internal void Bailout(float progress,float dt,VehicleSeatRig rig=null)
        {
            float gather=Ease((progress-.08f)/.47f);
            float push=Mathf.Pow(Mathf.Clamp01((progress-.54f)/.46f),1.65f);
            Motorist(Mathf.Lerp(1f,.20f,gather),0,0,dt,rig);
            if(hips==null)return;
            poseRotation=transform.rotation;
            var braced=new Vector3(-.39f-.43f*gather-.43f*push,
                .695f+.09f*gather+.075f*push,.155f+.04f*push);
            if(rig!=null)braced=Vector3.Lerp(rig.Pelvis,rig.Seat,gather)+new Vector3((rig.Threshold.x-rig.Seat.x)*.40f*(gather+push),
                .09f*gather+.075f*push,.04f*push);
            float fit=rig==null?0:1-gather;
            hips.Position=braced;
            hips.Rotate(Quaternion.Euler(Mathf.Lerp(-6f+11f*gather,ElCaminoHipPitch,fit),-38f*gather,23f*gather+32f*push));
            spine.Rotate(Quaternion.Euler(Mathf.Lerp(5f+17f*gather,ElCaminoSpinePitch,fit),-34f*gather,32f*gather+39f*push));
            chest.Rotate(Quaternion.Euler(Mathf.Lerp(4f+15f*gather,ElCaminoChestPitch,fit),-28f*gather,31f*gather+42f*push));
            neck.Rotate(Quaternion.Euler(Mathf.Lerp(11f-4f*gather,ElCaminoNeckPitch,fit),-22f*gather,21f*gather+36f*push));
            head.Rotate(Quaternion.Euler(Mathf.Lerp(2f,ElCaminoHeadPitch,fit),-22f*gather,12f*gather+35f*push));
            first.BailoutBrace(gather,push,rig);second.BailoutBrace(gather,push,rig);
            // During the final push (not at the physics hand-off), lift any
            // unusually low bent limb clear of the sill/road. The pelvis and
            // dependent bones remain a continuous animated pose.
            float low=Mathf.Min(first.BailoutLow,second.BailoutLow,hips.Position.y-.127f,
                spine.Position.y-.12f,chest.Position.y-.14f,head.Position.y-.105f);
            hips.Position+=Vector3.up*Mathf.Min(.17f,Mathf.Max(0,.35f-low))*Ease((push-.35f)/.65f);
        }

        // Called only after the physics bodies have stopped and their final pose
        // is captured. Face-up starts in a seated push; face-down starts on hands
        // and knees. Both transfer to the existing crouch/standing procedural rig.
        internal void RiseFromFall(float progress,bool faceUp,float dt)
        {
            float brace=1-Ease((progress-.23f)/.38f);
            float extend=Ease((progress-.53f)/.47f);
            Crouch=1-extend;
            Drive(0,dt);
            if(hips==null || brace<=0)return;
            poseRotation=transform.rotation;
            var low=new Vector3(0,faceUp?.275f:.38f,faceUp?-.12f:-.06f);
            hips.Position=Vector3.Lerp(hips.Position,low,brace);
            hips.Rotate(Quaternion.Euler(Mathf.Lerp(48f*Crouch,faceUp?-18f:72f,brace),0,0));
            spine.Rotate(Quaternion.Euler(Mathf.Lerp(59f*Crouch,faceUp?8f:77f,brace),0,0));
            chest.Rotate(Quaternion.Euler(Mathf.Lerp(66f*Crouch,faceUp?18f:72f,brace),0,0));
            neck.Rotate(Quaternion.Euler(Mathf.Lerp(24f*Crouch,faceUp?32f:34f,brace),0,0));
            head.Rotate(Quaternion.Euler(Mathf.Lerp(7f*Crouch,faceUp?20f:16f,brace),0,0));
            first.RiseBrace(faceUp,brace);second.RiseBrace(faceUp,brace);
        }

        internal void ResetLocomotion()
        {
            lastYaw=transform.eulerAngles.y;
            walk=turn=effort=0;
            phase=.25f;
            jumping=false;
        }

        public void Drive(float actualSpeed, float deltaTime)
        {
            if (deltaTime <= 0f || (hips == null && (attempted || !Bind()))) return;
            float dt = Mathf.Min(.15f, deltaTime);
            float speed = Mathf.Clamp(actualSpeed, 0f, 2.2f);
            seconds = Mathf.Repeat(seconds + dt, 200f * Mathf.PI);
            float yaw = transform.eulerAngles.y;
            float angular = Mathf.Clamp(Mathf.DeltaAngle(lastYaw, yaw) / dt, -360f, 360f);
            turn = Mathf.Lerp(turn, angular / 360f, 1f - Mathf.Exp(-dt * 9f));
            lastYaw = yaw;

            // Match foot travel and cadence as the shorter steps take over.
            bool keys = HandlingKeys && PhonePose <= 0 && !(Revolver && Revolver.gameObject.activeSelf)
                && Swim <= 0 && Climb < 0 && Air < 0;
            Vector3 keyPoint = keys ? transform.InverseTransformPoint(KeyTarget) : Vector3.zero;
            float reach = keys ? Mathf.Clamp01(KeyReach) : 0f;
            float toss = keys ? Mathf.Clamp01(KeyThrow) : 0f;
            float follow = Ease((toss - .4f) / .44f);
            float wind = Ease(toss / .4f) - follow;
            float finish = Ease((1f - toss) / .18f);
            float stoop = reach * Mathf.InverseLerp(1.27f, 0f, keyPoint.y);
            float crouch = Mathf.Max(Mathf.Clamp01(Crouch), stoop);
            float water = Mathf.Clamp01(Swim);
            float climb = Climb < 0 ? 0 : Ease(Climb / .18f) * Ease((1f - Climb) / .16f);
            float sneak = Mathf.Clamp01(Sneak) * (1f - crouch);
            float impact = Mathf.Clamp01(Land);
            float bump = Mathf.Clamp(Bump, -1, 1);
            if (Air >= 0 && !jumping) lead = Mathf.Cos(phase * Tau) >= 0 ? first.Side : second.Side;
            jumping = Air >= 0;
            float air = jumping ? Ease(Air / .33f) * Ease((1f - Air) / .31f) : 0f;
            if (water > 0)
            {
                effort = Mathf.MoveTowards(effort, Mathf.Clamp01(Stroke), dt * 3f);
                swimCycle = Mathf.Repeat(swimCycle + dt * (.56f + .32f * effort), 1f);
            }
            else effort = 0f;
            float limp = Injury * (1f-water) * (1f-crouch) * (1f-air);
            float stride = StepLength * (1f - .52f * crouch - .31f * sneak) * (1f-.22f*limp);
            float target = Mathf.Clamp01(speed / (1.18f - .59f * crouch - .4f * sneak));
            walk = Mathf.Lerp(walk, target, 1f - Mathf.Exp(-dt * (target > walk ? 19f : 13f)));
            float next = phase + speed * dt / (2f * stride);
            bool strike = (phase < .5f && next >= .5f) || next >= 1f;
            phase = Mathf.Repeat(next, 1f);
            if (strike && walk > .25f && !jumping && water == 0 && Climb < 0) OnStep?.Invoke();

            // Sample after OnStep: callbacks may move the controller, but posing the skeleton does not.
            poseRotation = transform.rotation;
            float p = phase * Tau;
            float wave = Mathf.Cos(p);
            float balance = Mathf.Sin(p);
            float breath = Mathf.Lerp(Mathf.Sin(seconds * 1.57f),2.3f*Mathf.Sin(seconds*3.1f),limp);
            float lean = Mathf.Sin(seconds * .81f) * (1f - walk);
            float hipYaw = -first.Side * wave * walk * 5.3f;
            float lateral = first.Side * balance * walk;
            float shoulderYaw = -hipYaw * 1.05f + 4f * turn + .75f * lean;
            float down = (.005f + .043f * wave * wave) * walk * (1f - .65f * sneak);
            float dip = .156f * sneak + .165f * impact + .09f * climb + .028f * Mathf.Abs(bump);
            float bend = 15f * sneak + 18f * impact + 14f * climb + 8f * air;
            float swimPitch = 15f + 50f * effort;
            float bob = .025f * Mathf.Sin(swimCycle * Tau - 1.7f);
            // Protect one leg on its weight-bearing half of the stride.
            float load = limp * walk * Mathf.Max(0,first.Side*balance);
            dip += .063f*load + .022f*limp;
            bend += 8*limp + 6*load;
            lateral += .48f*limp + .43f*load;
            float roll = -lateral * 2.4f - bump * 6f - 4*load;
            float brace = 21f * bump - 11f * Reach * ReachSide;
            brace += -16f * reach + 13f * wind - 17f * follow * finish;
            // Sit back into the heels, leaving space for the knees. All joint
            // angles are relative to the bind pose in controller space.
            Vector3 standing = hips.Rest + new Vector3(.021f * lateral + .005f * lean - .027f * bump,
                -down - .47f * crouch - dip, -.24f * crouch - .48f * dip);
            // Shift weight toward the object. PlaceFoot keeps the heels planted.
            standing += new Vector3(.034f, -.112f, .19f) * stoop;
            // Counter the loss of height as the spine leans forward. The same
            // waterline runs across the shoulders while treading and cruising.
            Vector3 buoyant = new Vector3(.019f * Mathf.Sin(swimCycle * Tau),
                .87f + .33f * effort + bob, -.035f - .178f * effort);
            hips.Position = Vector3.Lerp(standing, buoyant, water);
            hips.Rotate(Quaternion.Euler(Mathf.Lerp(48f * crouch + bend, swimPitch, water), hipYaw, roll));
            float lower = Mathf.Max(first.PlaceFoot(phase, walk, stride, crouch),
                second.PlaceFoot(Mathf.Repeat(phase + .5f, 1f), walk, stride, crouch));
            hips.Position += Vector3.down * (lower * (1f - water) * (1f - climb));
            first.BendLeg(crouch);
            second.BendLeg(crouch);

            spine.Rotate(Quaternion.Euler(Mathf.Lerp(59f * crouch + 1.6f * walk + .34f * breath + bend,
                swimPitch + bob * 105f, water), hipYaw * .17f + brace * .46f, lateral * .66f - bump * 4f));
            chest.Rotate(Quaternion.Euler(Mathf.Lerp(66f * crouch + 2.4f * walk - .93f * breath + bend * 1.23f,
                swimPitch - 6f + bob * 128f, water), shoulderYaw + brace, lateral * 1.8f - bump * 10f));
            float glance = turn * 13f + Mathf.Sin(.73f * seconds) * (1f - walk) * 2.5f;
            float pose = Handset ? Mathf.Clamp01(PhonePose) : 0f;
            float look = Ease((pose - .17f) / .75f);
            if (cast && cast.IsJesse) cast.DriveFace(dt, breath, turn, look, walk);
            bool armed = Revolver && Revolver.gameObject.activeSelf && pose == 0f;
            // Both skins use the live wrist rig. Jesse has the shared grasp morph,
            // not Walter's dedicated prop shape; never stack the two shapes.
            bool jesseProp = armed && cast && cast.IsJesse;
            float revolverGrip = armed && !jesseProp ? 100f : 0f;
            if (revolverHand && revolverHand.GetBlendShapeWeight(revolverIndex) != revolverGrip)
                revolverHand.SetBlendShapeWeight(revolverIndex, revolverGrip);
            float keyBlend = keys ? (HasKeys || HasCash || toss > 0 ? finish : Ease(reach / .85f)) : 0f;
            float grip = jesseProp ? 100f : 100f * Mathf.Max(Ease(pose / .22f), keyBlend);
            // Left-wheel + both-wheel weights sum to the original grasp at every
            // point in the lift. The handset replaces, rather than adds to, right fingers.
            float leftWheel=holdWheel*Ease(pose/.22f), bothWheel=holdWheel-leftWheel;
            foreach (var (skin, both, left) in wheelGrips)
            {
                if (skin.GetBlendShapeWeight(both) != bothWheel)
                    skin.SetBlendShapeWeight(both,bothWheel);
                if (left>=0 && leftWheel!=lastLeftWheel)skin.SetBlendShapeWeight(left,leftWheel);
            }
            lastLeftWheel=leftWheel;
            foreach (var (skin, index) in grips)
                if (skin.GetBlendShapeWeight(index) != grip)
                    skin.SetBlendShapeWeight(index, grip);
            glance = Mathf.Lerp(glance, 15f + shoulderYaw * .25f, look);
            float sight = armed ? Mathf.Lerp(AimPitch * AimWeight, 21f, ReloadWeight) : 0f;
            sight += 25f * reach + 24f * stoop;
            neck.Rotate(Quaternion.Euler(24f * crouch + walk * 1.5f + 6f * look + bend * .58f + 9f * water + .32f * sight,
                glance * .52f, .5f * lean + lateral * .73f));
            head.Rotate(Quaternion.Euler(7f * crouch + 3f * sneak - 4f * water + .71f * breath +
                walk * (.9f + .53f * Mathf.Sin(2f * p)) + 27f * look + .84f * sight,
                glance + .45f * hipYaw, .71f * lean + lateral * .6f + turn * 2f));
            first.SwingArm(wave, balance, walk, breath, shoulderYaw, Handset, pose, crouch, armed ? this : null);
            second.SwingArm(-wave, -balance, walk, breath, shoulderYaw, Handset, pose, crouch, armed ? this : null);
            first.Action(this, air, impact, sneak, water, effort, climb, wave);
            second.Action(this, air, impact, sneak, water, effort, climb, -wave);
            if (keys)
            {
                var right = first.Side > 0 ? first : second;
                KeyAnchor = transform.TransformPoint(right.HoldKeys(keyPoint, reach, toss, keyBlend,
                    -right.Side * first.Side * wave * walk));
            }
        }
    }
}
