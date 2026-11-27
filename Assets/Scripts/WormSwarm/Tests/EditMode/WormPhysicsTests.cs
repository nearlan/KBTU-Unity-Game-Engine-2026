using NUnit.Framework;
using UnityEngine;

namespace RUSH.WormSwarm.Tests
{
    public class WormPhysicsTests
    {
        private WormSwarmSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void DistanceConstraint_ConvergesToRestLength()
        {
            Vector3[] positions = { Vector3.zero, new(2f, 0f, 0f) };
            float[] inverseMass = { 1f, 1f };

            for (int i = 0; i < 10; i++)
                ConstraintSolver.SolveDistance(positions, inverseMass, 0, 1, 1f, 1f);

            Assert.AreEqual(1f, Vector3.Distance(positions[0], positions[1]), 1e-4f);
            Assert.AreEqual(1f, (positions[0] + positions[1]).x * 0.5f, 1e-4f, "Equal masses must move symmetrically around the midpoint.");
        }

        [Test]
        public void DistanceConstraint_PinnedPointDoesNotMove()
        {
            Vector3[] positions = { Vector3.zero, new(0f, -3f, 0f) };
            float[] inverseMass = { 0f, 1f };

            ConstraintSolver.SolveDistance(positions, inverseMass, 0, 1, 1f, 1f);

            Assert.AreEqual(Vector3.zero, positions[0]);
            Assert.AreEqual(-1f, positions[1].y, 1e-4f);
        }

        [Test]
        public void Verlet_FreeFallMatchesAnalyticSolution()
        {
            Vector3[] positions = { Vector3.zero };
            Vector3[] previous = { Vector3.zero };
            Vector3[] accelerations = { new(0f, -10f, 0f) };
            byte[] active = { 1 };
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
            Vector3[] positions = { Vector3.one };
            Vector3[] previous = { Vector3.one };
            Vector3[] accelerations = { new(0f, -10f, 0f) };
            byte[] active = { 0 };

            VerletSolver.Integrate(positions, previous, accelerations, active, 1, 0.02f, 0f, 100f);

            Assert.AreEqual(Vector3.one, positions[0]);
        }

        [Test]
        public void Worm_KeepsBodyLengthWhileCrawling()
        {
            WormSimulation simulation = CreateSingleWorm(10);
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
            WormSimulation simulation = CreateSingleWorm(8);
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
            WormSimulation simulation = CreateSingleWorm(8);
            for (int step = 0; step < 120; step++)
                simulation.Step(settings.fixedTimestep);

            for (int i = 0; i < simulation.PointCount; i++)
                Assert.GreaterOrEqual(simulation.Positions[i].y, simulation.Radii[i] - 0.01f);
        }

        [Test]
        public void Kill_DeactivatesPointsAndCountsAlive()
        {
            WormSimulation simulation = new(settings, 3, 8);
            simulation.Spawn(Vector3.zero, 1f, 1);

            Assert.IsTrue(simulation.Kill(1));
            Assert.IsFalse(simulation.Kill(1));
            Assert.AreEqual(2, simulation.AliveCount);
            Assert.AreEqual(0, simulation.PointActive[simulation.Worms[1].FirstPoint]);
        }

        private WormSimulation CreateSingleWorm(int points)
        {
            WormSimulation simulation = new(settings, 1, points)
            {
                Environment = new GroundPlaneCollider(0f)
            };
            simulation.Spawn(Vector3.zero, 0f, 7);
            return simulation;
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
