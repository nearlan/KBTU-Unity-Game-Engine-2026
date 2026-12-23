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
            float voxel = Mathf.Max(0.02f, settings.VoxelSize);
            int chunkSize = Mathf.Clamp(settings.ChunkSize, 2, 32);
            float chunkWorld = voxel * chunkSize;
            Vector3 origin = settings.Bounds.min;
            Vector3Int counts = new(
                Mathf.Max(1, Mathf.CeilToInt(settings.Bounds.size.x / chunkWorld)),
                Mathf.Max(1, Mathf.CeilToInt(settings.Bounds.size.y / chunkWorld)),
                Mathf.Max(1, Mathf.CeilToInt(settings.Bounds.size.z / chunkWorld)));

            int chunkVolume = chunkSize * chunkSize * chunkSize;
            int[] offsets = new int[counts.x * counts.y * counts.z];
            List<float> values = new();
            float[] chunkValues = new float[chunkVolume];
            Collider[] overlaps = new Collider[MaxChunkColliders];
            List<Collider> colliders = new(MaxChunkColliders);
            float startTime = Time.realtimeSinceStartup;

            UnityEngine.Physics.SyncTransforms();
            GameObject probeObject = new("WormSdfBakeProbe") { hideFlags = HideFlags.HideAndDontSave, layer = IgnoreRaycastLayer };
            probeObject.transform.position = new Vector3(0f, -20000f, 0f);
            SphereCollider probe = probeObject.AddComponent<SphereCollider>();
            probe.isTrigger = true;

            try
            {
                int index = 0;
                for (int cz = 0; cz < counts.z; cz++)
                {
                    for (int cy = 0; cy < counts.y; cy++)
                    {
                        for (int cx = 0; cx < counts.x; cx++, index++)
                        {
                            if (progress != null && index % 32 == 0 && progress((float)index / offsets.Length))
                                throw new OperationCanceledException("SDF bake cancelled");

                            Vector3 chunkMin = origin + new Vector3(cx, cy, cz) * chunkWorld;
                            Vector3 center = chunkMin + Vector3.one * (chunkWorld * 0.5f);
                            Vector3 halfExtents = Vector3.one * (chunkWorld * 0.5f + settings.MaxDistance + voxel);
                            CollectColliders(center, halfExtents, settings, overlaps, colliders);

                            if (colliders.Count == 0)
                            {
                                offsets[index] = WormSdfData.FarChunk;
                                continue;
                            }

                            bool allFar = true;
                            bool allSolid = true;
                            for (int lz = 0; lz < chunkSize; lz++)
                            {
                                for (int ly = 0; ly < chunkSize; ly++)
                                {
                                    for (int lx = 0; lx < chunkSize; lx++)
                                    {
                                        Vector3 point = chunkMin + new Vector3(lx + 0.5f, ly + 0.5f, lz + 0.5f) * voxel;
                                        float distance = SignedDistance(point, colliders, probe, settings.MaxDistance);
                                        chunkValues[(lz * chunkSize + ly) * chunkSize + lx] = distance;
                                        allFar &= distance >= settings.MaxDistance;
                                        allSolid &= distance <= -settings.MaxDistance;
                                    }
                                }
                            }

                            if (allFar)
                            {
                                offsets[index] = WormSdfData.FarChunk;
                            }
                            else if (allSolid)
                            {
                                offsets[index] = WormSdfData.SolidChunk;
                            }
                            else
                            {
                                offsets[index] = values.Count;
                                values.AddRange(chunkValues);
                            }
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(probeObject);
            }

            WormSdfData data = ScriptableObject.CreateInstance<WormSdfData>();
            data.Initialize(origin, voxel, chunkSize, counts, settings.MaxDistance, offsets, values.ToArray(),
                Time.realtimeSinceStartup - startTime);
            return data;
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

        private static void CollectColliders(Vector3 center, Vector3 halfExtents, BakeSettings settings, Collider[] buffer,
            List<Collider> result)
        {
            result.Clear();
            int count = UnityEngine.Physics.OverlapBoxNonAlloc(center, halfExtents, buffer, Quaternion.identity,
                settings.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (IsBakeable(buffer[i], settings.StaticOnly))
                    result.Add(buffer[i]);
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
    }
}
