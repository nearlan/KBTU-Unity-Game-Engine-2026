using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Jobs;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public sealed class ColliderCollisionSolver : ScheduledCollisionSolver
    {
        private const int WormBatch = 8;
        private const int InitialShapes = 64;

        private static readonly ProfilerMarker GatherMarker = new("WormSwarm.GatherColliders");

        private Collider[] colliders = new Collider[InitialShapes];
        private NativeArray<ColliderShape> shapes = new(InitialShapes, Allocator.Persistent);
        private NativeArray<float3> bounds = new(2, Allocator.Persistent);
        private TerrainField terrain = TerrainField.Create(null);
        private TerrainCollider terrainCollider;
        private int shapeCount;

        public ColliderCollisionSolver(EnvironmentCollisionSolver fallback) : base(fallback)
        {
            TerrainCallbacks.heightmapChanged += HandleHeightmapChanged;
        }

        public override void Prepare(WormSimulation simulation, float deltaTime)
        {
            using (GatherMarker.Auto())
            {
                new ReachJob
                {
                    Positions = simulation.Points,
                    Scale = simulation.PointScale,
                    Bounds = bounds,
                    Margin = simulation.Settings.MaxPointRadius + EnvironmentCollisionSolver.ContactMargin,
                    StepReach = simulation.Settings.maxPointSpeed * deltaTime
                }.Run();

                shapeCount = 0;
                if (bounds[0].x > bounds[1].x)
                    return;

                int found = Fallback.Collect(bounds[0], bounds[1], ref colliders);
                if (shapes.Length < found)
                {
                    shapes.Dispose();
                    shapes = new NativeArray<ColliderShape>(colliders.Length, Allocator.Persistent);
                }

                for (int c = 0; c < found; c++)
                {
                    if (!UseTerrain(colliders[c]))
                        shapes[shapeCount++] = ColliderShape.From(colliders[c]);
                }
            }
        }

        public override void Dispose()
        {
            TerrainCallbacks.heightmapChanged -= HandleHeightmapChanged;
            shapes.Dispose();
            bounds.Dispose();
            terrain.Dispose();
            base.Dispose();
        }

        protected override JobHandle ScheduleCollisions(WormSimulation simulation, JobHandle dependency)
        {
            return new CollisionJob
            {
                Shapes = shapes,
                ShapeCount = shapeCount,
                Terrain = terrain,
                PointsPerWorm = simulation.PointsPerWorm,
                Positions = simulation.Points,
                Previous = simulation.PreviousPoints,
                Radii = simulation.Radii,
                Scale = simulation.PointScale,
                Grounded = simulation.Grounded,
                ContactNormals = simulation.Normals,
                WallNormals = simulation.WallNormals,
                Fallback = FallbackFlags
            }.ScheduleParallel(simulation.WormCount, WormBatch, dependency);
        }

        private bool UseTerrain(Collider candidate)
        {
            if (candidate is not TerrainCollider found)
                return false;

            if (terrainCollider == null)
            {
                terrain.Dispose();
                terrain = TerrainField.Create(found);
                terrainCollider = found;
            }

            return terrainCollider == found;
        }

        private void HandleHeightmapChanged(Terrain changed, RectInt region, bool synched)
        {
            if (terrainCollider != null && changed.terrainData == terrainCollider.terrainData)
                terrainCollider = null;
        }

        [BurstCompile]
        private struct ReachJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<float> Scale;
            [WriteOnly] public NativeArray<float3> Bounds;
            public float Margin;
            public float StepReach;

            public void Execute()
            {
                float3 min = new(float.MaxValue);
                float3 max = new(float.MinValue);
                float scale = 0f;
                for (int i = 0; i < Positions.Length; i++)
                {
                    if (Scale[i] <= 0f)
                        continue;

                    min = math.min(min, Positions[i]);
                    max = math.max(max, Positions[i]);
                    scale = math.max(scale, Scale[i]);
                }

                float reach = Margin + StepReach * scale;
                Bounds[0] = min - reach;
                Bounds[1] = max + reach;
            }
        }

        [BurstCompile(DisableSafetyChecks = true)]
        private struct CollisionJob : IJobFor
        {
            private const float Skin = 0.002f;
            private const float SweepThreshold = 0.5f;
            private const float SweepRadiusScale = 0.95f;
            private const float MinimumStepScale = 0.25f;
            private const int MaxTraceSteps = 24;

            [ReadOnly] public NativeArray<ColliderShape> Shapes;
            [ReadOnly] public TerrainField Terrain;
            [ReadOnly] public NativeArray<float3> Previous;
            [ReadOnly] public NativeArray<float> Radii;
            [ReadOnly] public NativeArray<float> Scale;
            [NativeDisableParallelForRestriction] public NativeArray<float3> Positions;
            [NativeDisableParallelForRestriction] public NativeArray<byte> Grounded;
            [NativeDisableParallelForRestriction] public NativeArray<float3> ContactNormals;
            [NativeDisableParallelForRestriction] public NativeArray<float3> WallNormals;
            [NativeDisableParallelForRestriction] public NativeArray<byte> Fallback;
            public int ShapeCount;
            public int PointsPerWorm;

            public void Execute(int w)
            {
                int first = w * PointsPerWorm;
                int end = first + PointsPerWorm;
                if (Scale[first] <= 0f)
                {
                    for (int i = first; i < end; i++)
                        Fallback[i] = CollectFlaggedJob.Skipped;
                    return;
                }

                bool complete = FindShapes(first, end, out FixedList512Bytes<int> nearby);
                for (int i = first; i < end; i++)
                {
                    bool resolved = complete && Resolve(i, nearby);
                    Fallback[i] = resolved ? (byte)0 : (byte)1;
                }
            }

            private bool FindShapes(int first, int end, out FixedList512Bytes<int> nearby)
            {
                nearby = default;
                float3 min = new(float.MaxValue);
                float3 max = new(float.MinValue);
                for (int i = first; i < end; i++)
                {
                    Reach(i, out float3 pointMin, out float3 pointMax);
                    min = math.min(min, pointMin);
                    max = math.max(max, pointMax);
                }

                for (int s = 0; s < ShapeCount; s++)
                {
                    if (!Shapes[s].Overlaps(min, max))
                        continue;

                    if (nearby.Length == nearby.Capacity)
                        return false;

                    nearby.Add(s);
                }

                return true;
            }

            private void Reach(int i, out float3 min, out float3 max)
            {
                float reach = Radii[i] + EnvironmentCollisionSolver.ContactMargin;
                min = math.min(Positions[i], Previous[i]) - reach;
                max = math.max(Positions[i], Previous[i]) + reach;
            }

            private bool Resolve(int i, in FixedList512Bytes<int> nearby)
            {
                Reach(i, out float3 min, out float3 max);
                for (int n = 0; n < nearby.Length; n++)
                {
                    ColliderShape shape = Shapes[nearby[n]];
                    if (shape.IsComplex && shape.Overlaps(min, max))
                        return false;
                }

                float radius = Radii[i];
                float3 position = nearby.Length > 0 ? Trace(i, radius, nearby) : Positions[i];
                for (int n = 0; n < nearby.Length; n++)
                {
                    ColliderShape shape = Shapes[nearby[n]];
                    if (shape.IsComplex)
                        continue;

                    float distance = shape.Distance(position, out float3 normal);
                    if (distance >= radius + EnvironmentCollisionSolver.ContactMargin)
                        continue;

                    if (distance < radius)
                        position += normal * (radius - distance + Skin);
                    MarkContact(i, normal);
                }

                if (Terrain.Contains(position))
                {
                    float floor = Terrain.Height(position) + radius;
                    if (position.y < floor + EnvironmentCollisionSolver.ContactMargin)
                    {
                        position.y = math.max(position.y, floor);
                        MarkContact(i, Terrain.Normal(position));
                    }
                }

                Positions[i] = position;
                return true;
            }

            private float3 Trace(int i, float radius, in FixedList512Bytes<int> nearby)
            {
                float3 end = Positions[i];
                float3 start = Previous[i];
                float3 motion = end - start;
                float distance = math.length(motion);
                if (distance <= radius * SweepThreshold)
                    return end;

                float3 direction = motion / distance;
                float sweepRadius = radius * SweepRadiusScale;
                float travelled = 0f;
                for (int step = 0; step < MaxTraceSteps && travelled < distance; step++)
                {
                    float3 probe = start + direction * travelled;
                    float clearance = Nearest(probe, nearby, out float3 normal) - sweepRadius;
                    float into = math.dot(direction, normal);
                    if (clearance > 0f || into >= 0f)
                    {
                        travelled += math.max(clearance, radius * MinimumStepScale);
                        continue;
                    }

                    if (step == 0)
                        return end;

                    MarkContact(i, normal);
                    return probe + (direction - normal * into) * (distance - travelled) + normal * Skin;
                }

                return end;
            }

            private float Nearest(float3 point, in FixedList512Bytes<int> nearby, out float3 normal)
            {
                float nearest = float.MaxValue;
                normal = new float3(0f, 1f, 0f);
                for (int n = 0; n < nearby.Length; n++)
                {
                    ColliderShape shape = Shapes[nearby[n]];
                    if (shape.IsComplex)
                        continue;

                    float distance = shape.Distance(point, out float3 candidate);
                    if (distance >= nearest)
                        continue;

                    nearest = distance;
                    normal = candidate;
                }

                return nearest;
            }

            private void MarkContact(int i, float3 normal)
            {
                SimulationMath.MarkContact(Grounded, ContactNormals, WallNormals, i, normal, ContactKind.Surface);
            }
        }
    }
}
