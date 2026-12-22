using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class WormPhysicsTests
    {
        private WormSwarmSettings settings;
        private WormSimulation simulation;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            simulation?.Dispose();
            simulation = null;
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void DistanceConstraint_ConvergesToRestLength()
        {
            using NativeArray<float3> positions = new(new[] { float3.zero, new float3(2f, 0f, 0f) }, Allocator.Temp);
            using NativeArray<float> inverseMass = new(new[] { 1f, 1f }, Allocator.Temp);

            for (int i = 0; i < 10; i++)
                ConstraintSolver.SolveDistance(positions, inverseMass, 0, 1, 1f, 1f);

            Assert.AreEqual(1f, math.distance(positions[0], positions[1]), 1e-4f);
            Assert.AreEqual(1f, (positions[0] + positions[1]).x * 0.5f, 1e-4f, "Equal masses must move symmetrically around the midpoint.");
        }

        [Test]
        public void DistanceConstraint_PinnedPointDoesNotMove()
        {
            using NativeArray<float3> positions = new(new[] { float3.zero, new float3(0f, -3f, 0f) }, Allocator.Temp);
            using NativeArray<float> inverseMass = new(new[] { 0f, 1f }, Allocator.Temp);

            ConstraintSolver.SolveDistance(positions, inverseMass, 0, 1, 1f, 1f);

            Assert.AreEqual(0f, math.length(positions[0]), 1e-6f);
            Assert.AreEqual(-1f, positions[1].y, 1e-4f);
        }

        [Test]
        public void Verlet_FreeFallMatchesAnalyticSolution()
        {
            using NativeArray<float3> positions = new(1, Allocator.Temp);
            using NativeArray<float3> previous = new(1, Allocator.Temp);
            using NativeArray<float3> accelerations = new(new[] { new float3(0f, -10f, 0f) }, Allocator.Temp);
            using NativeArray<byte> active = new(new byte[] { 1 }, Allocator.Temp);
            const float step = 0.01f;
            const int steps = 100;

            for (int i = 0; i < steps; i++)
                VerletSolver.Integrate(positions, previous, accelerations, active, 1, step, 0f, 1000f);

            float expected = -0.5f * 10f * (steps * step) * (steps * step);
            Assert.AreEqual(expected, positions[0].y, Mathf.Abs(expected) * 0.02f);
        }

        [Test]
        public void Verlet_InactivePointsAreSkipped()
        {
            using NativeArray<float3> positions = new(new[] { new float3(1f) }, Allocator.Temp);
            using NativeArray<float3> previous = new(new[] { new float3(1f) }, Allocator.Temp);
            using NativeArray<float3> accelerations = new(new[] { new float3(0f, -10f, 0f) }, Allocator.Temp);
            using NativeArray<byte> active = new(new byte[] { 0 }, Allocator.Temp);

            VerletSolver.Integrate(positions, previous, accelerations, active, 1, 0.02f, 0f, 100f);

            Assert.AreEqual(1f, positions[0].y);
        }

        [Test]
        public void Worm_KeepsBodyLengthWhileCrawling()
        {
            simulation = CreateSingleWorm(10);
            ref WormData worm = ref simulation.Worms[0];
            worm.HasTarget = true;
            worm.Target = new Vector3(20f, 0f, 20f);

            float maxError = 0f;
            for (int step = 0; step < 300; step++)
            {
                simulation.Step(settings.fixedTimestep);
                maxError = Mathf.Max(maxError, MaxSegmentError(simulation, 0));
            }

            Assert.Less(maxError, 0.15f, "Segments must stay within 15% of their rest length.");
            AssertFinite(simulation);
        }

        [Test]
        public void Worm_CrawlsTowardsTarget()
        {
            simulation = CreateSingleWorm(8);
            Vector3 target = new(10f, 0f, 0f);
            ref WormData worm = ref simulation.Worms[0];
            worm.HasTarget = true;
            worm.Target = target;
            float startDistance = Vector3.Distance(Planar(simulation.HeadPosition(0)), target);

            for (int step = 0; step < 180; step++)
                simulation.Step(settings.fixedTimestep);

            float endDistance = Vector3.Distance(Planar(simulation.HeadPosition(0)), target);
            Assert.Less(endDistance, startDistance - 2f, "The worm should crawl at least 2 m closer in 3 s.");
        }

        [Test]
        public void Worm_RestsOnGround()
        {
            simulation = CreateSingleWorm(8);
            for (int step = 0; step < 120; step++)
                simulation.Step(settings.fixedTimestep);

            for (int i = 0; i < simulation.PointCount; i++)
                Assert.GreaterOrEqual(simulation.Positions[i].y, simulation.Radii[i] - 0.01f);
        }

        [Test]
        public void Kill_DeactivatesPointsAndCountsAlive()
        {
            simulation = new WormSimulation(settings, 3, 8);
            simulation.Spawn(Vector3.zero, 1f, 1);

            Assert.IsTrue(simulation.Kill(1));
            Assert.IsFalse(simulation.Kill(1));
            Assert.AreEqual(2, simulation.AliveCount);
            Assert.AreEqual(0, simulation.PointActive[simulation.Worms[1].FirstPoint]);
        }

        private WormSimulation CreateSingleWorm(int points)
        {
            WormSimulation created = new(settings, 1, points)
            {
                Environment = new GroundPlaneCollider(0f)
            };
            created.Spawn(Vector3.zero, 0f, 7);
            return created;
        }

        private static float MaxSegmentError(WormSimulation simulation, int wormIndex)
        {
            WormData worm = simulation.Worms[wormIndex];
            float maxError = 0f;
            for (int k = 0; k < worm.PointCount - 1; k++)
            {
                int i = worm.FirstPoint + k;
                float length = Vector3.Distance(simulation.Positions[i], simulation.Positions[i + 1]);
                maxError = Mathf.Max(maxError, Mathf.Abs(length - worm.SegmentLength) / worm.SegmentLength);
            }

            return maxError;
        }

        private static void AssertFinite(WormSimulation simulation)
        {
            for (int i = 0; i < simulation.PointCount; i++)
            {
                Vector3 p = simulation.Positions[i];
                Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z), $"Point {i} is NaN");
            }
        }

        private static Vector3 Planar(Vector3 value) => new(value.x, 0f, value.z);
    }
}
