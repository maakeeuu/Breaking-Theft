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

        public const string GripName = "W175Grip";
        public float PhonePose { get; set; }
        public Transform Handset { get; set; }
        public const string RevolverGripName = "LCRGrip";
        public Transform Revolver { get; set; }
        public float AimWeight { get; set; }
        public float AimPitch { get; set; }
        public float Kick { get; set; }
        public float ReloadWeight { get; set; }

        const float StepLength = .68f;
        const float Tau = Mathf.PI * 2f;

        // Bind coordinates are expressed in the controller's frame. This makes
        // motion independent of the FBX pre-rotation and the local bone axes.
        sealed class Joint
        {
            readonly Transform root;
            readonly Transform bone;
            readonly Quaternion bindRotation;
            public readonly Vector3 Rest;

            public Joint(Transform root, Transform bone)
            {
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

            public void Rotate(Quaternion delta)
            {
                bone.rotation = root.rotation * delta * bindRotation;
            }
        }

        sealed class Limb
        {
            readonly Joint thigh, shin, foot, arm, elbow, hand;
            readonly Vector3 upper, lower;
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
            }

            // Preserve a planted foot for half a cycle. During recovery the same
            // velocity at the ends of the Hermite segment prevents a toe snap.
            public float PlaceFoot(float phase, float weight)
            {
                float t = Mathf.Clamp01(2f * phase - 1f);
                float forward = StepLength * (.475f - 2f * phase + 2f * Ease(t));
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
                float width = .093f - .024f * rise;
                ankle = Vector3.Lerp(foot.Rest, new Vector3(
                    width * Side, foot.Rest.y + .067f * rise, forward), weight);
                ankle.z += shift;
                ankle.y += clearance;

                // Restrict the pelvis height so both legs can actually reach the
                // floor. Don't stretch bones to compensate for a long stride.
                Vector3 v = thigh.Position - ankle;
                float reach = upperLength + lowerLength - .001f;
                float vertical = Mathf.Sqrt(Mathf.Max(0f, reach * reach - v.x * v.x - v.z * v.z));
                return Mathf.Max(0f, v.y - vertical);
            }

            public void BendLeg()
            {
                Vector3 end = ankle - thigh.Position;
                float length = Mathf.Max(.001f, end.magnitude);
                Vector3 axis = end / length;
                float along = (upperLength * upperLength - lowerLength * lowerLength
                               + length * length) / (2f * length);
                float bend = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
                Vector3 pole = Vector3.ProjectOnPlane(
                    new Vector3(Side * .12f, 0f, 1f), axis).normalized;
                Vector3 knee = axis * along + pole * bend;
                thigh.Rotate(Quaternion.FromToRotation(upper, knee));
                shin.Rotate(Quaternion.FromToRotation(lower, end - knee));
                foot.Rotate(Quaternion.Euler(footPitch, 0f, 0f));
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
                                 Transform handset, float pose, WalterMotion armed)
            {
                // A forward leg is counter-balanced by the opposite arm.
                float swing = wave * 15f * weight;
                float curl = trailing * weight * 6f;
                float spread = Side * (1.25f + 1.1f * weight + breath * .28f);
                var shoulder = Quaternion.Euler(swing + .55f * breath, yaw, spread);
                var forearm = Quaternion.Euler(swing + curl - 3.5f * weight, yaw, spread);
                var wrist = Quaternion.Euler(swing + 1.32f * curl - 2.8f * weight, yaw, spread);
                bool holding = Side > 0f && pose > 0f;
                if (holding)
                {
                    // Lift the forearm first, then bring the elbow in. The
                    // shoulder still carries the breath and footfall motion.
                    var sway = Quaternion.Euler(.8f * breath + wave * weight, .36f * yaw, 0f);
                    shoulder = Quaternion.Slerp(shoulder, sway * Quaternion.FromToRotation(
                        elbow.Rest - arm.Rest, new Vector3(.115f, -.212f, .114f)), Ease((pose - .14f) / .86f));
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
                    shoulder = Quaternion.Euler(sway - 2f, yaw, spread + 3f);
                    forearm = Quaternion.Euler(sway - 9f, yaw, spread + 2f);
                    var carry = Quaternion.Euler(68f + sway, 6f + yaw, -6f);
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

        Joint hips, spine, chest, neck, head;
        Limb first, second;
        Cast cast;
        SkinnedMeshRenderer revolverHand;
        int revolverIndex;
        readonly List<(SkinnedMeshRenderer skin, int index)> grips = new();
        float phase = .25f, walk, seconds, lastYaw, turn;
        bool attempted;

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
            Joint Create(string id) => new Joint(transform, joints[id]);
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
                int lcr = renderer.sharedMesh.GetBlendShapeIndex(RevolverGripName);
                if (lcr >= 0)
                {
                    revolverHand = renderer;
                    revolverIndex = lcr;
                }
            }
            if (Probe.Active && grips.Count < 2)
                Debug.LogError($"ABQ TEST missing W175Grip. Found {grips.Count} hand meshes for two actors.", this);
            return true;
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

            float target = Mathf.Clamp01(speed / 1.18f);
            walk = Mathf.Lerp(walk, target, 1f - Mathf.Exp(-dt * (target > walk ? 19f : 13f)));
            float next = phase + speed * dt / (2f * StepLength);
            bool strike = (phase < .5f && next >= .5f) || next >= 1f;
            phase = Mathf.Repeat(next, 1f);
            if (strike && walk > .25f) OnStep?.Invoke();

            float p = phase * Tau;
            float wave = Mathf.Cos(p);
            float balance = Mathf.Sin(p);
            float breath = Mathf.Sin(seconds * 1.57f);
            float lean = Mathf.Sin(seconds * .81f) * (1f - walk);
            float hipYaw = -first.Side * wave * walk * 5.3f;
            float lateral = first.Side * balance * walk;
            float shoulderYaw = -hipYaw * 1.05f + 4f * turn + .75f * lean;
            float down = (.005f + .043f * wave * wave) * walk;
            hips.Position = hips.Rest + new Vector3(.021f * lateral + .005f * lean, -down, 0f);
            hips.Rotate(Quaternion.Euler(0f, hipYaw, -lateral * 2.4f));
            float lower = Mathf.Max(first.PlaceFoot(phase, walk),
                second.PlaceFoot(Mathf.Repeat(phase + .5f, 1f), walk));
            hips.Position += Vector3.down * lower;
            first.BendLeg();
            second.BendLeg();

            spine.Rotate(Quaternion.Euler(1.6f * walk + .34f * breath, hipYaw * .17f, lateral * .66f));
            chest.Rotate(Quaternion.Euler(2.4f * walk - .93f * breath, shoulderYaw, lateral * 1.8f));
            float glance = turn * 13f + Mathf.Sin(.73f * seconds) * (1f - walk) * 2.5f;
            float pose = Handset ? Mathf.Clamp01(PhonePose) : 0f;
            float look = Ease((pose - .17f) / .75f);
            if (cast && cast.IsJesse) cast.DriveFace(dt, breath, turn, look, walk);
            bool armed = Revolver && Revolver.gameObject.activeSelf && pose == 0f && !(cast && cast.IsJesse);
            float revolverGrip = armed ? 100f : 0f;
            if (revolverHand && revolverHand.GetBlendShapeWeight(revolverIndex) != revolverGrip)
                revolverHand.SetBlendShapeWeight(revolverIndex, revolverGrip);
            float grip = 100f * Ease(pose / .22f);
            foreach (var (skin, index) in grips)
                if (skin.GetBlendShapeWeight(index) != grip)
                    skin.SetBlendShapeWeight(index, grip);
            glance = Mathf.Lerp(glance, 15f + shoulderYaw * .25f, look);
            float sight = armed ? Mathf.Lerp(AimPitch * AimWeight, 21f, ReloadWeight) : 0f;
            neck.Rotate(Quaternion.Euler(walk * 1.5f + 6f * look + .32f * sight, glance * .52f, .5f * lean + lateral * .73f));
            head.Rotate(Quaternion.Euler(.71f * breath + walk * (.9f + .53f * Mathf.Sin(2f * p)) + 27f * look + .84f * sight,
                glance + .45f * hipYaw, .71f * lean + lateral * .6f + turn * 2f));
            first.SwingArm(wave, balance, walk, breath, shoulderYaw, Handset, pose, armed ? this : null);
            second.SwingArm(-wave, -balance, walk, breath, shoulderYaw, Handset, pose, armed ? this : null);
        }
    }
}
