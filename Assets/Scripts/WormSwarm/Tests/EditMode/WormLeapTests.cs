using NUnit.Framework;
using UnityEngine;

namespace RUSH.WormSwarm.Tests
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
        public void LaunchedWorm_LandsNearAimPoint()
        {
            using WormSimulation simulation = new(settings, 1, 10);
            simulation.Spawn(Origin + Vector3.up * 0.5f, 0f, 3);
            Vector3 head = simulation.HeadPosition(0);
            Vector3 aim = head + new Vector3(3f, 0.8f, 0.5f);

            Assert.IsTrue(SwarmAI.TryLeapVelocity(head, aim, settings.gravity, settings.damping, settings.leapSpeed,
                settings.maxPointSpeed * 0.9f, out Vector3 velocity, out float flightTime));
            simulation.Launch(0, velocity, flightTime);
            Assert.IsTrue(simulation.IsLeaping(0));

            int steps = Mathf.RoundToInt(flightTime / Step);
            for (int s = 0; s < steps; s++)
                simulation.Step(Step);

            Assert.Less(Vector3.Distance(simulation.HeadPosition(0), aim), 0.35f);

            simulation.Step(Step);
            simulation.Step(Step);
            Assert.IsFalse(simulation.IsLeaping(0));
        }

        [Test]
        public void LeapVelocity_NeverExceedsMaxSpeed()
        {
            float maxSpeed = settings.maxPointSpeed * 0.9f;
            bool reachable = SwarmAI.TryLeapVelocity(Origin, Origin + new Vector3(20f, 1f, 0f), settings.gravity, settings.damping,
                settings.leapSpeed, maxSpeed, out Vector3 velocity, out _);
            Assert.IsTrue(!reachable || velocity.magnitude <= maxSpeed);

            Assert.IsTrue(SwarmAI.TryLeapVelocity(Origin, Origin + new Vector3(settings.leapMaxDistance, 1f, 0f), settings.gravity,
                settings.damping, settings.leapSpeed, maxSpeed, out velocity, out _));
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
