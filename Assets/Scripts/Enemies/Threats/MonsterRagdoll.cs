using System.Collections.Generic;
using RUSH.Core.Combat;
using UnityEngine;

namespace RUSH.Enemies.Threats
{
    internal sealed class MonsterRagdoll
    {
        private readonly Transform root;
        private readonly System.Func<string, Transform> partByName;
        private readonly List<Rigidbody> bones = new();
        private readonly List<Collider> shapes = new();

        public MonsterRagdoll(MonsterBody body) : this(body.VisualRoot, body.Part) { }

        public MonsterRagdoll(Transform root, System.Func<string, Transform> partByName)
        {
            this.root = root;
            this.partByName = partByName;
        }

        public Rigidbody Bone(string name, Rigidbody parent, float mass, Vector3 start, Vector3 end,
            float radius, float swing = 40f, float twist = 22f)
        {
            Transform part = partByName(name);
            part.SetParent(root, true);
            var bone = part.gameObject.AddComponent<Rigidbody>();
            bone.mass = mass;
            bone.angularDamping = 2.5f;
            bone.maxAngularVelocity = 10f;
            bone.solverIterations = 12;
            bone.solverVelocityIterations = 4;
            bone.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            bones.Add(bone);

            Vector3 axis = end - start;
            var shape = new GameObject("RagdollCollider") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            shape.transform.SetParent(part, false);
            shape.transform.SetLocalPositionAndRotation((start + end) * 0.5f,
                Quaternion.FromToRotation(Vector3.up, axis.normalized));
            var capsule = shape.AddComponent<CapsuleCollider>();
            capsule.radius = radius;
            capsule.height = axis.magnitude + 2f * radius;
            foreach (Collider other in shapes)
                Physics.IgnoreCollision(capsule, other);
            shapes.Add(capsule);

            if (parent)
            {
                var joint = part.gameObject.AddComponent<CharacterJoint>();
                joint.connectedBody = parent;
                joint.axis = axis.normalized;
                joint.swingAxis = Vector3.ProjectOnPlane(
                    Mathf.Abs(joint.axis.x) > 0.9f ? Vector3.forward : Vector3.right, joint.axis).normalized;
                joint.lowTwistLimit = new SoftJointLimit { limit = -twist };
                joint.highTwistLimit = new SoftJointLimit { limit = twist };
                joint.swing1Limit = new SoftJointLimit { limit = swing };
                joint.swing2Limit = new SoftJointLimit { limit = Mathf.Min(swing, 32f) };
                joint.enableProjection = true;
                joint.projectionDistance = 0.035f;
                joint.projectionAngle = 12f;
            }

            return bone;
        }

        public Rigidbody Limb(string name, string end, Rigidbody parent, float mass, float radius, float swing)
        {
            Transform bone = partByName(name);
            Vector3 tip = bone.InverseTransformPoint(partByName(end).position);
            Vector3 inset = tip.normalized * Mathf.Min(radius * 0.75f, tip.magnitude * 0.3f);
            return Bone(name, parent, mass, inset, tip - inset, radius, swing, 16f);
        }

        public void Release(DamageInfo hit, Vector3 velocity, Transform player)
            => Release(hit.Point, hit.Direction, Mathf.Clamp(hit.Amount * 0.35f, 5f, 38f), velocity, player);

        public void Release(Vector3 impact, Vector3 direction, float strength, Vector3 velocity, Transform player)
        {
            if (player)
            {
                foreach (Collider actor in player.GetComponentsInChildren<Collider>())
                {
                    foreach (Collider shape in shapes)
                        Physics.IgnoreCollision(shape, actor);
                }
            }

            Rigidbody closest = bones[0];
            float nearest = float.PositiveInfinity;
            foreach (Rigidbody bone in bones)
            {
                bone.linearVelocity = velocity;
                float distance = (bone.worldCenterOfMass - impact).sqrMagnitude;
                if (distance >= nearest)
                    continue;

                closest = bone;
                nearest = distance;
            }

            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : -root.forward;
            Vector3 point = closest.worldCenterOfMass + Vector3.ClampMagnitude(impact - closest.worldCenterOfMass, 0.25f);
            float impulse = Mathf.Min(closest.mass * 5f, strength);
            closest.AddForceAtPosition(direction * impulse, point, ForceMode.Impulse);
            bones[0].AddTorque(Vector3.Cross(Vector3.up, direction) * 1.8f, ForceMode.VelocityChange);
        }
    }
}
