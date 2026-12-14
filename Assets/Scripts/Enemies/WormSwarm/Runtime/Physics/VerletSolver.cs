using Unity.Collections;
using Unity.Mathematics;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public static class VerletSolver
    {
        public static void IntegratePoint(ref float3 position, ref float3 previous, float3 acceleration,
            float deltaTimeSquared, float keep, float maxStep)
        {
            float3 velocity = (position - previous) * keep;
            float speedSquared = math.lengthsq(velocity);
            if (speedSquared > maxStep * maxStep)
                velocity *= maxStep / math.sqrt(speedSquared);

            previous = position;
            position += velocity + acceleration * deltaTimeSquared;
        }

        public static void Integrate(NativeArray<float3> positions, NativeArray<float3> previous, NativeArray<float3> accelerations,
            NativeArray<byte> active, int count, float deltaTime, float damping, float maxSpeed)
        {
            float keep = 1f - damping;
            float maxStep = maxSpeed * deltaTime;
            float deltaTimeSquared = deltaTime * deltaTime;

            for (int i = 0; i < count; i++)
            {
                if (active[i] == 0)
                    continue;

                float3 position = positions[i];
                float3 last = previous[i];
                IntegratePoint(ref position, ref last, accelerations[i], deltaTimeSquared, keep, maxStep);
                positions[i] = position;
                previous[i] = last;
            }
        }
    }
}
