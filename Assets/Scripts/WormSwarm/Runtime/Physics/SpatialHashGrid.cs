using System;
using Unity.Profiling;
using UnityEngine;

namespace RUSH.WormSwarm
{
    public sealed class SpatialHashGrid
    {
        public const int NeighborCells = 27;

        private static readonly ProfilerMarker BuildMarker = new("WormSwarm.GridBuild");

        private readonly int[] bucketStart;
        private readonly int[] cursor;
        private readonly int[] entries;
        private readonly int[] stamps;
        private int stamp;
        private readonly int mask;
        private float inverseCellSize;

        public SpatialHashGrid(int capacity, int buckets, float cellSize)
        {
            BucketCount = Mathf.NextPowerOfTwo(Mathf.Max(64, buckets));
            mask = BucketCount - 1;
            bucketStart = new int[BucketCount + 1];
            cursor = new int[BucketCount];
            entries = new int[capacity];
            stamps = new int[BucketCount];
            CellSize = cellSize;
        }

        public int BucketCount { get; }
        public int EntryCount { get; private set; }

        public float CellSize
        {
            get => 1f / inverseCellSize;
            set => inverseCellSize = 1f / Mathf.Max(1e-4f, value);
        }

        public int[] BucketStart => bucketStart;
        public int[] Entries => entries;

        public void Build(Vector3[] positions, byte[] active, int count)
        {
            using (BuildMarker.Auto())
            {
                Array.Clear(bucketStart, 0, bucketStart.Length);

                for (int i = 0; i < count; i++)
                {
                    if (active[i] != 0)
                        bucketStart[BucketOf(positions[i]) + 1]++;
                }

                for (int b = 1; b <= BucketCount; b++)
                    bucketStart[b] += bucketStart[b - 1];

                Array.Copy(bucketStart, cursor, BucketCount);

                for (int i = 0; i < count; i++)
                {
                    if (active[i] != 0)
                        entries[cursor[BucketOf(positions[i])]++] = i;
                }

                EntryCount = bucketStart[BucketCount];
            }
        }

        public Vector3Int CellOf(Vector3 position)
        {
            return new Vector3Int(
                Mathf.FloorToInt(position.x * inverseCellSize),
                Mathf.FloorToInt(position.y * inverseCellSize),
                Mathf.FloorToInt(position.z * inverseCellSize));
        }

        public int BucketOf(Vector3 position) => Hash(CellOf(position));

        public int Hash(Vector3Int cell)
        {
            unchecked
            {
                uint h = (uint)(cell.x * 73856093) ^ (uint)(cell.y * 19349663) ^ (uint)(cell.z * 83492791);
                return (int)(h & (uint)mask);
            }
        }

        public int GatherNeighborBuckets(Vector3Int cell, int[] buckets)
        {
            if (++stamp == int.MaxValue)
            {
                Array.Clear(stamps, 0, stamps.Length);
                stamp = 1;
            }

            int count = 0;
            for (int x = -1; x <= 1; x++)
            {
                for (int y = -1; y <= 1; y++)
                {
                    for (int z = -1; z <= 1; z++)
                    {
                        int bucket = Hash(new Vector3Int(cell.x + x, cell.y + y, cell.z + z));
                        if (stamps[bucket] == stamp)
                            continue;

                        stamps[bucket] = stamp;
                        if (bucketStart[bucket + 1] > bucketStart[bucket])
                            buckets[count++] = bucket;
                    }
                }
            }

            return count;
        }
    }
}
