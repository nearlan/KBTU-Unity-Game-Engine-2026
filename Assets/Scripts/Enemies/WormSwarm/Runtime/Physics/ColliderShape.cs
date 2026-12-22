using Unity.Mathematics;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public struct ColliderShape
    {
        public float3 Min;
        public float3 Max;
        public bool IsComplex;

        private float3 position;
        private quaternion rotation;
        private float3 halfExtents;
        private float radius;

        public static ColliderShape From(Collider collider)
        {
            Bounds bounds = collider.bounds;
            Transform transform = collider.transform;
            float3 scale = math.abs(transform.lossyScale);
            ColliderShape shape = new()
            {
                Min = bounds.min,
                Max = bounds.max,
                rotation = transform.rotation
            };

            switch (collider)
            {
                case BoxCollider box:
                    shape.position = transform.TransformPoint(box.center);
                    shape.halfExtents = math.abs(box.size) * scale * 0.5f;
                    break;
                case SphereCollider sphere:
                    shape.position = transform.TransformPoint(sphere.center);
                    shape.radius = sphere.radius * math.cmax(scale);
                    break;
                case CapsuleCollider capsule:
                    int axis = capsule.direction;
                    shape.position = transform.TransformPoint(capsule.center);
                    shape.radius = capsule.radius * math.max(scale[(axis + 1) % 3], scale[(axis + 2) % 3]);
                    shape.halfExtents[axis] = math.max(0f, capsule.height * scale[axis] * 0.5f - shape.radius);
                    break;
                default:
                    shape.IsComplex = true;
                    break;
            }

            return shape;
        }

        public bool Overlaps(float3 min, float3 max) => math.all(min <= Max & max >= Min);

        public float Distance(float3 point, out float3 normal)
        {
            float3 local = math.rotate(math.inverse(rotation), point - position);
            float3 side = math.select(new float3(-1f), new float3(1f), local >= 0f);
            float3 gap = math.abs(local) - halfExtents;
            float3 outside = math.max(gap, 0f);
            float distance = math.length(outside);

            if (distance > 1e-6f)
            {
                normal = math.rotate(rotation, side * outside / distance);
                return distance - radius;
            }

            distance = math.cmax(gap);
            float3 face = gap.x == distance ? new float3(1f, 0f, 0f) : gap.y == distance ? new float3(0f, 1f, 0f) : new float3(0f, 0f, 1f);
            normal = math.rotate(rotation, side * face);
            return distance - radius;
        }
    }
}
