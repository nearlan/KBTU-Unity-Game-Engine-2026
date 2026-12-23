using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics.Sdf
{
    public static class SdfBaker
    {
        private const int MaxChunkColliders = 64;
        private const float ProbeRadius = 0.001f;
        private const float InsideEpsilon = 1e-8f;
        private const int SearchIterations = 10;
        private const int IgnoreRaycastLayer = 2;

        public struct BakeSettings
        {
            public Bounds Bounds;
            public float VoxelSize;
            public int ChunkSize;
            public float MaxDistance;
            public LayerMask Mask;
            public bool StaticOnly;
        }

        public static WormSdfData Bake(BakeSettings settings, Func<float, bool> progress = null)
        {
            settings.VoxelSize = Mathf.Max(0.02f, settings.VoxelSize);
            settings.ChunkSize = Mathf.Clamp(settings.ChunkSize, 2, 32);
            float chunkWorld = settings.VoxelSize * settings.ChunkSize;
            Vector3 origin = settings.Bounds.min;
            Vector3Int counts = Vector3Int.Max(Vector3Int.one, Vector3Int.CeilToInt(settings.Bounds.size / chunkWorld));
            int[] offsets = new int[counts.x * counts.y * counts.z];
            List<float> values = new();
            float startTime = Time.realtimeSinceStartup;

            UnityEngine.Physics.SyncTransforms();
            SphereCollider probe = CreateProbe();
            ChunkBaker baker = new(settings, probe);
            try
            {
                for (int index = 0; index < offsets.Length; index++)
                {
                    if (progress != null && index % 32 == 0 && progress((float)index / offsets.Length))
                        throw new OperationCanceledException("SDF bake cancelled");

                    Vector3 chunk = new(index % counts.x, index / counts.x % counts.y, index / (counts.x * counts.y));
                    offsets[index] = baker.Bake(origin + chunk * chunkWorld, values);
                }
            }
            finally
            {
                Object.DestroyImmediate(probe.gameObject);
            }

            WormSdfData data = ScriptableObject.CreateInstance<WormSdfData>();
            data.Initialize(origin, settings.VoxelSize, settings.ChunkSize, counts, settings.MaxDistance, offsets,
                values.ToArray(), Time.realtimeSinceStartup - startTime);
            return data;
        }

        public static SphereCollider CreateProbe()
        {
            GameObject probeObject = new("WormSdfProbe") { hideFlags = HideFlags.HideAndDontSave, layer = IgnoreRaycastLayer };
            probeObject.transform.position = new Vector3(0f, -20000f, 0f);
            SphereCollider probe = probeObject.AddComponent<SphereCollider>();
            probe.isTrigger = true;
            return probe;
        }

        public static float SignedDistance(Vector3 point, IReadOnlyList<Collider> colliders, SphereCollider probe, float maxDistance)
        {
            float best = maxDistance;
            for (int i = 0; i < colliders.Count; i++)
            {
                float distance = ColliderDistance(colliders[i], point, probe, maxDistance);
                if (distance < best)
                    best = distance;
            }

            return Mathf.Clamp(best, -maxDistance, maxDistance);
        }

        public static bool IsBakeable(Collider collider, bool staticOnly)
        {
            if (collider == null || !collider.enabled || collider.isTrigger || collider is CharacterController)
                return false;

            if (collider.attachedRigidbody != null && !collider.attachedRigidbody.isKinematic)
                return false;

            return !staticOnly || collider.gameObject.isStatic;
        }

        public static void CollectBakeable(Collider[] source, int count, bool staticOnly, List<Collider> result)
        {
            result.Clear();
            for (int i = 0; i < count; i++)
            {
                if (IsBakeable(source[i], staticOnly))
                    result.Add(source[i]);
            }
        }

        private static float ColliderDistance(Collider collider, Vector3 point, SphereCollider probe, float maxDistance)
        {
            switch (collider)
            {
                case TerrainCollider terrainCollider:
                    return TerrainDistance(terrainCollider, point);

                case BoxCollider:
                case SphereCollider:
                case CapsuleCollider:
                case MeshCollider { convex: true }:
                    Vector3 closest = collider.ClosestPoint(point);
                    float distance = (closest - point).magnitude;
                    return distance > 1e-4f ? distance : -InsideDepth(collider, point, probe);

                default:
                    return SearchDistance(collider, point, probe, maxDistance);
            }
        }

        private static float InsideDepth(Collider collider, Vector3 point, SphereCollider probe)
        {
            probe.radius = ProbeRadius;
            Transform target = collider.transform;
            if (!UnityEngine.Physics.ComputePenetration(probe, point, Quaternion.identity, collider, target.position,
                    target.rotation, out _, out float depth))
                return 0f;

            return Mathf.Max(0f, depth - ProbeRadius);
        }

        private static float SearchDistance(Collider collider, Vector3 point, SphereCollider probe, float maxDistance)
        {
            if (!Overlaps(collider, point, probe, maxDistance))
                return maxDistance;

            float low = 0f;
            float high = maxDistance;
            for (int i = 0; i < SearchIterations; i++)
            {
                float middle = (low + high) * 0.5f;
                if (Overlaps(collider, point, probe, middle))
                    high = middle;
                else
                    low = middle;
            }

            return high;
        }

        private static bool Overlaps(Collider collider, Vector3 point, SphereCollider probe, float radius)
        {
            probe.radius = Mathf.Max(ProbeRadius, radius);
            Transform target = collider.transform;
            return UnityEngine.Physics.ComputePenetration(probe, point, Quaternion.identity, collider, target.position,
                target.rotation, out _, out float depth)
                   && depth > InsideEpsilon;
        }

        private static float TerrainDistance(TerrainCollider terrainCollider, Vector3 point)
        {
            Terrain terrain = terrainCollider.GetComponent<Terrain>();
            if (terrain == null || terrain.terrainData == null)
                return float.MaxValue;

            TerrainData data = terrain.terrainData;
            Vector3 local = point - terrain.transform.position;
            if (local.x < 0f || local.z < 0f || local.x > data.size.x || local.z > data.size.z)
                return float.MaxValue;

            float height = terrain.transform.position.y + terrain.SampleHeight(point);
            Vector3 normal = data.GetInterpolatedNormal(local.x / data.size.x, local.z / data.size.z);
            return (point.y - height) * Mathf.Max(0.1f, normal.y);
        }

        private sealed class ChunkBaker
        {
            private readonly BakeSettings settings;
            private readonly SphereCollider probe;
            private readonly float[] voxels;
            private readonly Collider[] overlaps = new Collider[MaxChunkColliders];
            private readonly List<Collider> colliders = new(MaxChunkColliders);

            public ChunkBaker(BakeSettings settings, SphereCollider probe)
            {
                this.settings = settings;
                this.probe = probe;
                voxels = new float[settings.ChunkSize * settings.ChunkSize * settings.ChunkSize];
            }

            public int Bake(Vector3 chunkMin, List<float> values)
            {
                float halfChunk = settings.VoxelSize * settings.ChunkSize * 0.5f;
                Vector3 halfExtents = Vector3.one * (halfChunk + settings.MaxDistance + settings.VoxelSize);
                int count = UnityEngine.Physics.OverlapBoxNonAlloc(chunkMin + Vector3.one * halfChunk, halfExtents, overlaps,
                    Quaternion.identity, settings.Mask, QueryTriggerInteraction.Ignore);
                CollectBakeable(overlaps, count, settings.StaticOnly, colliders);
                if (colliders.Count == 0)
                    return WormSdfData.FarChunk;

                bool allFar = true;
                bool allSolid = true;
                for (int i = 0; i < voxels.Length; i++)
                {
                    float distance = SignedDistance(VoxelCenter(chunkMin, i), colliders, probe, settings.MaxDistance);
                    voxels[i] = distance;
                    allFar &= distance >= settings.MaxDistance;
                    allSolid &= distance <= -settings.MaxDistance;
                }

                if (allFar)
                    return WormSdfData.FarChunk;

                if (allSolid)
                    return WormSdfData.SolidChunk;

                int offset = values.Count;
                values.AddRange(voxels);
                return offset;
            }

            private Vector3 VoxelCenter(Vector3 chunkMin, int index)
            {
                int size = settings.ChunkSize;
                Vector3 voxel = new(index % size + 0.5f, index / size % size + 0.5f, index / (size * size) + 0.5f);
                return chunkMin + voxel * settings.VoxelSize;
            }
        }
    }
}
