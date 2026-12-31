using UnityEngine;

namespace ABQ
{
    public sealed partial class Walk
    {
        int followFrame = -100;
        Vector3 followRoot, followDrift, driftRate, pace;
        float followY, liftRate, followTrack, trackRate, extendRate, reopenAfter;
        bool shoulderHidden;
        internal float FollowExtension => followTrack;
        internal float FollowReach => boom;

        void ResetFollow()
        {
            followFrame = -100;
            followDrift = driftRate = pace = Vector3.zero;
            liftRate = followTrack = trackRate = extendRate = reopenAfter = 0;
            shoulderHidden = false;
        }

        bool FollowOnFoot(ref Vector3 pivot, ref float range, float raised, float frame)
        {
            if (NpcSandbox || access.Below || Pool.Wet || windowActive || WorldTraversalActive ||
                traversalOrbitFollowing || traversalCameraSettling || Televisions?.Watching == true ||
                WorldSeatActive || frame <= 0)
            {
                ResetFollow();
                return false;
            }
            Vector3 feet = transform.position;
            float dt = Mathf.Min(.08f, frame);
            if (followFrame != Time.frameCount - 1 || (feet - followRoot).sqrMagnitude > 2.25f)
            {
                ResetFollow();
                followY = pivot.y;
                followRoot = feet;
            }
            followFrame = Time.frameCount;
            Vector3 actual = Vector3.ProjectOnPlane(feet - followRoot, Vector3.up) / Mathf.Max(frame, .001f);
            followRoot = feet;
            actual = Vector3.ClampMagnitude(actual, 7.6f);
            pace = Vector3.Lerp(pace, actual, 1 - Mathf.Exp(-10f * dt));
            float speed = pace.magnitude;
            float run = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.7f, 6.1f, speed));
            float free = (1 - raised) * (1 - motion.Sneak * .8f);
            float drop = Jumping ? Mathf.InverseLerp(1.5f, 8, -vertical) : 0;
            float extra = (.023f * speed + .34f * run + .17f * drop) * Mathf.InverseLerp(.86f, 1.65f, distance);
            followTrack = Mathf.SmoothDamp(followTrack, extra * free, ref trackRate,
                raised > .03f ? .075f : (extra > followTrack ? .26f : .38f), 3f, dt);
            range += followTrack * (1 - raised);

            // The camera is carried by the torso. It trails acceleration and leads a
            // stop for a few centimetres. Mouse aim stays entirely player-controlled.
            Vector3 drift = Vector3.ClampMagnitude((pace - actual) * .039f - pace * .012f, .14f);
            followDrift = Vector3.SmoothDamp(followDrift, drift * free, ref driftRate, .115f, 1.2f, dt);
            float target = pivot.y + (.043f * run - .09f * drop) * free;
            followY = Mathf.SmoothDamp(followY, target, ref liftRate, Jumping ? .127f : .094f, 12, dt);
            followY = Mathf.Clamp(followY, pivot.y - .26f, pivot.y + .32f);
            Vector3 offset = (followDrift + Vector3.up * (followY - pivot.y)) * (1 - raised);
            float length = offset.magnitude;
            if (length > .008f && Physics.SphereCast(pivot, .107f, offset / length, out var hit,
                    length, World, QueryTriggerInteraction.Ignore))
                offset *= Mathf.Clamp01((hit.distance - .016f) / length);
            pivot += offset;
            return true;
        }

        void SetShoulderClearance(float safe, float desired, float dt)
        {
            // Compress immediately. Wait out narrow posts before moving out again.
            dt = Mathf.Min(dt, .08f);
            bool clipped = safe + .012f < desired;
            if (safe < boom)
            {
                if (clipped) reopenAfter = .065f;
                extendRate = 0;
                boom = safe;
            }
            else if (reopenAfter > 0) reopenAfter -= dt;
            else boom = Mathf.Min(safe, Mathf.SmoothDamp(boom, safe, ref extendRate,
                clipped ? .22f : .155f, 5.2f, dt));
            shoulderHidden = boom < (shoulderHidden ? .54f : .43f);
        }
    }
}
