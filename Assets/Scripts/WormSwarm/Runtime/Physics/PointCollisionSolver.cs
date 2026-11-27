using Unity.Profiling;
using UnityEngine;

namespace RUSH.WormSwarm
{
    public sealed class PointCollisionSolver
    {
        public const int ExcludedNeighbors = 2;
        public const int PairsPerPoint = 24;

        private const float SupportNormalY = 0.5f;

        private static readonly ProfilerMarker CollectMarker = new("WormSwarm.CollectPairs");
        private static readonly ProfilerMarker SolveMarker = new("WormSwarm.WormCollisions");

        private readonly int[] neighborBuckets = new int[SpatialHashGrid.NeighborCells];
        private readonly int[] pairA;
        private readonly int[] pairB;

        public PointCollisionSolver(int pointCount)
        {
            int capacity = Mathf.Max(64, pointCount * PairsPerPoint);
            pairA = new int[capacity];
            pairB = new int[capacity];
        }

        public int PairCount { get; private set; }
        public int Overflow { get; private set; }

        public void CollectPairs(WormSimulation simulation, SpatialHashGrid grid, float margin)
        {
            using (CollectMarker.Auto())
            {
                Vector3[] positions = simulation.Positions;
                float[] radii = simulation.Radii;
                int[] pointWorm = simulation.PointWorm;
                byte[] active = simulation.PointActive;
                int[] bucketStart = grid.BucketStart;
                int[] entries = grid.Entries;
                int capacity = pairA.Length;
                int count = 0;
                int overflow = 0;
                int checks = 0;

                for (int i = 0; i < simulation.PointCount; i++)
                {
                    if (active[i] == 0)
                        continue;

                    int worm = pointWorm[i];
                    Vector3 position = positions[i];
                    float radius = radii[i] + margin;
                    int bucketCount = grid.GatherNeighborBuckets(grid.CellOf(position), neighborBuckets);

                    for (int b = 0; b < bucketCount; b++)
                    {
                        int bucket = neighborBuckets[b];
                        int end = bucketStart[bucket + 1];
                        for (int e = bucketStart[bucket]; e < end; e++)
                        {
                            int j = entries[e];
                            if (j <= i || pointWorm[j] == worm && j - i <= ExcludedNeighbors)
                                continue;

                            checks++;
                            float reach = radius + radii[j];
                            if ((positions[j] - position).sqrMagnitude >= reach * reach)
                                continue;

                            if (count == capacity)
                            {
                                overflow++;
                                continue;
                            }

                            pairA[count] = i;
                            pairB[count] = j;
                            count++;
                        }
                    }
                }

                PairCount = count;
                Overflow = overflow;
                simulation.Stats.CollisionChecks += checks;
            }
        }

        public void Solve(WormSimulation simulation, float stiffness)
        {
            using (SolveMarker.Auto())
            {
                Vector3[] positions = simulation.Positions;
                float[] radii = simulation.Radii;
                float[] inverseMass = simulation.InverseMass;
                int resolved = 0;

                for (int p = 0; p < PairCount; p++)
                {
                    int i = pairA[p];
                    int j = pairB[p];
                    Vector3 delta = positions[j] - positions[i];
                    float minimum = radii[i] + radii[j];
                    float distanceSquared = delta.sqrMagnitude;
                    if (distanceSquared >= minimum * minimum || distanceSquared < 1e-12f)
                        continue;

                    float weight = inverseMass[i] + inverseMass[j];
                    if (weight <= 0f)
                        continue;

                    float distance = Mathf.Sqrt(distanceSquared);
                    Vector3 normal = delta / distance;
                    float correction = (minimum - distance) * stiffness / weight;
                    positions[i] -= normal * (correction * inverseMass[i]);
                    positions[j] += normal * (correction * inverseMass[j]);
                    resolved++;

                    if (-normal.y > SupportNormalY)
                        simulation.MarkContact(i, -normal);
                    else if (normal.y > SupportNormalY)
                        simulation.MarkContact(j, normal);
                }

                simulation.Stats.ResolvedCollisions += resolved;
            }
        }
    }
}
