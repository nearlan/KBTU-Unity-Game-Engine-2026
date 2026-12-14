using System;
using System.Collections.Generic;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Jobs;
using RUSH.Enemies.WormSwarm.Runtime.Physics.Sdf;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public sealed class SdfCollisionSolver : IEnvironmentCollider, IDisposable
    {
        private static readonly ProfilerMarker FallbackMarker = new("WormSwarm.SdfFallback");

        private SdfField field;
        private NativeArray<byte> fallbackFlags;
        private NativeArray<int> fallbackIndices;

        public SdfCollisionSolver(IReadOnlyList<WormSdfData> data, EnvironmentCollisionSolver fallback)
        {
            field = SdfField.Create(data);
            Fallback = fallback;
        }

        public EnvironmentCollisionSolver Fallback { get; }
        public int VolumeCount => field.Volumes.Length;

        public JobHandle Schedule(WormSimulation simulation, NativeArray<int> totals, JobHandle dependency)
        {
            EnsureFlags(simulation.PointCount);
            JobHandle handle = new SdfCollisionJob
            {
                Field = field,
                Positions = simulation.Points,
                Previous = simulation.PreviousPoints,
                Radii = simulation.Radii,
                Scale = simulation.PointScale,
                Grounded = simulation.Grounded,
                ContactNormals = simulation.Normals,
                WallNormals = simulation.WallNormals,
                Fallback = fallbackFlags,
                Margin = EnvironmentCollisionSolver.ContactMargin
            }.ScheduleParallel(simulation.PointCount, 128, dependency);

            return new CollectFlaggedJob
            {
                Flags = fallbackFlags,
                Active = simulation.PointActive,
                Indices = fallbackIndices,
                Totals = totals,
                Count = simulation.PointCount
            }.Schedule(handle);
        }

        public int ResolveFallback(WormSimulation simulation, NativeArray<int> totals)
        {
            using (FallbackMarker.Auto())
            {
                int queries = 0;
                int flagged = totals[CounterSlot.Flagged];
                if (Fallback != null)
                {
                    for (int k = 0; k < flagged; k++)
                        queries += Fallback.ResolvePoint(simulation, fallbackIndices[k]);
                }

                simulation.Stats.EnvironmentQueries += queries;
                return queries;
            }
        }

        public void Resolve(WormSimulation simulation, float deltaTime)
        {
            NativeArray<int> totals = new(CounterSlot.Count, Allocator.TempJob);
            try
            {
                Schedule(simulation, totals, default).Complete();
                ResolveFallback(simulation, totals);
                simulation.Stats.SdfPoints += totals[CounterSlot.Clean];
            }
            finally
            {
                totals.Dispose();
            }
        }

        public void Dispose()
        {
            field.Dispose();
            if (fallbackFlags.IsCreated)
                fallbackFlags.Dispose();
            if (fallbackIndices.IsCreated)
                fallbackIndices.Dispose();
        }

        private void EnsureFlags(int count)
        {
            if (fallbackFlags.IsCreated && fallbackFlags.Length >= count)
                return;

            if (fallbackFlags.IsCreated)
                fallbackFlags.Dispose();
            if (fallbackIndices.IsCreated)
                fallbackIndices.Dispose();
            fallbackFlags = new NativeArray<byte>(count, Allocator.Persistent);
            fallbackIndices = new NativeArray<int>(count, Allocator.Persistent);
        }

        [BurstCompile]
        private struct SdfCollisionJob : IJobFor
        {
            private const float Skin = 0.002f;
            private const float SweepThreshold = 0.5f;
            private const float DeepRatio = 0.95f;
            private const int MaxTraceSteps = 24;
            private const int OverlapIterations = 2;

            [ReadOnly] public SdfField Field;
            [ReadOnly] public NativeArray<float3> Previous;
            [ReadOnly] public NativeArray<float> Radii;
            [ReadOnly] public NativeArray<float> Scale;
            public NativeArray<float3> Positions;
            public NativeArray<byte> Grounded;
            public NativeArray<float3> ContactNormals;
            public NativeArray<float3> WallNormals;
            public NativeArray<byte> Fallback;
            public float Margin;

            public void Execute(int i)
            {
                if (Scale[i] <= 0f)
                {
                    Fallback[i] = CollectFlaggedJob.Skipped;
                    return;
                }

                Fallback[i] = 0;

                float3 position = Positions[i];
                int volume = Field.Find(position);
                if (volume < 0)
                {
                    Fallback[i] = 1;
                    return;
                }

                float radius = Radii[i];
                float3 start = Previous[i];
                float3 motion = position - start;
                float distance = math.length(motion);
                if (distance > radius * SweepThreshold && Field.Contains(volume, start))
                    position = Trace(i, volume, start, motion / distance, distance, radius, position);

                for (int iteration = 0; iteration < OverlapIterations; iteration++)
                {
                    float surface = Field.Sample(volume, position, out float3 gradient);
                    if (surface >= radius + Margin)
                        break;

                    float length = math.length(gradient);
                    if (length < 1e-4f || surface <= -Field.MaxDistance(volume) * DeepRatio)
                    {
                        Fallback[i] = 1;
                        break;
                    }

                    float3 normal = gradient / length;
                    if (surface < radius)
                        position += normal * (radius - surface + Skin);
                    SimulationMath.MarkContact(Grounded, ContactNormals, WallNormals, i, normal, ContactKind.Surface);
                }

                Positions[i] = position;
            }

            private float3 Trace(int point, int volume, float3 start, float3 direction, float distance, float radius, float3 end)
            {
                float minimumStep = Field.VoxelSize(volume) * 0.25f;
                float travelled = 0f;

                for (int step = 0; step < MaxTraceSteps && travelled < distance; step++)
                {
                    float3 probe = start + direction * travelled;
                    float clearance = Field.Sample(volume, probe, out float3 gradient) - radius;
                    if (clearance > 0f)
                    {
                        travelled += math.max(clearance, minimumStep);
                        continue;
                    }

                    float length = math.length(gradient);
                    if (length < 1e-4f)
                        return end;

                    float3 normal = gradient / length;
                    float3 remaining = direction * (distance - travelled);
                    float into = math.dot(remaining, normal);
                    if (into < 0f)
                        remaining -= normal * into;

                    SimulationMath.MarkContact(Grounded, ContactNormals, WallNormals, point, normal, ContactKind.Surface);
                    return probe + remaining + normal * Skin;
                }

                return end;
            }
        }
    }
}
