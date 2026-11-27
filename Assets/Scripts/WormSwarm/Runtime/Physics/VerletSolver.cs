using Unity.Profiling;
using UnityEngine;

namespace RUSH.WormSwarm
{
    public static class VerletSolver
    {
        private static readonly ProfilerMarker IntegrateMarker = new("WormSwarm.Integrate");

        public static void Integrate(Vector3[] positions, Vector3[] previous, Vector3[] accelerations, byte[] active,
            int count, float deltaTime, float damping, float maxSpeed)
        {
            using (IntegrateMarker.Auto())
            {
                float keep = 1f - damping;
                float maxStep = maxSpeed * deltaTime;
                float maxStepSquared = maxStep * maxStep;
                float deltaTimeSquared = deltaTime * deltaTime;

                for (int i = 0; i < count; i++)
                {
                    if (active[i] == 0)
                        continue;

                    Vector3 position = positions[i];
                    Vector3 velocity = (position - previous[i]) * keep;
                    float speedSquared = velocity.sqrMagnitude;
                    if (speedSquared > maxStepSquared)
                        velocity *= maxStep / Mathf.Sqrt(speedSquared);

                    previous[i] = position;
                    positions[i] = position + velocity + accelerations[i] * deltaTimeSquared;
                }
            }
        }
    }
}
