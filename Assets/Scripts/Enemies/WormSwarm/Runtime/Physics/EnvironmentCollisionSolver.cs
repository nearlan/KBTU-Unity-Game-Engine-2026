using System;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using Unity.Collections;
using Unity.Profiling;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public sealed class EnvironmentCollisionSolver : IEnvironmentCollider, IDisposable
    {
        private const int MaxOverlaps = 8;
        private const float Skin = 0.002f;
        public const float ContactMargin = 0.01f;
        private const float SweepThreshold = 0.5f;
        private const float SweepRadiusScale = 0.95f;
        private const int IgnoreRaycastLayer = 2;

        private static readonly Vector3 ProbeParking = new(0f, -10000f, 0f);
        private static readonly ProfilerMarker SweepMarker = new("WormSwarm.EnvironmentSweep");
        private static readonly ProfilerMarker OverlapMarker = new("WormSwarm.EnvironmentOverlap");

        private readonly Collider[] overlaps = new Collider[MaxOverlaps];
        private readonly GameObject probeObject;
        private readonly SphereCollider probe;
        private readonly LayerMask mask;

        public EnvironmentCollisionSolver(LayerMask mask, Transform ignoredRoot, Transform owner = null)
        {
            this.mask = mask & ~(1 << IgnoreRaycastLayer);
            IgnoredRoot = ignoredRoot;

            probeObject = new GameObject("WormSwarmCollisionProbe")
            {
                hideFlags = owner != null ? HideFlags.HideInHierarchy | HideFlags.DontSave : HideFlags.HideAndDontSave,
                layer = IgnoreRaycastLayer
            };
            if (owner != null)
                probeObject.transform.SetParent(owner, false);
            probeObject.transform.position = ProbeParking;
            probe = probeObject.AddComponent<SphereCollider>();
            probe.isTrigger = true;
        }

        public Transform IgnoredRoot { get; set; }

        public bool Enabled => mask != 0;

        public void Resolve(WormSimulation simulation, float deltaTime)
        {
            if (!Enabled)
                return;

            NativeArray<float> scale = simulation.PointScale;
            int queries = 0;

            for (int i = 0; i < simulation.PointCount; i++)
            {
                if (scale[i] > 0f)
                    queries += ResolvePoint(simulation, i);
            }

            simulation.Stats.EnvironmentQueries += queries;
        }

        public int ResolvePoint(WormSimulation simulation, int i)
        {
            NativeArray<Vector3> positions = simulation.Positions;
            Vector3 position = positions[i];
            int queries = 1;

            using (SweepMarker.Auto())
            {
                if (Sweep(simulation, i, ref position))
                    queries++;
            }

            using (OverlapMarker.Auto())
                PushOut(simulation, i, ref position);

            positions[i] = position;
            return queries;
        }

        private bool Sweep(WormSimulation simulation, int i, ref Vector3 position)
        {
            float radius = simulation.Radii[i];
            Vector3 start = simulation.Previous[i];
            Vector3 motion = position - start;
            float distance = motion.magnitude;
            if (distance <= radius * SweepThreshold)
                return false;

            Vector3 direction = motion / distance;
            bool hasHit = UnityEngine.Physics.SphereCast(start, radius * SweepRadiusScale, direction, out RaycastHit hit, distance,
                mask, QueryTriggerInteraction.Ignore);
            if (!hasHit || hit.distance <= 0f || IsIgnored(hit.collider))
                return true;

            Vector3 remaining = direction * (distance - hit.distance);
            float into = Vector3.Dot(remaining, hit.normal);
            if (into < 0f)
                remaining -= hit.normal * into;

            position = start + direction * hit.distance + remaining + hit.normal * Skin;
            simulation.MarkContact(i, hit.normal);
            return true;
        }

        private void PushOut(WormSimulation simulation, int i, ref Vector3 position)
        {
            float radius = simulation.Radii[i];
            int count = UnityEngine.Physics.OverlapSphereNonAlloc(position, radius + ContactMargin, overlaps, mask,
                QueryTriggerInteraction.Ignore);
            for (int c = 0; c < count; c++)
            {
                Collider other = overlaps[c];
                if (IsIgnored(other))
                    continue;

                if (other is TerrainCollider terrainCollider)
                {
                    ResolveTerrain(simulation, i, terrainCollider, ref position, radius);
                    continue;
                }

                probe.radius = radius + ContactMargin;
                Transform otherTransform = other.transform;
                if (!UnityEngine.Physics.ComputePenetration(probe, position, Quaternion.identity, other,
                        otherTransform.position, otherTransform.rotation, out Vector3 push, out float depth))
                    continue;

                float penetration = depth - ContactMargin;
                if (penetration > 0f)
                    position += push * (penetration + Skin);
                simulation.MarkContact(i, push);
            }
        }

        public int Collect(Vector3 min, Vector3 max, ref Collider[] results)
        {
            if (!Enabled)
                return 0;

            Vector3 center = (min + max) * 0.5f;
            Vector3 halfExtents = (max - min) * 0.5f;
            int found;
            while ((found = UnityEngine.Physics.OverlapBoxNonAlloc(center, halfExtents, results, Quaternion.identity, mask,
                QueryTriggerInteraction.Ignore)) == results.Length)
                results = new Collider[results.Length * 2];

            int count = 0;
            for (int i = 0; i < found; i++)
            {
                if (!IsIgnored(results[i]))
                    results[count++] = results[i];
            }

            return count;
        }

        public void Dispose()
        {
            if (probeObject == null)
                return;

            if (Application.isPlaying)
                Object.Destroy(probeObject);
            else
                Object.DestroyImmediate(probeObject);
        }

        private bool IsIgnored(Collider other)
        {
            return IgnoredRoot != null && other.transform.IsChildOf(IgnoredRoot);
        }

        private static void ResolveTerrain(WormSimulation simulation, int point, TerrainCollider terrainCollider,
            ref Vector3 position, float radius)
        {
            Terrain terrain = terrainCollider.GetComponent<Terrain>();
            if (terrain == null || terrain.terrainData == null)
                return;

            Vector3 origin = terrain.transform.position;
            float height = origin.y + terrain.SampleHeight(position);
            if (position.y - radius >= height + ContactMargin)
                return;

            TerrainData data = terrain.terrainData;
            Vector3 local = position - origin;
            Vector3 normal = data.GetInterpolatedNormal(local.x / data.size.x, local.z / data.size.z);
            position.y = Mathf.Max(position.y, height + radius);
            simulation.MarkContact(point, normal);
        }
    }
}
