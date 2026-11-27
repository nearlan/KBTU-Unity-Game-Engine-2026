using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace RUSH.WormSwarm
{
    public sealed class SdfCollisionSolver : IEnvironmentCollider
    {
        private const float Skin = 0.002f;
        private const float SweepThreshold = 0.5f;
        private const float DeepRatio = 0.95f;
        private const int MaxTraceSteps = 24;
        private const int OverlapIterations = 2;

        private static readonly ProfilerMarker ResolveMarker = new("WormSwarm.SdfCollision");

        private readonly WormSdfData[] volumes;
        private readonly EnvironmentCollisionSolver fallback;

        public SdfCollisionSolver(IReadOnlyList<WormSdfData> data, EnvironmentCollisionSolver fallback)
        {
            volumes = new WormSdfData[data.Count];
            for (int i = 0; i < data.Count; i++)
                volumes[i] = data[i];
            this.fallback = fallback;
        }

        public int VolumeCount => volumes.Length;

        public void Resolve(WormSimulation simulation, float deltaTime)
        {
            using (ResolveMarker.Auto())
            {
                Vector3[] positions = simulation.Positions;
                Vector3[] previous = simulation.Previous;
                float[] radii = simulation.Radii;
                byte[] active = simulation.PointActive;
                float margin = EnvironmentCollisionSolver.ContactMargin;
                int sdfPoints = 0;
                int queries = 0;

                for (int i = 0; i < simulation.PointCount; i++)
                {
                    if (active[i] == 0)
                        continue;

                    Vector3 position = positions[i];
                    WormSdfData sdf = FindVolume(position);
                    if (sdf == null)
                    {
                        if (fallback != null)
                            queries += fallback.ResolvePoint(simulation, i);
                        continue;
                    }

                    sdfPoints++;
                    float radius = radii[i];
                    Vector3 start = previous[i];
                    Vector3 motion = position - start;
                    float distance = motion.magnitude;

                    if (distance > radius * SweepThreshold && sdf.Contains(start))
                        position = Trace(simulation, i, sdf, start, motion / distance, distance, radius, position);

                    bool deep = false;
                    for (int iteration = 0; iteration < OverlapIterations; iteration++)
                    {
                        float surface = sdf.Sample(position, out Vector3 gradient);
                        if (surface >= radius + margin)
                            break;

                        float length = gradient.magnitude;
                        if (length < 1e-4f || surface <= -sdf.MaxDistance * DeepRatio)
                        {
                            deep = true;
                            break;
                        }

                        Vector3 normal = gradient / length;
                        if (surface < radius)
                            position += normal * (radius - surface + Skin);
                        simulation.MarkContact(i, normal);
                    }

                    positions[i] = position;
                    if (deep && fallback != null)
                        queries += fallback.ResolvePoint(simulation, i);
                }

                simulation.Stats.SdfPoints += sdfPoints;
                simulation.Stats.EnvironmentQueries += queries;
            }
        }

        private static Vector3 Trace(WormSimulation simulation, int point, WormSdfData sdf, Vector3 start, Vector3 direction,
            float distance, float radius, Vector3 end)
        {
            float minimumStep = sdf.VoxelSize * 0.25f;
            float travelled = 0f;

            for (int step = 0; step < MaxTraceSteps && travelled < distance; step++)
            {
                Vector3 probe = start + direction * travelled;
                float clearance = sdf.Sample(probe, out Vector3 gradient) - radius;
                if (clearance > 0f)
                {
                    travelled += Mathf.Max(clearance, minimumStep);
                    continue;
                }

                float length = gradient.magnitude;
                if (length < 1e-4f)
                    return end;

                Vector3 normal = gradient / length;
                Vector3 remaining = direction * (distance - travelled);
                float into = Vector3.Dot(remaining, normal);
                if (into < 0f)
                    remaining -= normal * into;

                simulation.MarkContact(point, normal);
                return probe + remaining + normal * Skin;
            }

            return end;
        }

        private WormSdfData FindVolume(Vector3 position)
        {
            for (int v = 0; v < volumes.Length; v++)
            {
                if (volumes[v].Contains(position))
                    return volumes[v];
            }

            return null;
        }
    }
}
