using RUSH.Enemies.WormSwarm.Runtime.Combat;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using NUnit.Framework;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class SwarmRaycastTests
    {
        private WormSwarmSettings settings;
        private WormSimulation simulation;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            simulation = new WormSimulation(settings, 5, 10);
            simulation.Spawn(Vector3.zero, 2f, 9);
        }

        [TearDown]
        public void TearDown()
        {
            simulation.Dispose();
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void Ray_HitsTheClosestWormPoint()
        {
            Vector3 target = simulation.Positions[simulation.Worms[2].FirstPoint + 5];
            Vector3 origin = target + Vector3.up * 5f;
            Ray ray = new(origin, Vector3.down);

            bool hit = SwarmRaycaster.Raycast(simulation, ray, 100f, 1f, out int worm, out int point, out float distance,
                out Vector3 normal);

            Assert.IsTrue(hit);
            Assert.AreEqual(5f - simulation.Radii[point], distance, 0.05f);
            Assert.Greater(normal.y, 0.5f);
            Assert.AreEqual(simulation.PointWorm[point], worm);
        }

        [Test]
        public void Ray_MissesWhenPointingAway()
        {
            Ray ray = new(new Vector3(0f, 5f, 0f), Vector3.up);
            Assert.IsFalse(SwarmRaycaster.Raycast(simulation, ray, 100f, 1.6f, out _, out _, out _, out _));
        }

        [Test]
        public void Ray_RespectsMaxDistance()
        {
            Vector3 target = simulation.Positions[simulation.Worms[0].FirstPoint];
            Ray ray = new(target + Vector3.up * 5f, Vector3.down);
            Assert.IsFalse(SwarmRaycaster.Raycast(simulation, ray, 2f, 1f, out _, out _, out _, out _));
        }

        [Test]
        public void Ray_IgnoresDeadWorms()
        {
            for (int w = 0; w < simulation.WormCount; w++)
                simulation.Kill(w);

            Vector3 target = simulation.Positions[simulation.Worms[1].FirstPoint];
            Ray ray = new(target + Vector3.up * 5f, Vector3.down);
            Assert.IsFalse(SwarmRaycaster.Raycast(simulation, ray, 100f, 1f, out _, out _, out _, out _));
        }
    }
}
