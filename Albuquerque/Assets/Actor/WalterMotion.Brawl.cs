using UnityEngine;

namespace ABQ
{
    public sealed partial class WalterMotion
    {
        sealed partial class Limb
        {
            // Targets are the knuckles or the axis of the wrapped handle, never
            // the wrist. Return the contact after the two-bone reach limit.
            internal Vector3 Knuckles(Vector3 goal, float extension, float weight, bool jesse)
            {
                var outwards = Vector3.right * Side;
                var forward = Vector3.Slerp(new Vector3(-Side * .28f, .84f, .46f).normalized,
                    Vector3.forward, extension);
                var palm = Vector3.Slerp(-outwards, Vector3.down, extension * .83f);
                var normal = jesse ? new Vector3(-Side * .994f,-.073f,-.079f) : -outwards;
                var angle = Quaternion.LookRotation(forward, palm) *
                    Quaternion.Inverse(Quaternion.LookRotation(new Vector3(.002f * Side,-.084f,.012f),normal));
                var pad = new Vector3(-Side * .016f,-.094f,.011f);
                var wrist = goal - angle * pad;
                Solve(arm, elbow, bicep, forearm, armLength, forearmLength, wrist,
                    new Vector3(Side * .48f,-.74f,-.56f), weight);
                hand.Mix(angle, weight);
                return hand.Offset(pad);
            }

            internal Vector3 BatGrip(Vector3 target, Quaternion shaft, float weight, bool jesse)
            {
                var normal = jesse ? new Vector3(-Side * .994f,-.073f,-.079f) : -Side * Vector3.right;
                var fingers = Vector3.ProjectOnPlane(new Vector3(.002f * Side,-.084f,.012f),normal);
                var angle = shaft * Quaternion.Inverse(Quaternion.LookRotation(fingers,normal) *
                    Quaternion.Inverse(Quaternion.LookRotation(Vector3.forward,-Side * Vector3.right)));
                var pad = PalmCentre(jesse);
                var radial = shaft * new Vector3(Side * .0155f,0,0);
                var wrist = target + radial - angle * pad;
                Solve(arm, elbow, bicep, forearm, armLength, forearmLength, wrist,
                    new Vector3(Side * .70f,-.47f,-.68f), weight);
                hand.Mix(angle, weight);
                return hand.Offset(pad) - radial;
            }
        }

        // Applied over the current gait after the root has turned to face a
        // target. No root re-positioning or leg IK override in this layer.
        internal Vector3 BrawlPose(float ready, float block, float swing, bool left,
            Transform bat, float flinch, float hitSide, float glance)
        {
            if (first == null || second == null) return transform.position;
            poseRotation = transform.rotation;
            bool jesse = cast && cast.IsJesse;
            var right = first.Side > 0 ? first : second;
            var other = first.Side > 0 ? second : first;
            float side = left ? -1 : 1;
            float load = Ease(swing / .27f) * (1 - Ease((swing - .27f) / .20f));
            float cross = Ease((swing - .29f) / .29f) * (1 - Ease((swing - .61f) / .39f));
            float reach = Ease((swing - .24f) / .23f) * (1 - Ease((swing - .52f) / .38f));
            float weight = Mathf.Max(ready, flinch * .7f);
            float turn = side * (load * (bat ? 34 : 18) - cross * (bat ? 43 : 24));
            float bend = 5 * ready + reach * 9 + 6 * block - 15 * flinch;
            float twist = turn - 13 * flinch * hitSide;
            float lean = 6 * reach * side - 9 * flinch * hitSide;
            spine.Add(new Vector3(bend * .53f,twist * .52f,lean * .59f),1);
            chest.Add(new Vector3(bend,twist,lean),1);
            neck.Add(new Vector3(3 * ready - flinch * 16,glance * .4f + turn * .28f,lean * .68f),1);
            head.Add(new Vector3(5 * ready + 8 * block - flinch * 26,glance + turn * .16f - flinch * 21 * hitSide,lean),1);
            if (weight < .001f && !bat) return transform.position;

            // Hand placement follows the actual height of this actor rather
            // than a shared floor-space Y, including when descending a step.
            float y = chest.Position.y;
            float x = Mathf.Lerp(.193f,.118f,block);
            var held = new Vector3(x,y + .113f + block * .129f,.295f + block * .045f);
            held.y -= .16f * flinch;
            held.z -= .082f * flinch;
            var off = new Vector3(-held.x,held.y + .023f,held.z + .041f);
            if (bat)
            {
                // A diagonal two-hand cut: the barrel trails the shoulders
                // through the wind-up, then leads the return across the body.
                float gather = Ease(swing / .26f);
                float strike = Ease((swing - .26f) / .40f);
                float settle = Ease((swing - .67f) / .33f);
                var carried = new Vector3(.32f,y - .43f,.16f);
                var prepared = new Vector3(.255f,y - .035f,.35f);
                var idle = Vector3.Lerp(carried,prepared,ready);
                idle = Vector3.Lerp(idle,new Vector3(.095f,y + .028f,.40f),block);
                var mount = new Vector3(.317f,y + .105f,.205f);
                var across = new Vector3(-.29f,y - .238f,.28f);
                var cut = Vector3.Lerp(mount,across,strike);
                cut.z += .319f * Mathf.Sin(Mathf.PI * strike);
                var goal = Vector3.Lerp(Vector3.Lerp(idle,cut,gather),idle,settle);
                float pitch = Mathf.Lerp(117,24,ready);
                var carry = Quaternion.Euler(pitch,19,0);
                carry = Quaternion.Slerp(carry,Quaternion.Euler(12,0,44),block);
                var cutting = Quaternion.Euler(Mathf.Lerp(50,112,strike),Mathf.Lerp(105,-98,strike),0);
                var axis = Quaternion.Slerp(Quaternion.Slerp(carry,cutting,gather),carry,settle);
                var grip = right.BatGrip(goal,axis,1,jesse);
                bat.SetPositionAndRotation(transform.TransformPoint(grip),poseRotation * axis);
                // The handle extends only 112 mm below the main palm.
                float support = Mathf.Max(block, Ease(swing / .17f) * (1 - Ease((swing - .65f) / .27f)));
                other.Knuckles(off,0,weight,jesse);
                if (support > 0) other.BatGrip(grip - axis * Vector3.up * .076f,axis,support,jesse);
                if (cast)
                {
                    cast.SetAnatomyGrip(false,AnatomyGrip.Can,1);
                    cast.SetAnatomyGrip(true,support > .35f ? AnatomyGrip.Can : AnatomyGrip.Fist,weight);
                }
                return bat.position + bat.up * .722f;
            }

            var goalHand = left ? off : held;
            goalHand += new Vector3(.065f * side,.03f,-.17f) * load;
            goalHand = Vector3.Lerp(goalHand, new Vector3(-side * .032f,
                y + (left ? .121f : .039f), .828f), reach);
            var lead = left ? other : right;
            var cover = left ? right : other;
            var knuckles = lead.Knuckles(goalHand,reach,weight,jesse);
            cover.Knuckles(left ? held : off,0,weight,jesse);
            if (cast)
            {
                cast.SetAnatomyGrip(false,AnatomyGrip.Fist,weight);
                cast.SetAnatomyGrip(true,AnatomyGrip.Fist,weight);
            }
            return transform.TransformPoint(knuckles);
        }
    }
}
