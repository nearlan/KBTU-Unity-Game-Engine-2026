using System.Collections.Generic;
using NUnit.Framework;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class ColliderCollisionTests
    {
        private const float Tolerance = 0.006f;
        private static readonly Vector3 Origin = new(500f, 200f, 500f);

        private readonly List<Object> created = new();
        private WormSwarmSettings settings;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            created.Add(settings);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object item in created)
                Object.DestroyImmediate(item);
            created.Clear();
        }

        [TestCase(PrimitiveType.Cube)]
        [TestCase(PrimitiveType.Sphere)]
        [TestCase(PrimitiveType.Capsule)]
        public void Primitive_MatchesPhysicsQueries(PrimitiveType type)
        {
            GameObject body = GameObject.CreatePrimitive(type);
            created.Add(body);
            body.transform.SetPositionAndRotation(Origin, Quaternion.Euler(20f, 35f, 10f));
            body.transform.localScale = new Vector3(1.4f, 0.8f, 1.1f);

            CompareWithPhysics(0);
        }

        [Test]
        public void Mesh_FallsBackToPhysicsQueries()
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            created.Add(body);
            Mesh mesh = body.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(body.GetComponent<Collider>());
            MeshCollider collider = body.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = true;
            body.transform.position = Origin;

            CompareWithPhysics(1);
        }

        [Test]
        public void Terrain_MatchesTerrainSampling()
        {
            const int resolution = 33;
            TerrainData data = new() { heightmapResolution = resolution, size = new Vector3(32f, 6f, 32f) };
            created.Add(data);
            float[,] heights = new float[resolution, resolution];
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                    heights[z, x] = Mathf.PerlinNoise(x * 0.17f, z * 0.13f);
            }

            data.SetHeights(0, 0, heights);
            GameObject body = Terrain.CreateTerrainGameObject(data);
            created.Add(body);
            body.transform.position = Origin;
            Terrain terrain = body.GetComponent<Terrain>();

            using TerrainField field = TerrainField.Create(body.GetComponent<TerrainCollider>());
            System.Random random = new(7);
            float angles = 0f;
            for (int n = 0; n < 500; n++)
            {
                Vector3 point = Origin + new Vector3((float)random.NextDouble() * 32f, 0f, (float)random.NextDouble() * 32f);
                Assert.IsTrue(field.Contains(point));
                Assert.AreEqual(Origin.y + terrain.SampleHeight(point), field.Height(point), 0.003f);
                Vector3 local = point - Origin;
                Vector3 expected = data.GetInterpolatedNormal(local.x / 32f, local.z / 32f);
                angles += Vector3.Angle(expected, field.Normal(point));
            }

            Assert.Less(angles / 500f, 3f);
        }

        private void CompareWithPhysics(int minimumQueries)
        {
            Physics.SyncTransforms();
            using EnvironmentCollisionSolver physics = new(~0, null);
            using ColliderCollisionSolver jobs = new(physics);
            using WormSimulation expected = Scatter();
            using WormSimulation actual = Scatter();

            physics.Resolve(expected, settings.fixedTimestep);
            jobs.Resolve(actual, settings.fixedTimestep);

            int contacts = 0;
            for (int i = 0; i < expected.PointCount; i++)
            {
                Assert.AreEqual(expected.Grounded[i], actual.Grounded[i], $"Contact of point {i}.");
                Assert.Less(Vector3.Distance(expected.Positions[i], actual.Positions[i]), Tolerance, $"Position of point {i}.");
                contacts += expected.Grounded[i];
            }

            Assert.Greater(contacts, 20);
            if (minimumQueries == 0)
                Assert.AreEqual(0, actual.Stats.EnvironmentQueries);
            else
                Assert.GreaterOrEqual(actual.Stats.EnvironmentQueries, minimumQueries);
        }

        private WormSimulation Scatter()
        {
            WormSimulation simulation = new(settings, 200, 8);
            simulation.Spawn(Origin, 0f, 3);
            System.Random random = new(19);
            for (int i = 0; i < simulation.PointCount; i++)
            {
                Vector3 offset = new((float)random.NextDouble() - 0.5f, (float)random.NextDouble() - 0.5f,
                    (float)random.NextDouble() - 0.5f);
                simulation.Positions[i] = Origin + offset * 3f;
                simulation.Previous[i] = simulation.Positions[i];
            }

            return simulation;
        }
    }
}
