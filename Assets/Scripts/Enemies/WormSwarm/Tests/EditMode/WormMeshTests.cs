using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class WormMeshTests
    {
        private WormSwarmSettings settings;
        private WormSimulation simulation;
        private WormMeshBuilder builder;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            settings.meshSides = 5;
        }

        [TearDown]
        public void TearDown()
        {
            builder?.Dispose();
            simulation?.Dispose();
            builder = null;
            simulation = null;
            Object.DestroyImmediate(settings);
        }

        [TestCase(1, 8, 4)]
        [TestCase(20, 8, 5)]
        [TestCase(50, 12, 6)]
        public void Topology_HasExpectedCountsAndValidIndices(int worms, int points, int sides)
        {
            settings.meshSides = sides;
            simulation = Spawn(worms, points);
            builder = new WormMeshBuilder(worms, points, sides);
            builder.BuildIndices(simulation.Worms);

            Assert.AreEqual(worms * (points * sides + 2), builder.VertexCount);
            Assert.AreEqual(worms * ((points - 1) * sides * 2 + sides * 2) * 3, builder.IndexCount);
            for (int i = 0; i < builder.IndexCount; i++)
                Assert.That(builder.Indices[i], Is.InRange(0, builder.VertexCount - 1));
        }

        [Test]
        public void Triangles_FaceOutwards()
        {
            simulation = Spawn(3, 10);
            builder = new WormMeshBuilder(3, 10, 5);
            builder.BuildIndices(simulation.Worms);
            builder.BuildVertices(simulation);

            for (int t = 0; t < builder.IndexCount; t += 3)
            {
                Vector3 a = builder.Vertices[builder.Indices[t]];
                Vector3 b = builder.Vertices[builder.Indices[t + 1]];
                Vector3 c = builder.Vertices[builder.Indices[t + 2]];
                Vector3 faceNormal = Vector3.Cross(b - a, c - a);
                Vector3 averageNormal = builder.Normals[builder.Indices[t]] + builder.Normals[builder.Indices[t + 1]] + builder.Normals[builder.Indices[t + 2]];
                Assert.Greater(Vector3.Dot(faceNormal, averageNormal), 0f, $"Triangle {t / 3} faces inwards.");
            }
        }

        [Test]
        public void Normals_AreUnitLength()
        {
            simulation = Spawn(5, 10);
            builder = new WormMeshBuilder(5, 10, 5);
            builder.BuildVertices(simulation);

            foreach (Vector3 normal in builder.Normals)
                Assert.AreEqual(1f, normal.magnitude, 1e-3f);
        }

        [Test]
        public void Rings_DoNotTwistAlongBendingBody()
        {
            simulation = Spawn(1, 12);
            for (int k = 0; k < 12; k++)
            {
                float angle = k * 0.35f;
                simulation.Positions[k] = new Vector3(Mathf.Cos(angle), 0.2f * k, Mathf.Sin(angle)) * 0.5f;
            }

            builder = new WormMeshBuilder(1, 12, 5);
            builder.BuildVertices(simulation);

            for (int k = 0; k < 11; k++)
            {
                Vector3 current = builder.Normals[k * 5];
                Vector3 next = builder.Normals[(k + 1) * 5];
                Assert.Greater(Vector3.Dot(current, next), 0.5f, $"Ring {k} twists relative to the next ring.");
            }
        }

        [Test]
        public void DeadWorms_AreRemovedFromIndices()
        {
            simulation = Spawn(4, 8);
            builder = new WormMeshBuilder(4, 8, 5);
            builder.BuildIndices(simulation.Worms);
            int full = builder.IndexCount;

            simulation.Kill(2);
            builder.BuildIndices(simulation.Worms);

            Assert.AreEqual(full / 4 * 3, builder.IndexCount);
            int deadFirst = 2 * builder.VerticesPerWorm;
            for (int i = 0; i < builder.IndexCount; i++)
                Assert.IsFalse(builder.Indices[i] >= deadFirst && builder.Indices[i] < deadFirst + builder.VerticesPerWorm);
        }

        private WormSimulation Spawn(int worms, int points)
        {
            WormSimulation created = new(settings, worms, points);
            created.Spawn(Vector3.zero, 2f, 3);
            return created;
        }
    }
}
