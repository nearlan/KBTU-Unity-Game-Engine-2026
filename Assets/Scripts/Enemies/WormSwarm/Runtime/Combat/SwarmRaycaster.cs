using RUSH.Enemies.WormSwarm.Runtime.Core;
using Unity.Collections;
using Unity.Profiling;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Combat
{
    public static class SwarmRaycaster
    {
        private static readonly ProfilerMarker RaycastMarker = new("WormSwarm.Raycast");

        public static bool Raycast(WormSimulation simulation, Ray ray, float maxDistance, float radiusScale,
            out int hitWorm, out int hitPoint, out float hitDistance, out Vector3 hitNormal)
        {
            using (RaycastMarker.Auto())
            {
                hitWorm = -1;
                hitPoint = -1;
                hitDistance = maxDistance;
                hitNormal = Vector3.zero;

                Vector3 origin = ray.origin;
                Vector3 direction = ray.direction;
                NativeArray<Vector3> positions = simulation.Positions;
                NativeArray<float> radii = simulation.Radii;
                WormData[] worms = simulation.Worms;

                for (int w = 0; w < simulation.WormCount; w++)
                {
                    WormData worm = worms[w];
                    if (!worm.Alive)
                        continue;

                    int first = worm.FirstPoint;
                    int last = first + worm.PointCount - 1;
                    Vector3 center = (positions[first] + positions[last]) * 0.5f;
                    float bound = worm.SegmentLength * worm.PointCount * 0.6f + worm.Radius * radiusScale;
                    if (!IntersectSphere(origin, direction, center, bound, out float boundDistance) || boundDistance > hitDistance)
                        continue;

                    for (int i = first; i <= last; i++)
                    {
                        if (!IntersectSphere(origin, direction, positions[i], radii[i] * radiusScale, out float distance) ||
                            distance >= hitDistance)
                            continue;

                        hitDistance = distance;
                        hitWorm = w;
                        hitPoint = i;
                    }
                }

                if (hitWorm < 0)
                    return false;

                Vector3 point = origin + direction * hitDistance;
                Vector3 normal = point - positions[hitPoint];
                hitNormal = normal.sqrMagnitude > 1e-8f ? normal.normalized : -direction;
                return true;
            }
        }

        public static bool IntersectSphere(Vector3 origin, Vector3 direction, Vector3 center, float radius, out float distance)
        {
            Vector3 offset = origin - center;
            float b = Vector3.Dot(offset, direction);
            float c = offset.sqrMagnitude - radius * radius;
            distance = 0f;

            if (c > 0f && b > 0f)
                return false;

            float discriminant = b * b - c;
            if (discriminant < 0f)
                return false;

            distance = Mathf.Max(0f, -b - Mathf.Sqrt(discriminant));
            return true;
        }
    }
}
