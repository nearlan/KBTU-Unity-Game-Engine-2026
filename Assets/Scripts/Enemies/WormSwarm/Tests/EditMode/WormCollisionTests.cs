using System.Collections.Generic;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class WormCollisionTests
    {
        [Test]
        public void Neighbors_ContainEveryOverlappingPairOnceForEachPoint()
        {
            const int count = 1500;
            const float radius = 0.08f;
            System.Random random = new(11);
            NativeArray<float3> positions = new(count, Allocator.TempJob);
            NativeArray<float> radii = new(count, Allocator.TempJob);
            NativeArray<int> pointWorm = new(count, Allocator.TempJob);
            NativeArray<byte> active = new(count, Allocator.TempJob);
            NativeArray<float> scale = new(count, Allocator.TempJob);
            SpatialHashGrid grid = new(count, 256);
            try
            {
                for (int i = 0; i < count; i++)
                {
                    positions[i] = new float3((float)random.NextDouble() * 4f - 2f, (float)random.NextDouble(),
                        (float)random.NextDouble() * 4f - 2f);
                    radii[i] = radius;
                    pointWorm[i] = i;
                    active[i] = 1;
                    scale[i] = 1f;
                }

                float cellSize = radius * 2f;
                grid.ScheduleNeighbors(positions, radii, pointWorm, scale, count, cellSize, 0f,
                    grid.ScheduleBuild(positions, radii, pointWorm, active, count, cellSize, default)).Complete();

                Assert.AreEqual(count, grid.EntryCount);

                HashSet<long> expected = new();
                for (int i = 0; i < count; i++)
                {
                    for (int j = 0; j < count; j++)
                    {
                        if (i != j && math.distancesq(positions[i], positions[j]) < 4f * radius * radius)
                            expected.Add((long)i * count + j);
                    }
                }

                HashSet<long> found = new();
                for (int i = 0; i < count; i++)
                {
                    for (int n = 0; n < grid.NeighborCounts[i]; n++)
                    {
                        int j = grid.Neighbors[i * SpatialHashGrid.NeighborsPerPoint + n];
                        Assert.IsTrue(found.Add((long)i * count + j), $"Neighbor {j} listed twice for point {i}.");
                    }
                }

                Assert.Greater(expected.Count, 0);
                CollectionAssert.AreEquivalent(expected, found);
            }
            finally
            {
                grid.Dispose();
                positions.Dispose();
                radii.Dispose();
                pointWorm.Dispose();
                active.Dispose();
                scale.Dispose();
            }
        }

        [Test]
        public void Build_SkipsInactivePoints()
        {
            using NativeArray<float3> positions = new(new[] { float3.zero, new float3(1f), new float3(2f) }, Allocator.TempJob);
            using NativeArray<byte> active = new(new byte[] { 1, 0, 1 }, Allocator.TempJob);
            using NativeArray<float> radii = new(new[] { 0.1f, 0.1f, 0.1f }, Allocator.TempJob);
            using NativeArray<int> pointWorm = new(new[] { 0, 1, 2 }, Allocator.TempJob);
            using SpatialHashGrid grid = new(3, 64);

            grid.ScheduleBuild(positions, radii, pointWorm, active, 3, 0.5f, default).Complete();

            Assert.AreEqual(2, grid.EntryCount);
        }

        [Test]
        public void Neighbors_ExcludeAdjacentPointsOfTheSameWorm()
        {
            WormSwarmSettings settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            try
            {
                using WormSimulation simulation = new(settings, 1, 8);
                simulation.Spawn(Vector3.zero, 0f, 1);
                simulation.Grid.ScheduleNeighbors(simulation.Points, simulation.Radii, simulation.PointWorm, simulation.PointScale,
                    simulation.PointCount, settings.gridCellSize, settings.PairMargin,
                    simulation.Grid.ScheduleBuild(simulation.Points, simulation.Radii, simulation.PointWorm,
                        simulation.PointActive, simulation.PointCount, settings.gridCellSize, default)).Complete();

                for (int i = 0; i < simulation.PointCount; i++)
                {
                    for (int n = 0; n < simulation.Grid.NeighborCounts[i]; n++)
                    {
                        int j = simulation.Grid.Neighbors[i * SpatialHashGrid.NeighborsPerPoint + n];
                        Assert.Greater(Mathf.Abs(i - j), SpatialHashGrid.ExcludedNeighbors);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void WormCollisions_SeparateOverlappingWorms()
        {
            WormSwarmSettings settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            try
            {
                using WormSimulation simulation = new(settings, 2, 8) { Environment = new GroundPlaneCollider(0f) };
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
                        float gap = Vector3.Distance(simulation.Positions[a], simulation.Positions[b])
                            - simulation.Radii[a] - simulation.Radii[b];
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
