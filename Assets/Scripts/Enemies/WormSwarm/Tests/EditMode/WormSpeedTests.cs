using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using NUnit.Framework;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class WormSpeedTests
    {
        private const float Step = 1f / 60f;
        private const float PlayerSprintSpeed = 6.5f;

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
        public void ChasingWorm_CrawlsAboutHalfAgainAsFast()
        {
            float regular = Crawl(1f, 1f);
            float chasing = Crawl(settings.chaseSpeedMultiplier, 1f);
            Assert.That(chasing / regular, Is.InRange(1.3f, 1.8f));
        }

        [Test]
        public void FastestWorm_StaysBelowMaxCrawlSpeed()
        {
            float fastest = Crawl(10f, 1f + settings.moveSpeedVariation);
            Assert.LessOrEqual(fastest, settings.maxCrawlSpeed);
        }

        [Test]
        public void DefaultMaxCrawlSpeed_IsBelowPlayerSprint()
        {
            Assert.Less(settings.maxCrawlSpeed, PlayerSprintSpeed);
            Assert.GreaterOrEqual(settings.attackSpeedMultiplier, settings.chaseSpeedMultiplier);
        }

        private float Crawl(float multiplier, float variation)
        {
            using WormSimulation simulation = new(settings, 1, 10);
            simulation.Environment = new GroundPlaneCollider(0f);
            simulation.Spawn(Vector3.zero, 0f, 5);
            simulation.Worms[0].Speed = settings.moveSpeed * variation;

            Vector3 start = Vector3.zero;
            for (int s = 0; s < 360; s++)
            {
                if (s == 60)
                    start = simulation.HeadPosition(0);

                simulation.Worms[0].HasTarget = true;
                simulation.Worms[0].SpeedMultiplier = multiplier;
                simulation.Worms[0].Target = simulation.HeadPosition(0) + new Vector3(10f, 0f, 0f);
                simulation.Step(Step);
            }

            Vector3 travelled = simulation.HeadPosition(0) - start;
            travelled.y = 0f;
            return travelled.magnitude / (300 * Step);
        }
    }
}
