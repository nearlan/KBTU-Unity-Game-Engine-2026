using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace RUSH.WormSwarm.Tests
{
    public class WormCollisionTests
    {
        [Test]
        public void NeighborQuery_FindsEveryCloseOverlappingPairExactlyOnce()
        {
            const int count = 1500;
            const float radius = 0.08f;
            System.Random random = new(11);
            Vector3[] positions = new Vector3[count];
            byte[] active = new byte[count];
            for (int i = 0; i < count; i++)
            {
                positions[i] = new Vector3((float)random.NextDouble() * 4f - 2f, (float)random.NextDouble(), (float)random.NextDouble() * 4f - 2f);
                active[i] = 1;
            }

            SpatialHashGrid grid = new(count, 256, radius * 2f);
            grid.Build(positions, active, count);
            Assert.AreEqual(count, grid.EntryCount);

            HashSet<long> expected = new();
            for (int i = 0; i < count; i++)
            {
                for (int j = i + 1; j < count; j++)
                {
                    if ((positions[i] - positions[j]).sqrMagnitude < (2f * radius) * (2f * radius))
                        expected.Add((long)i * count + j);
                }
            }

            HashSet<long> found = new();
            int[] buckets = new int[SpatialHashGrid.NeighborCells];
            for (int i = 0; i < count; i++)
            {
                int bucketCount = grid.GatherNeighborBuckets(grid.CellOf(positions[i]), buckets);
                for (int b = 0; b < bucketCount; b++)
                {
                    for (int e = grid.BucketStart[buckets[b]]; e < grid.BucketStart[buckets[b] + 1]; e++)
                    {
                        int j = grid.Entries[e];
                        if (j <= i || (positions[i] - positions[j]).sqrMagnitude >= (2f * radius) * (2f * radius))
                            continue;

                        Assert.IsTrue(found.Add((long)i * count + j), $"Pair {i}-{j} visited twice.");
                    }
                }
            }

            Assert.Greater(expected.Count, 0);
            CollectionAssert.AreEquivalent(expected, found);
        }

        [Test]
        public void Build_SkipsInactivePoints()
        {
            Vector3[] positions = { Vector3.zero, Vector3.one, Vector3.one * 2f };
            byte[] active = { 1, 0, 1 };
            SpatialHashGrid grid = new(3, 64, 0.5f);

            grid.Build(positions, active, 3);

            Assert.AreEqual(2, grid.EntryCount);
        }

        [Test]
        public void WormCollisions_SeparateOverlappingWorms()
        {
            WormSwarmSettings settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            try
            {
                WormSimulation simulation = new(settings, 2, 8) { Environment = new GroundPlaneCollider(0f) };
                simulation.Spawn(Vector3.zero, 0f, 1);
                WormData second = simulation.Worms[1];
                for (int k = 0; k < 8; k++)
                {
                    int i = second.FirstPoint + k;
                    simulation.Positions[i] = simulation.Positions[k] + new Vector3(0.01f, 0f, 0f);
                    simulation.Previous[i] = simulation.Positions[i];
                }

                simulation.Step(settings.fixedTimestep);
                Assert.Greater(simulation.Stats.ResolvedCollisions, 0, "The first step must resolve the overlap.");

                for (int step = 1; step < 60; step++)
                    simulation.Step(settings.fixedTimestep);

                float closest = float.MaxValue;
                for (int a = 0; a < 8; a++)
                {
                    for (int b = 8; b < 16; b++)
                    {
                        float gap = Vector3.Distance(simulation.Positions[a], simulation.Positions[b]) - simulation.Radii[a] - simulation.Radii[b];
                        closest = Mathf.Min(closest, gap);
                    }
                }

                Assert.Greater(closest, -0.02f, "Worms must not stay interpenetrated.");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
