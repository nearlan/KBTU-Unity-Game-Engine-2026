using RUSH.Enemies.WormSwarm.Runtime.Core;
using NUnit.Framework;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class WormStepTests
    {
        private const float Step = 1f / 60f;
        private static readonly Vector3 Origin = new(500f, 5f, 500f);

        private WormSwarmSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            settings.enableLod = false;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void MergedSteps_MoveLikeFixedSteps()
        {
            using WormSimulation fixedSteps = CreateMovingWorm(new Vector3(2f, 1f, 0f));
            using WormSimulation merged = CreateMovingWorm(new Vector3(2f, 1f, 0f));

            for (int s = 0; s < 60; s++)
                fixedSteps.Step(Step);
            for (int s = 0; s < 30; s++)
                merged.Step(Step * 2f);

            Assert.Less(Vector3.Distance(fixedSteps.BodyCenter(0), merged.BodyCenter(0)), 0.1f);
        }

        [Test]
        public void ChangingStepLength_PreservesVelocity()
        {
            settings.gravity = Vector3.zero;
            settings.damping = 0f;
            settings.wiggleAmplitude = 0f;
            using WormSimulation simulation = CreateMovingWorm(new Vector3(2f, 0f, 0f));
            Vector3 start = simulation.BodyCenter(0);

            float elapsed = 0f;
            foreach (int multiple in new[] { 1, 1, 1, 2, 2, 3, 1, 3, 2, 1, 1 })
            {
                simulation.Step(Step * multiple);
                elapsed += Step * multiple;
            }

            Assert.AreEqual(2f * elapsed, simulation.BodyCenter(0).x - start.x, 0.02f);
        }

        private WormSimulation CreateMovingWorm(Vector3 velocity)
        {
            WormSimulation simulation = new(settings, 1, 10);
            simulation.Spawn(Origin, 0f, 3);
            float substep = Step / Mathf.Max(1, settings.substeps);
            for (int i = 0; i < simulation.PointCount; i++)
                simulation.Previous[i] = simulation.Positions[i] - velocity * substep;
            return simulation;
        }
    }
}
