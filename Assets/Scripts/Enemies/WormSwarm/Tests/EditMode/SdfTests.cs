using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using RUSH.Enemies.WormSwarm.Runtime.Physics.Sdf;
using NUnit.Framework;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Tests.EditMode
{
    public class SdfTests
    {
        private static readonly Vector3 Area = new(1000f, 0f, 1000f);

        private GameObject box;
        private WormSdfData data;

        [SetUp]
        public void SetUp()
        {
            box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.position = Area;
            box.transform.localScale = new Vector3(2f, 1f, 2f);
            Physics.SyncTransforms();

            data = SdfBaker.Bake(new SdfBaker.BakeSettings
            {
                Bounds = new Bounds(Area, new Vector3(6f, 4f, 6f)),
                VoxelSize = 0.1f,
                ChunkSize = 8,
                MaxDistance = 0.5f,
                Mask = ~0,
                StaticOnly = false
            });
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(box);
            Object.DestroyImmediate(data);
        }

        [Test]
        public void Sample_AboveBoxMatchesDistanceToTopFace()
        {
            float distance = data.Sample(Area + new Vector3(0.13f, 0.5f + 0.23f, -0.21f), out Vector3 gradient);

            Assert.AreEqual(0.23f, distance, 0.01f);
            Assert.Greater(gradient.normalized.y, 0.98f);
        }

        [Test]
        public void Sample_InsideBoxIsNegative()
        {
            float distance = data.Sample(Area + new Vector3(0.3f, 0.3f, 0.2f));
            Assert.AreEqual(-0.2f, distance, 0.02f);
        }

        [Test]
        public void Sample_NearSideFacePointsOutwards()
        {
            data.Sample(Area + new Vector3(1.2f, 0f, 0.1f), out Vector3 gradient);
            Assert.Greater(gradient.normalized.x, 0.95f);
        }

        [Test]
        public void Sample_FarFromGeometryIsClampedAndOutsideIsSafe()
        {
            Assert.AreEqual(data.MaxDistance, data.Sample(Area + new Vector3(2.8f, 1.8f, 2.8f)), 1e-4f);
            Assert.IsFalse(data.Contains(Area + new Vector3(50f, 0f, 0f)));
            Assert.AreEqual(data.MaxDistance, data.Sample(Area + new Vector3(50f, 0f, 0f)), 1e-4f,
                "Positions outside the volume must not fail.");
        }

        [Test]
        public void Bake_SkipsChunksFarFromGeometry()
        {
            Assert.Less(data.StoredChunks, data.TotalChunks);
            Assert.Greater(data.StoredChunks, 0);
        }

        [Test]
        public void EncodedVoxels_RoundTripWithinQuantizationError()
        {
            byte[] bytes = data.EncodeVoxels();
            TextAsset file = new(bytes);
            WormSdfData copy = Object.Instantiate(data);
            try
            {
                copy.SetVoxelFile(file);
                copy.Invalidate();
                Assert.IsTrue(copy.EnsureLoaded());

                Vector3 point = Area + new Vector3(0.4f, 0.71f, 0.33f);
                Assert.AreEqual(data.Sample(point), copy.Sample(point), data.MaxDistance / 127f);
            }
            finally
            {
                Object.DestroyImmediate(copy);
                Object.DestroyImmediate(file);
            }
        }

        [Test]
        public void Solver_PushesPointOutOfTheBox()
        {
            WormSwarmSettings settings = ScriptableObject.CreateInstance<WormSwarmSettings>();
            try
            {
                using WormSimulation simulation = new(settings, 1, 4);
                simulation.Spawn(Area, 0f, 1);
                Vector3 inside = Area + new Vector3(0f, 0.45f, 0f);
                for (int i = 0; i < simulation.PointCount; i++)
                {
                    simulation.Positions[i] = inside + Vector3.right * (0.1f * i);
                    simulation.Previous[i] = simulation.Positions[i];
                }

                using SdfCollisionSolver solver = new(new[] { data }, null);
                solver.Resolve(simulation, settings.fixedTimestep);

                for (int i = 0; i < simulation.PointCount; i++)
                {
                    Assert.GreaterOrEqual(simulation.Positions[i].y, Area.y + 0.5f + simulation.Radii[i] - 0.01f);
                    Assert.AreEqual(1, simulation.Grounded[i]);
                }
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
