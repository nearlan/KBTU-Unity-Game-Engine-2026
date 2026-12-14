using RUSH.Enemies.WormSwarm.Runtime.AI;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using NUnit.Framework;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class WormLeapTests
    {
        private const float Step = 1f / 60f;
        private static readonly Vector3 Origin = new(500f, 0f, 500f);

        private WormSwarmSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            settings.enableLod = false;
            settings.regroupRadius = 50f;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void LaunchedWorm_BodyLandsNearAimPoint()
        {
            using WormSimulation simulation = CreateLyingWorm(null);
            Vector3 aim = simulation.BodyCenter(0) + new Vector3(3f, 0.8f, 0.5f);
            float flightTime = Launch(simulation, aim, 0f);

            StepFor(simulation, flightTime);
            Assert.Less(Vector3.Distance(simulation.BodyCenter(0), aim), 0.35f);

            StepFor(simulation, 2f * Step);
            Assert.IsFalse(simulation.IsLeaping(0));
        }

        [Test]
        public void LaunchedWorm_FliesHeadFirst()
        {
            using WormSimulation simulation = CreateLyingWorm(null);
            WormData worm = simulation.Worms[0];
            Vector3 aim = simulation.BodyCenter(0) + new Vector3(3f, 0.8f, 0f);
            float flightTime = Launch(simulation, aim, 0f);

            StepFor(simulation, flightTime * 0.3f);
            Vector3 head = simulation.HeadPosition(0);
            Vector3 tail = simulation.Positions[worm.FirstPoint + worm.PointCount - 1];
            Assert.Greater(head.y - tail.y, 0.15f, "The body stays level instead of following the arc.");
            Assert.Greater(head.x, tail.x, "The tail leads the leap.");
        }

        [Test]
        public void Windup_RearsHeadBeforeTheLeap()
        {
            using WormSimulation simulation = CreateLyingWorm(new GroundPlaneCollider(0f));
            for (int s = 0; s < 10; s++)
                simulation.Step(Step);

            float resting = simulation.HeadPosition(0).y;
            Launch(simulation, simulation.BodyCenter(0) + new Vector3(3f, 0.8f, 0f), 0.15f);

            StepFor(simulation, 0.1f);
            Assert.IsTrue(simulation.IsLeaping(0));
            Assert.AreEqual(0f, simulation.Worms[0].LeapTimer, "The worm left the ground before the windup ended.");
            Assert.Greater(simulation.HeadPosition(0).y - resting, 0.05f, "The head did not rear during the windup.");

            StepFor(simulation, 0.1f);
            Assert.Greater(simulation.Worms[0].LeapTimer, 0f, "The worm never sprang after the windup.");
        }

        [Test]
        public void LeapingWorm_WrithesInTheAir()
        {
            float amplitude = settings.leapWiggle;
            float still = MidFlightBend(0f);
            float writhing = MidFlightBend(amplitude);
            Assert.Greater(writhing, still + 0.02f);
        }

        [Test]
        public void LeapVelocity_NeverExceedsMaxSpeed()
        {
            float maxSpeed = settings.maxPointSpeed * 0.9f;
            bool reachable = SwarmAI.TryLeapVelocity(Origin, Origin + new Vector3(20f, 1f, 0f), settings.gravity, settings.damping,
                settings.leapArcHeight, maxSpeed, out Vector3 velocity, out _);
            Assert.IsTrue(!reachable || velocity.magnitude <= maxSpeed);

            Assert.IsTrue(SwarmAI.TryLeapVelocity(Origin, Origin + new Vector3(settings.leapMaxDistance, 1.3f, 0f), settings.gravity,
                settings.damping, settings.leapArcHeight, maxSpeed, out velocity, out _));
            Assert.LessOrEqual(velocity.magnitude, maxSpeed);
        }

        [Test]
        public void NearWorm_LeapsAndFarWorm_DoesNot()
        {
            bool[] leapt = RunChase(out int leaps);
            Assert.Greater(leaps, 0);
            Assert.IsTrue(leapt[0], "The worm within leap range never leapt.");
            Assert.IsFalse(leapt[1], "The worm out of leap range leapt.");
        }

        [Test]
        public void DisabledLeap_NeverLeaps()
        {
            settings.enableLeap = false;
            bool[] leapt = RunChase(out int leaps);
            Assert.AreEqual(0, leaps);
            Assert.IsFalse(leapt[0]);
        }

        private WormSimulation CreateLyingWorm(IEnvironmentCollider environment)
        {
            WormSimulation simulation = new(settings, 1, 10) { Environment = environment };
            simulation.Spawn(Origin, 0f, 3);
            WormData worm = simulation.Worms[0];
            for (int k = 0; k < worm.PointCount; k++)
            {
                int i = worm.FirstPoint + k;
                Vector3 position = Origin + new Vector3(-worm.SegmentLength * k, simulation.Radii[i], 0f);
                simulation.Positions[i] = position;
                simulation.Previous[i] = position;
            }

            return simulation;
        }

        private float Launch(WormSimulation simulation, Vector3 aim, float windup)
        {
            Assert.IsTrue(SwarmAI.TryLeapVelocity(simulation.BodyCenter(0), aim, settings.gravity, settings.damping, settings.leapArcHeight,
                settings.maxPointSpeed * 0.9f, out Vector3 velocity, out float flightTime));
            simulation.Launch(0, velocity, flightTime, windup);
            return flightTime;
        }

        private float MidFlightBend(float wiggle)
        {
            settings.leapWiggle = wiggle;
            using WormSimulation simulation = CreateLyingWorm(null);
            WormData worm = simulation.Worms[0];
            float flightTime = Launch(simulation, simulation.BodyCenter(0) + new Vector3(3f, 0.8f, 0f), 0f);

            float largest = 0f;
            int steps = Mathf.RoundToInt(flightTime * 0.8f / Step);
            for (int s = 0; s < steps; s++)
            {
                simulation.Step(Step);
                Vector3 head = simulation.HeadPosition(0);
                Vector3 tail = simulation.Positions[worm.FirstPoint + worm.PointCount - 1];
                Vector3 axis = (head - tail).normalized;
                for (int k = 1; k < worm.PointCount - 1; k++)
                {
                    Vector3 offset = simulation.Positions[worm.FirstPoint + k] - tail;
                    largest = Mathf.Max(largest, (offset - axis * Vector3.Dot(offset, axis)).magnitude);
                }
            }

            return largest;
        }

        private static void StepFor(WormSimulation simulation, float seconds)
        {
            int steps = Mathf.Max(1, Mathf.RoundToInt(seconds / Step));
            for (int s = 0; s < steps; s++)
                simulation.Step(Step);
        }

        private bool[] RunChase(out int leaps)
        {
            using WormSimulation simulation = new(settings, 2, 10);
            simulation.Environment = new GroundPlaneCollider(0f);
            simulation.Spawn(Origin, 0f, 3);
            WormData far = simulation.Worms[1];
            for (int i = far.FirstPoint; i < far.FirstPoint + far.PointCount; i++)
            {
                simulation.Positions[i] += new Vector3(20f, 0f, 0f);
                simulation.Previous[i] += new Vector3(20f, 0f, 0f);
            }

            Vector3 target = Origin + new Vector3(2.6f, 0f, 0f);
            SwarmAI ai = new(settings, new SwarmNavigation(settings.maxNavigationGroups), Origin);
            ai.SetEngulfTarget(target + Vector3.up * 0.4f, target + Vector3.up * 1.4f, 0.35f);

            bool[] leapt = new bool[2];
            float time = 0f;
            for (int s = 0; s < 120; s++)
            {
                ai.Step(simulation, true, target, Step, time);
                simulation.Step(Step);
                time += Step;
                for (int w = 0; w < 2; w++)
                    leapt[w] |= simulation.IsLeaping(w);
            }

            leaps = ai.Leaps;
            return leapt;
        }
    }
}
