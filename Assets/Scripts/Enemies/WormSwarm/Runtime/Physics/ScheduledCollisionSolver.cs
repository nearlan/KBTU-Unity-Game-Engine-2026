using System;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Jobs;
using Unity.Collections;
using Unity.Jobs;
using Unity.Profiling;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public abstract class ScheduledCollisionSolver : IEnvironmentCollider, IDisposable
    {
        private static readonly ProfilerMarker FallbackMarker = new("WormSwarm.CollisionFallback");

        private NativeArray<int> fallbackIndices;

        protected ScheduledCollisionSolver(EnvironmentCollisionSolver fallback)
        {
            Fallback = fallback;
        }

        public EnvironmentCollisionSolver Fallback { get; }
        protected NativeArray<byte> FallbackFlags { get; private set; }

        public virtual void Prepare(WormSimulation simulation, float deltaTime)
        {
        }

        public JobHandle Schedule(WormSimulation simulation, NativeArray<int> totals, JobHandle dependency)
        {
            EnsureCapacity(simulation.PointCount);
            return new CollectFlaggedJob
            {
                Flags = FallbackFlags,
                Active = simulation.PointActive,
                Indices = fallbackIndices,
                Totals = totals,
                Count = simulation.PointCount
            }.Schedule(ScheduleCollisions(simulation, dependency));
        }

        public void ResolveFallback(WormSimulation simulation, NativeArray<int> totals)
        {
            if (Fallback == null)
                return;

            using (FallbackMarker.Auto())
            {
                int queries = 0;
                int flagged = totals[CounterSlot.Flagged];
                for (int k = 0; k < flagged; k++)
                    queries += Fallback.ResolvePoint(simulation, fallbackIndices[k]);

                simulation.Stats.EnvironmentQueries += queries;
            }
        }

        public void Resolve(WormSimulation simulation, float deltaTime)
        {
            using NativeArray<int> totals = new(CounterSlot.Count, Allocator.TempJob);
            Prepare(simulation, deltaTime);
            Schedule(simulation, totals, default).Complete();
            ResolveFallback(simulation, totals);
            simulation.Stats.SdfPoints += totals[CounterSlot.Clean];
        }

        public virtual void Dispose()
        {
            if (FallbackFlags.IsCreated)
                FallbackFlags.Dispose();
            if (fallbackIndices.IsCreated)
                fallbackIndices.Dispose();
        }

        protected abstract JobHandle ScheduleCollisions(WormSimulation simulation, JobHandle dependency);

        private void EnsureCapacity(int count)
        {
            if (FallbackFlags.IsCreated && FallbackFlags.Length >= count)
                return;

            if (FallbackFlags.IsCreated)
                FallbackFlags.Dispose();
            if (fallbackIndices.IsCreated)
                fallbackIndices.Dispose();
            FallbackFlags = new NativeArray<byte>(count, Allocator.Persistent);
            fallbackIndices = new NativeArray<int>(count, Allocator.Persistent);
        }
    }
}
