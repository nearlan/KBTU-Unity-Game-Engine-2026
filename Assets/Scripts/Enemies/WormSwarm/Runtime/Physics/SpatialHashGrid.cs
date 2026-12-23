using System;
using RUSH.Enemies.WormSwarm.Runtime.Jobs;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public sealed class SpatialHashGrid : IDisposable
    {
        public const int NeighborsPerPoint = 32;
        public const int ExcludedNeighbors = 2;

        private NativeArray<int> bucketStart;
        private NativeArray<int> cursor;
        private NativeArray<int> entries;
        private NativeArray<int> pointBucket;
        private NativeArray<int3> pointCell;
        private NativeArray<float4> sortedPoints;
        private NativeArray<int3> sortedCells;
        private NativeArray<int> sortedWorms;
        private NativeArray<int> neighbors;
        private NativeArray<int> neighborCounts;
        private NativeArray<int> checks;
        private NativeArray<int> overflow;

        public SpatialHashGrid(int capacity, int buckets)
        {
            Capacity = capacity;
            BucketCount = math.ceilpow2(math.max(64, buckets));
            Mask = BucketCount - 1;
            bucketStart = new NativeArray<int>(BucketCount + 1, Allocator.Persistent);
            cursor = new NativeArray<int>(BucketCount, Allocator.Persistent);
            entries = new NativeArray<int>(capacity, Allocator.Persistent);
            pointBucket = new NativeArray<int>(capacity, Allocator.Persistent);
            pointCell = new NativeArray<int3>(capacity, Allocator.Persistent);
            sortedPoints = new NativeArray<float4>(capacity, Allocator.Persistent);
            sortedCells = new NativeArray<int3>(capacity, Allocator.Persistent);
            sortedWorms = new NativeArray<int>(capacity, Allocator.Persistent);
            neighbors = new NativeArray<int>(capacity * NeighborsPerPoint, Allocator.Persistent);
            neighborCounts = new NativeArray<int>(capacity, Allocator.Persistent);
            checks = new NativeArray<int>(capacity, Allocator.Persistent);
            overflow = new NativeArray<int>(capacity, Allocator.Persistent);
        }

        public int Capacity { get; }
        public int BucketCount { get; }
        public int Mask { get; }
        public NativeArray<int> BucketStart => bucketStart;
        public NativeArray<int> Entries => entries;
        public NativeArray<int> Neighbors => neighbors;
        public NativeArray<int> NeighborCounts => neighborCounts;
        public int EntryCount => bucketStart[BucketCount];

        public JobHandle ScheduleBuild(NativeArray<float3> positions, NativeArray<float> radii, NativeArray<int> pointWorm,
            NativeArray<byte> active, int count, float cellSize, JobHandle dependency)
        {
            return new GridBuildJob
            {
                Positions = positions,
                Radii = radii,
                PointWorm = pointWorm,
                Active = active,
                Count = count,
                InverseCellSize = 1f / math.max(1e-4f, cellSize),
                Mask = Mask,
                BucketStart = bucketStart,
                Cursor = cursor,
                Entries = entries,
                PointBucket = pointBucket,
                PointCell = pointCell,
                SortedPoints = sortedPoints,
                SortedCells = sortedCells,
                SortedWorms = sortedWorms
            }.Schedule(dependency);
        }

        public JobHandle ScheduleNeighbors(NativeArray<float3> positions, NativeArray<float> radii, NativeArray<int> pointWorm,
            NativeArray<float> scale, int count, float cellSize, float margin, JobHandle dependency)
        {
            return new CollectNeighborsJob
            {
                Positions = positions,
                Radii = radii,
                PointWorm = pointWorm,
                Scale = scale,
                SortedPoints = sortedPoints,
                SortedCells = sortedCells,
                SortedWorms = sortedWorms,
                InverseCellSize = 1f / math.max(1e-4f, cellSize),
                Mask = Mask,
                Margin = margin,
                BucketStart = bucketStart,
                Entries = entries,
                Neighbors = neighbors,
                NeighborCounts = neighborCounts,
                Checks = checks,
                Overflow = overflow
            }.ScheduleParallel(count, 128, dependency);
        }

        public JobHandle ScheduleSumCounters(NativeArray<int> totals, int count, JobHandle dependency)
        {
            return new SumNeighborCountersJob
            {
                Checks = checks,
                NeighborCounts = neighborCounts,
                Overflow = overflow,
                Totals = totals,
                Count = count
            }.Schedule(dependency);
        }

        public static int3 CellOf(float3 position, float inverseCellSize) => (int3)math.floor(position * inverseCellSize);

        public static int Hash(int3 cell, int mask)
        {
            uint h = (uint)(cell.x * 73856093) ^ (uint)(cell.y * 19349663) ^ (uint)(cell.z * 83492791);
            return (int)(h & (uint)mask);
        }

        public void Dispose()
        {
            if (bucketStart.IsCreated)
                bucketStart.Dispose();
            if (cursor.IsCreated)
                cursor.Dispose();
            if (entries.IsCreated)
                entries.Dispose();
            if (pointBucket.IsCreated)
                pointBucket.Dispose();
            if (pointCell.IsCreated)
                pointCell.Dispose();
            if (sortedPoints.IsCreated)
                sortedPoints.Dispose();
            if (sortedCells.IsCreated)
                sortedCells.Dispose();
            if (sortedWorms.IsCreated)
                sortedWorms.Dispose();
            if (neighbors.IsCreated)
                neighbors.Dispose();
            if (neighborCounts.IsCreated)
                neighborCounts.Dispose();
            if (checks.IsCreated)
                checks.Dispose();
            if (overflow.IsCreated)
                overflow.Dispose();
        }

        [BurstCompile]
        private struct GridBuildJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<float> Radii;
            [ReadOnly] public NativeArray<int> PointWorm;
            [ReadOnly] public NativeArray<byte> Active;
            public int Count;
            public float InverseCellSize;
            public int Mask;
            public NativeArray<int> BucketStart;
            public NativeArray<int> Cursor;
            public NativeArray<int> Entries;
            public NativeArray<int> PointBucket;
            public NativeArray<int3> PointCell;
            public NativeArray<float4> SortedPoints;
            public NativeArray<int3> SortedCells;
            public NativeArray<int> SortedWorms;

            public void Execute()
            {
                int buckets = Cursor.Length;
                for (int b = 0; b <= buckets; b++)
                    BucketStart[b] = 0;

                for (int i = 0; i < Count; i++)
                {
                    if (Active[i] == 0)
                    {
                        PointBucket[i] = -1;
                        continue;
                    }

                    int3 cell = CellOf(Positions[i], InverseCellSize);
                    int bucket = Hash(cell, Mask);
                    PointCell[i] = cell;
                    PointBucket[i] = bucket;
                    BucketStart[bucket + 1]++;
                }

                for (int b = 1; b <= buckets; b++)
                    BucketStart[b] += BucketStart[b - 1];

                for (int b = 0; b < buckets; b++)
                    Cursor[b] = BucketStart[b];

                for (int i = 0; i < Count; i++)
                {
                    int bucket = PointBucket[i];
                    if (bucket < 0)
                        continue;

                    int slot = Cursor[bucket];
                    Entries[slot] = i;
                    SortedPoints[slot] = new float4(Positions[i], Radii[i]);
                    SortedCells[slot] = PointCell[i];
                    SortedWorms[slot] = PointWorm[i];
                    Cursor[bucket] = slot + 1;
                }
            }
        }

        [BurstCompile(DisableSafetyChecks = true)]
        private struct CollectNeighborsJob : IJobFor
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<float> Radii;
            [ReadOnly] public NativeArray<int> PointWorm;
            [ReadOnly] public NativeArray<float> Scale;
            [ReadOnly] public NativeArray<float4> SortedPoints;
            [ReadOnly] public NativeArray<int3> SortedCells;
            [ReadOnly] public NativeArray<int> SortedWorms;
            [ReadOnly] public NativeArray<int> BucketStart;
            [ReadOnly] public NativeArray<int> Entries;
            public float InverseCellSize;
            public int Mask;
            public float Margin;

            [NativeDisableParallelForRestriction] public NativeArray<int> Neighbors;
            public NativeArray<int> NeighborCounts;
            public NativeArray<int> Checks;
            public NativeArray<int> Overflow;

            public void Execute(int i)
            {
                int count = 0;
                int tested = 0;
                int dropped = 0;

                if (Scale[i] > 0f)
                {
                    float3 position = Positions[i];
                    float radius = Radii[i] + Margin;
                    int worm = PointWorm[i];
                    int3 cell = CellOf(position, InverseCellSize);
                    int baseIndex = i * NeighborsPerPoint;

                    for (int x = -1; x <= 1; x++)
                    {
                        for (int y = -1; y <= 1; y++)
                        {
                            for (int z = -1; z <= 1; z++)
                            {
                                int3 visit = cell + new int3(x, y, z);
                                int bucket = Hash(visit, Mask);
                                int end = BucketStart[bucket + 1];
                                for (int e = BucketStart[bucket]; e < end; e++)
                                {
                                    if (math.any(SortedCells[e] != visit))
                                        continue;

                                    int j = Entries[e];
                                    if (j == i || SortedWorms[e] == worm && math.abs(j - i) <= ExcludedNeighbors)
                                        continue;

                                    tested++;
                                    float4 other = SortedPoints[e];
                                    float reach = radius + other.w;
                                    if (math.lengthsq(other.xyz - position) >= reach * reach)
                                        continue;

                                    if (count == NeighborsPerPoint)
                                    {
                                        dropped++;
                                        continue;
                                    }

                                    Neighbors[baseIndex + count] = j;
                                    count++;
                                }
                            }
                        }
                    }
                }

                NeighborCounts[i] = count;
                Checks[i] = tested;
                Overflow[i] = dropped;
            }
        }
    }
}
