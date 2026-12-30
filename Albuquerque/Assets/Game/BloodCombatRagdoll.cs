using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ABQ
{
    // Physics lives on unit-scale proxies so the imported rig's FBX scale and
    // bone axes never enter the joint solver. No renderer is created here.
    internal sealed class BloodCombatRagdoll : IDisposable
    {
        struct Link
        {
            internal Transform Bone;
            internal Vector3 Rest;
            internal Quaternion Local, Offset;
            internal Rigidbody Body;
        }
        readonly List<Link> parts = new(17);
        readonly GameObject root;
        readonly PhysicsMaterial cloth;

        internal BloodCombatRagdoll(Transform model, Vector3 impulse, Vector3 hit, bool restored)
        {
            root = new GameObject("Custodian • physical pose");
            cloth = new PhysicsMaterial("Custodian clothing")
            {
                bounciness = 0, staticFriction = .76f, dynamicFriction = .59f,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            var bones = new Dictionary<string,Transform>(17);
            const string prefix = "NPC_WW_";
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(prefix,StringComparison.Ordinal)) bones[t.name.Substring(prefix.Length)] = t;
            Vector3 hips = bones["Hips"].position;
            Quaternion prone = restored ? Quaternion.AngleAxis(88,model.right) : Quaternion.identity;
            Vector3 centre = restored ? model.position + Vector3.up * .32f : hips;
            Rigidbody Part(string name, string end, Rigidbody parent, float radius, float mass, float swing,
                float lateral, float twist)
            {
                var bone = bones[name];
                Vector3 p = centre + prone * (bone.position - hips);
                Vector3 segment;
                if (end != null) segment = bones[end].position - bone.position;
                else if (name == "Head") segment = model.up * .145f;
                else if (name.StartsWith("Foot",StringComparison.Ordinal)) segment = model.forward * .149f - model.up * .038f;
                else
                {
                    var elbow = bones[name.EndsWith("L",StringComparison.Ordinal) ? "ElbowL" : "ElbowR"];
                    segment = (bone.position - elbow.position).normalized * .094f;
                }
                segment = prone * segment;
                var go = new GameObject("Custodian " + name) { layer = 2 };
                var t = go.transform;
                t.SetParent(root.transform,false);
                var axis = segment.normalized;
                var facing = Vector3.ProjectOnPlane(prone * model.forward,axis);
                if (facing.sqrMagnitude < .001f) facing = Vector3.ProjectOnPlane(prone * model.up,axis);
                t.SetPositionAndRotation(p,Quaternion.LookRotation(facing,axis));
                var shape = go.AddComponent<CapsuleCollider>();
                shape.radius = radius;
                shape.direction = 1;
                shape.height = Mathf.Max(2 * radius,segment.magnitude + radius * .65f);
                shape.center = Vector3.up * (segment.magnitude * .5f);
                shape.sharedMaterial = cloth;
                shape.excludeLayers = ~(1 | (1 << 9));
                shape.layerOverridePriority = 100;
                var body = go.AddComponent<Rigidbody>();
                body.mass = mass;
                body.interpolation = RigidbodyInterpolation.Interpolate;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                body.linearDamping = .14f;
                body.angularDamping = .82f;
                body.maxAngularVelocity = 9;
                body.solverIterations = 12;
                body.solverVelocityIterations = 4;
                if (parent)
                {
                    var joint = go.AddComponent<CharacterJoint>();
                    joint.connectedBody = parent;
                    joint.autoConfigureConnectedAnchor = false;
                    joint.anchor = Vector3.zero;
                    joint.connectedAnchor = parent.transform.InverseTransformPoint(p);
                    joint.axis = Vector3.up;
                    joint.swingAxis = Vector3.right;
                    joint.enableProjection = true;
                    joint.projectionDistance = .023f;
                    joint.projectionAngle = 9;
                    joint.enableCollision = false;
                    joint.lowTwistLimit = new SoftJointLimit { limit = -twist };
                    joint.highTwistLimit = new SoftJointLimit { limit = twist };
                    joint.swing1Limit = new SoftJointLimit { limit = swing };
                    joint.swing2Limit = new SoftJointLimit { limit = lateral };
                }
                parts.Add(new Link
                {
                    Bone = bone, Rest = bone.localPosition, Local = bone.localRotation,
                    Body = body, Offset = Quaternion.Inverse(t.rotation) * prone * bone.rotation
                });
                return body;
            }

            var pelvis = Part("Hips","Spine",null,.133f,14,0,0,0);
            var lumbar = Part("Spine","Chest",pelvis,.124f,10,20,16,16);
            var chest = Part("Chest","Neck",lumbar,.153f,17,25,18,19);
            var neck = Part("Neck","Head",chest,.064f,1.4f,23,17,18);
            Part("Head",null,neck,.108f,5.1f,24,16,22);
            foreach (string s in new[]{"L","R"})
            {
                var arm = Part("Arm" + s,"Elbow" + s,chest,.071f,3.8f,72,48,36);
                var elbow = Part("Elbow" + s,"Hand" + s,arm,.059f,2.1f,52,16,17);
                Part("Hand" + s,null,elbow,.046f,.55f,28,21,24);
                var thigh = Part("Thigh" + s,"Knee" + s,pelvis,.096f,9.2f,49,32,25);
                var leg = Part("Knee" + s,"Foot" + s,thigh,.073f,4.1f,49,11,11);
                Part("Foot" + s,null,leg,.055f,1.15f,25,15,12);
            }
            if (!restored)
            {
                foreach (var part in parts) part.Body.linearVelocity = impulse * .78f;
                var at = chest.position + Vector3.ClampMagnitude(hit - chest.position,.23f);
                chest.AddForceAtPosition(impulse * 42 + Vector3.up * 3,at,ForceMode.Impulse);
                pelvis.AddForce(impulse * 8,ForceMode.Impulse);
            }
            Display();
        }

        internal void Display()
        {
            // Only hips translate. Children inherit the original, exact segment
            // lengths even if the solver has a small residual after an impact.
            parts[0].Bone.position = parts[0].Body.transform.position;
            foreach (var part in parts)
                part.Bone.rotation = part.Body.transform.rotation * part.Offset;
        }

        public void Dispose()
        {
            foreach (var part in parts)
                if (part.Bone)
                {
                    part.Bone.localPosition = part.Rest;
                    part.Bone.localRotation = part.Local;
                }
            if (root) { root.SetActive(false); Object.Destroy(root); }
            if (cloth) Object.Destroy(cloth);
        }
    }
}
