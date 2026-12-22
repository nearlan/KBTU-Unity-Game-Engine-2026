using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using RUSH.Enemies.WormSwarm.Runtime.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class WormLodTests
    {
        private const float Step = 1f / 60f;

        private WormSwarmSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            settings.enableLod = true;
            settings.lodNearDistance = 20f;
            settings.lodFarDistance = 45f;
            settings.lodMidInterval = 2;
            settings.lodFarInterval = 4;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(settings);
        }

        [Test]
        public void NearWorm_UpdatesEveryStep()
        {
            using WormSimulation simulation = Create(Vector3.zero);
            Assert.AreEqual(8, CountUpdates(simulation, 8));
            Assert.AreEqual(1, simulation.Stats.NearWorms);
        }

        [Test]
        public void MidWorm_UpdatesEverySecondStep()
        {
            using WormSimulation simulation = Create(new Vector3(30f, 0f, 0f));
            Assert.AreEqual(4, CountUpdates(simulation, 8));
            Assert.AreEqual(1, simulation.Stats.MidWorms);
        }

        [Test]
        public void FarWorm_UpdatesEveryFourthStep()
        {
            using WormSimulation simulation = Create(new Vector3(100f, 0f, 0f));
            Assert.AreEqual(2, CountUpdates(simulation, 8));
            Assert.AreEqual(1, simulation.Stats.FarWorms);
        }

        [Test]
        public void DisabledLod_UpdatesEveryStep()
        {
            settings.enableLod = false;
            using WormSimulation simulation = Create(new Vector3(100f, 0f, 0f));
            Assert.AreEqual(8, CountUpdates(simulation, 8));
        }

        [Test]
        public void Groups_UpdateTogetherAndSpreadAcrossSteps()
        {
            using WormSimulation simulation = new(settings, 8, 8);
            simulation.Spawn(Vector3.zero, 1f, 3);
            for (int w = 0; w < simulation.WormCount; w++)
                simulation.Worms[w].Group = w % 4;
            simulation.HasLodReference = true;
            simulation.LodReference = new Vector3(200f, 0f, 0f);

            for (int s = 0; s < 8; s++)
            {
                simulation.Step(Step);
                if (s < 4)
                    continue;

                Assert.AreEqual(2, simulation.Stats.UpdatedWorms, $"Step {s} must update exactly one group.");
                int updatedGroup = -1;
                for (int w = 0; w < simulation.WormCount; w++)
                {
                    if (simulation.Worms[w].LodPending != 0)
                        continue;

                    if (updatedGroup < 0)
                        updatedGroup = simulation.Worms[w].Group;
                    Assert.AreEqual(updatedGroup, simulation.Worms[w].Group, "Worms of different groups updated in the same step.");
                }
            }
        }

        [Test]
        public void Group_WithNearWorm_StaysAtFullRate()
        {
            using WormSimulation simulation = new(settings, 2, 8);
            simulation.Spawn(Vector3.zero, 0f, 3);
            for (int k = 0; k < simulation.PointsPerWorm; k++)
            {
                simulation.Positions[simulation.Worms[1].FirstPoint + k] += new Vector3(100f, 0f, 0f);
                simulation.Previous[simulation.Worms[1].FirstPoint + k] += new Vector3(100f, 0f, 0f);
            }

            simulation.HasLodReference = true;
            simulation.LodReference = Vector3.zero;
            Assert.AreEqual(16, CountUpdates(simulation, 8));

            simulation.Worms[1].Group = 1;
            Assert.AreEqual(8 + 2, CountUpdates(simulation, 8));
        }

        [Test]
        public void FarWorm_FallsLikeNearWorm()
        {
            using WormSimulation near = Create(Vector3.zero);
            using WormSimulation far = Create(new Vector3(100f, 0f, 0f));
            float start = near.HeadPosition(0).y;

            for (int s = 0; s < 24; s++)
            {
                near.Step(Step);
                far.Step(Step);
            }

            float nearFall = start - near.HeadPosition(0).y;
            float farFall = start - far.HeadPosition(0).y;
            Assert.Greater(nearFall, 0.5f);
            Assert.AreEqual(nearFall, farFall, nearFall * 0.1f);
        }

        [Test]
        public void FarWorm_CrawlsAsFastAsNearWorm()
        {
            float near = Crawl(0f);
            float far = Crawl(100f);
            Assert.Greater(near, 4f);
            Assert.AreEqual(near, far, near * 0.05f);
        }

        [Test]
        public void VelocityIsPreservedWhenLodChanges()
        {
            settings.gravity = Vector3.zero;
            settings.damping = 0f;
            settings.wiggleAmplitude = 0f;
            using WormSimulation simulation = Create(Vector3.zero);

            Vector3 velocity = new(2f, 0f, 0f);
            float substep = Step / Mathf.Max(1, settings.substeps);
            for (int i = 0; i < simulation.PointCount; i++)
                simulation.Previous[i] = simulation.Positions[i] - velocity * substep;

            Vector3 start = simulation.HeadPosition(0);
            for (int s = 0; s < 4; s++)
                simulation.Step(Step);

            simulation.LodReference = new Vector3(100f, 0f, 0f);
            for (int s = 0; s < 8; s++)
                simulation.Step(Step);

            simulation.LodReference = Vector3.zero;
            for (int s = 0; s < 4; s++)
                simulation.Step(Step);

            float travelled = simulation.HeadPosition(0).x - start.x;
            Assert.AreEqual(velocity.x * Step * 16f, travelled, 0.02f);
        }

        [Test]
        public void MeshSkipsWormsThatDidNotUpdate()
        {
            using WormSimulation simulation = Create(new Vector3(100f, 0f, 0f));
            using WormMeshBuilder builder = new(1, simulation.PointsPerWorm, 5);
            builder.BuildVertices(simulation);
            Vector3 built = builder.Vertices[0];

            simulation.Step(Step);
            Assert.AreEqual(0, simulation.Stats.UpdatedWorms);
            simulation.Positions[0] += Vector3.up;
            builder.BuildVertices(simulation);
            Assert.AreEqual(built, builder.Vertices[0]);

            for (int s = 0; s < 3; s++)
                simulation.Step(Step);
            builder.BuildVertices(simulation);
            Assert.AreNotEqual(built, builder.Vertices[0]);
        }

        private WormSimulation Create(Vector3 reference)
        {
            WormSimulation simulation = new(settings, 1, 8);
            simulation.Spawn(new Vector3(0f, 5f, 0f), 0f, 1);
            simulation.HasLodReference = true;
            simulation.LodReference = reference;
            return simulation;
        }

        private float Crawl(float distance)
        {
            using WormSimulation simulation = new(settings, 1, 10);
            simulation.Environment = new GroundPlaneCollider(0f);
            simulation.Spawn(Vector3.zero, 0f, 5);
            simulation.HasLodReference = true;
            Vector3 start = simulation.HeadPosition(0);
            Vector3 offset = new(0f, 0f, -distance);

            for (int s = 0; s < 300; s++)
            {
                Vector3 head = simulation.HeadPosition(0);
                simulation.Worms[0].HasTarget = true;
                simulation.Worms[0].Target = head + new Vector3(10f, 0f, 0f);
                simulation.LodReference = head + offset;
                simulation.Step(Step);
            }

            return simulation.HeadPosition(0).x - start.x;
        }

        private static int CountUpdates(WormSimulation simulation, int steps)
        {
            int updates = 0;
            for (int s = 0; s < steps; s++)
            {
                simulation.Step(Step);
                updates += simulation.Stats.UpdatedWorms;
            }

            return updates;
        }
    }
}
