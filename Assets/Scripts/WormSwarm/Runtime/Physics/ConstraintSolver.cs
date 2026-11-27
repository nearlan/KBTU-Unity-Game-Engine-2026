using UnityEngine;

namespace RUSH.WormSwarm
{
    public static class ConstraintSolver
    {
        public static void SolveWorm(Vector3[] positions, float[] inverseMass, int first, int count,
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

        public static void SolveDistance(Vector3[] positions, float[] inverseMass, int a, int b, float restLength, float stiffness)
        {
            Vector3 delta = positions[b] - positions[a];
            float length = delta.magnitude;
            float weight = inverseMass[a] + inverseMass[b];
            if (length < 1e-6f || weight <= 0f)
                return;

            float correction = (length - restLength) / (length * weight) * stiffness;
            positions[a] += delta * (inverseMass[a] * correction);
            positions[b] -= delta * (inverseMass[b] * correction);
        }

        public static void SolveMinimumDistance(Vector3[] positions, float[] inverseMass, int a, int b, float minimumLength, float stiffness)
        {
            Vector3 delta = positions[b] - positions[a];
            float lengthSquared = delta.sqrMagnitude;
            if (lengthSquared >= minimumLength * minimumLength)
                return;

            SolveDistance(positions, inverseMass, a, b, minimumLength, stiffness);
        }
    }
}
