using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Jobs;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using NUnit.Framework;
using Unity.Collections;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class WormClimbingTests
    {
        private const float Step = 1f / 60f;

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
        public void ClimbingWorm_CrawlsOverWallTowardsTarget()
        {
            settings.climbing = true;
            Vector2 result = CrawlTowardsWall();
            Assert.Greater(result.y, 1.2f, "The worm never reached the top of the wall.");
            Assert.Greater(result.x, 1.6f, "The worm did not get past the wall.");
        }

        [Test]
        public void GroundWorm_StaysInFrontOfWall()
        {
            settings.climbing = false;
            Vector2 result = CrawlTowardsWall();
            Assert.Less(result.y, 0.6f);
            Assert.Less(result.x, 1.2f);
        }

        [Test]
        public void ClimbingWorm_HangsOnVerticalWall()
        {
            settings.climbing = true;
            Assert.Greater(HeadHeightOnWall(), 1.6f, "The worm slid down the wall.");
        }

        [Test]
        public void GroundWorm_SlidesDownVerticalWall()
        {
            settings.climbing = false;
            Assert.Less(HeadHeightOnWall(), 1f);
        }

        [Test]
        public void RearingWorm_LiftsItsHead()
        {
            settings.rearInterval = 2f;
            settings.rearDuration = 1f;
            Assert.Greater(MaxHeadHeight(1f), settings.segmentLength * 2.5f);
            Assert.Less(MaxHeadHeight(0f), settings.segmentLength);
        }

        [Test]
        public void RearAmount_PeaksInsideTheRearWindow()
        {
            float peak = 0f;
            int active = 0;
            const int samples = 400;
            for (int s = 0; s < samples; s++)
            {
                float amount = SimulationMath.RearAmount(s * 0.02f, 1.3f, 1f, 2f, 0.5f);
                peak = Mathf.Max(peak, amount);
                if (amount > 0f)
                    active++;
            }

            Assert.Greater(peak, 0.95f);
            Assert.That(active / (float)samples, Is.InRange(0.1f, 0.5f));
            Assert.AreEqual(0f, SimulationMath.RearAmount(1f, 1.3f, 0f, 2f, 0.5f));
        }

        private Vector2 CrawlTowardsWall()
        {
            using WormSimulation simulation = new(settings, 1, 10);
            simulation.Environment = new GroundPlaneCollider(0f);
            simulation.SecondaryEnvironment = new BoxCollider3D(new Vector3(1f, 0f, -40f), new Vector3(1.3f, 1.2f, 40f));
            simulation.Spawn(new Vector3(-1f, 0f, 0f), 0f, 3);
            Align(simulation, new Vector3(-0.2f, 0f, 0f), Vector3.right);

            float highest = 0f;
            for (int s = 0; s < 900; s++)
            {
                simulation.Worms[0].HasTarget = true;
                simulation.Worms[0].Target = new Vector3(5f, 0f, 0f);
                simulation.Step(Step);
                highest = Mathf.Max(highest, simulation.HeadPosition(0).y);
            }

            return new Vector2(simulation.HeadPosition(0).x, highest);
        }

        private float HeadHeightOnWall()
        {
            using WormSimulation simulation = new(settings, 1, 10);
            simulation.Environment = new GroundPlaneCollider(0f);
            simulation.SecondaryEnvironment = new BoxCollider3D(new Vector3(-1f, 0f, -5f), new Vector3(0f, 6f, 5f));
            simulation.Spawn(Vector3.zero, 0f, 3);

            for (int k = 0; k < simulation.PointsPerWorm; k++)
            {
                Vector3 position = new(simulation.Radii[k], 2.5f - k * settings.segmentLength, 0f);
                simulation.Positions[k] = position;
                simulation.Previous[k] = position;
            }

            for (int s = 0; s < 180; s++)
                simulation.Step(Step);

            return simulation.HeadPosition(0).y;
        }

        private float MaxHeadHeight(float rear)
        {
            using WormSimulation simulation = new(settings, 1, 10);
            simulation.Environment = new GroundPlaneCollider(0f);
            simulation.Spawn(Vector3.zero, 0f, 3);

            float highest = 0f;
            for (int s = 0; s < 300; s++)
            {
                simulation.Worms[0].RearWeight = rear;
                simulation.Step(Step);
                highest = Mathf.Max(highest, simulation.HeadPosition(0).y);
            }

            return highest;
        }

        private static void Align(WormSimulation simulation, Vector3 head, Vector3 heading)
        {
            WormData worm = simulation.Worms[0];
            for (int k = 0; k < worm.PointCount; k++)
            {
                int i = worm.FirstPoint + k;
                Vector3 position = head - heading * (worm.SegmentLength * k) + Vector3.up * simulation.Radii[i];
                simulation.Positions[i] = position;
                simulation.Previous[i] = position;
            }
        }

        private sealed class BoxCollider3D : IEnvironmentCollider
        {
            private readonly Vector3 min;
            private readonly Vector3 max;

            public BoxCollider3D(Vector3 min, Vector3 max)
            {
                this.min = min;
                this.max = max;
            }

            public void Resolve(WormSimulation simulation, float deltaTime)
            {
                NativeArray<Vector3> positions = simulation.Positions;
                for (int i = 0; i < simulation.PointCount; i++)
                {
                    if (simulation.PointScale[i] <= 0f)
                        continue;

                    Vector3 position = positions[i];
                    float radius = simulation.Radii[i];
                    Vector3 closest = Vector3.Max(min, Vector3.Min(max, position));
                    Vector3 offset = position - closest;
                    float distance = offset.magnitude;

                    if (distance < 1e-6f)
                    {
                        Vector3 normal = InsideNormal(position, out float depth);
                        positions[i] = position + normal * (depth + radius);
                        simulation.MarkContact(i, normal);
                        continue;
                    }

                    if (distance >= radius + EnvironmentCollisionSolver.ContactMargin)
                        continue;

                    Vector3 direction = offset / distance;
                    if (distance < radius)
                        positions[i] = closest + direction * radius;
                    simulation.MarkContact(i, direction);
                }
            }

            private Vector3 InsideNormal(Vector3 position, out float depth)
            {
                Vector3 toMin = position - min;
                Vector3 toMax = max - position;
                depth = toMin.x;
                Vector3 normal = Vector3.left;
                Check(toMax.x, Vector3.right, ref depth, ref normal);
                Check(toMin.y, Vector3.down, ref depth, ref normal);
                Check(toMax.y, Vector3.up, ref depth, ref normal);
                Check(toMin.z, Vector3.back, ref depth, ref normal);
                Check(toMax.z, Vector3.forward, ref depth, ref normal);
                return normal;
            }

            private static void Check(float candidate, Vector3 direction, ref float depth, ref Vector3 normal)
            {
                if (candidate >= depth)
                    return;

                depth = candidate;
                normal = direction;
            }
        }
    }
}
