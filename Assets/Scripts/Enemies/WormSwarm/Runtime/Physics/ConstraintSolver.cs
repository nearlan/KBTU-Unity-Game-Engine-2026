using Unity.Collections;
using Unity.Mathematics;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public static class ConstraintSolver
    {
        public static void SolveWorm(NativeArray<float3> positions, NativeArray<float> inverseMass, int first, int count,
            float restLength, float bendRestLength, float bendStiffness)
        {
            int last = first + count - 1;
            for (int i = first; i < last; i++)
                SolveDistance(positions, inverseMass, i, i + 1, restLength, 1f);

            if (bendStiffness <= 0f)
                return;

            for (int i = first; i < last - 1; i++)
                SolveMinimumDistance(positions, inverseMass, i, i + 2, bendRestLength, bendStiffness);
        }

        public static void SolveDistance(NativeArray<float3> positions, NativeArray<float> inverseMass, int a, int b,
            float restLength, float stiffness)
        {
            float3 delta = positions[b] - positions[a];
            float length = math.length(delta);
            float weightA = inverseMass[a];
            float weightB = inverseMass[b];
            float weight = weightA + weightB;
            if (length < 1e-6f || weight <= 0f)
                return;

            float correction = (length - restLength) / (length * weight) * stiffness;
            positions[a] += delta * (weightA * correction);
            positions[b] -= delta * (weightB * correction);
        }

        public static void SolveMinimumDistance(NativeArray<float3> positions, NativeArray<float> inverseMass, int a, int b,
            float minimumLength, float stiffness)
        {
            if (math.lengthsq(positions[b] - positions[a]) >= minimumLength * minimumLength)
                return;

            SolveDistance(positions, inverseMass, a, b, minimumLength, stiffness);
        }
    }
}
