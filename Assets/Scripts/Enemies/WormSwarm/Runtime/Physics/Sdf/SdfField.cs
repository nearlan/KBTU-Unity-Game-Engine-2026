using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics.Sdf
{
    public struct SdfVolumeHeader
    {
        public float3 Origin;
        public float3 Size;
        public float VoxelSize;
        public float InverseVoxelSize;
        public float MaxDistance;
        public int ChunkSize;
        public int3 ChunkCounts;
        public int3 Dimensions;
        public int OffsetStart;
        public int ValueStart;
    }

    public struct SdfField : IDisposable
    {
        [ReadOnly] public NativeArray<SdfVolumeHeader> Volumes;
        [ReadOnly] public NativeArray<int> Offsets;
        [ReadOnly] public NativeArray<float> Values;

        public static SdfField Create(IReadOnlyList<WormSdfData> data)
        {
            int offsetCount = 0;
            int valueCount = 0;
            for (int i = 0; i < data.Count; i++)
            {
                offsetCount += data[i].ChunkOffsets.Length;
                valueCount += data[i].Values.Length;
            }

            SdfField field = new()
            {
                Volumes = new NativeArray<SdfVolumeHeader>(data.Count, Allocator.Persistent),
                Offsets = new NativeArray<int>(math.max(1, offsetCount), Allocator.Persistent),
                Values = new NativeArray<float>(math.max(1, valueCount), Allocator.Persistent)
            };

            int offsetStart = 0;
            int valueStart = 0;
            for (int i = 0; i < data.Count; i++)
            {
                WormSdfData volume = data[i];
                int[] offsets = volume.ChunkOffsets;
                float[] values = volume.Values;
                NativeArray<int>.Copy(offsets, 0, field.Offsets, offsetStart, offsets.Length);
                NativeArray<float>.Copy(values, 0, field.Values, valueStart, values.Length);

                field.Volumes[i] = new SdfVolumeHeader
                {
                    Origin = volume.Origin,
                    Size = volume.Size,
                    VoxelSize = volume.VoxelSize,
                    InverseVoxelSize = 1f / volume.VoxelSize,
                    MaxDistance = volume.MaxDistance,
                    ChunkSize = volume.ChunkSize,
                    ChunkCounts = new int3(volume.ChunkCounts.x, volume.ChunkCounts.y, volume.ChunkCounts.z),
                    Dimensions = new int3(volume.ChunkCounts.x, volume.ChunkCounts.y, volume.ChunkCounts.z) * volume.ChunkSize,
                    OffsetStart = offsetStart,
                    ValueStart = valueStart
                };

                offsetStart += offsets.Length;
                valueStart += values.Length;
            }

            return field;
        }

        public int Find(float3 position)
        {
            for (int v = 0; v < Volumes.Length; v++)
            {
                SdfVolumeHeader header = Volumes[v];
                float3 local = position - header.Origin;
                if (math.all(local >= 0f) && math.all(local < header.Size))
                    return v;
            }

            return -1;
        }

        public bool Contains(int volume, float3 position)
        {
            SdfVolumeHeader header = Volumes[volume];
            float3 local = position - header.Origin;
            return math.all(local >= 0f) && math.all(local < header.Size);
        }

        public float Sample(int volume, float3 position, out float3 gradient)
        {
            SdfVolumeHeader h = Volumes[volume];
            float3 f = (position - h.Origin) * h.InverseVoxelSize - 0.5f;
            int3 i0 = (int3)math.floor(f);
            float3 t = f - i0;

            float c000 = Fetch(h, i0);
            float c100 = Fetch(h, i0 + new int3(1, 0, 0));
            float c010 = Fetch(h, i0 + new int3(0, 1, 0));
            float c110 = Fetch(h, i0 + new int3(1, 1, 0));
            float c001 = Fetch(h, i0 + new int3(0, 0, 1));
            float c101 = Fetch(h, i0 + new int3(1, 0, 1));
            float c011 = Fetch(h, i0 + new int3(0, 1, 1));
            float c111 = Fetch(h, i0 + new int3(1, 1, 1));

            float c00 = math.lerp(c000, c100, t.x);
            float c10 = math.lerp(c010, c110, t.x);
            float c01 = math.lerp(c001, c101, t.x);
            float c11 = math.lerp(c011, c111, t.x);
            float c0 = math.lerp(c00, c10, t.y);
            float c1 = math.lerp(c01, c11, t.y);

            float dx = math.lerp(math.lerp(c100 - c000, c110 - c010, t.y), math.lerp(c101 - c001, c111 - c011, t.y), t.z);
            float dy = math.lerp(c10 - c00, c11 - c01, t.z);
            float dz = c1 - c0;
            gradient = new float3(dx, dy, dz) * h.InverseVoxelSize;
            return math.lerp(c0, c1, t.z);
        }

        public float MaxDistance(int volume) => Volumes[volume].MaxDistance;
        public float VoxelSize(int volume) => Volumes[volume].VoxelSize;

        public void Dispose()
        {
            if (Volumes.IsCreated)
                Volumes.Dispose();
            if (Offsets.IsCreated)
                Offsets.Dispose();
            if (Values.IsCreated)
                Values.Dispose();
        }

        private float Fetch(SdfVolumeHeader h, int3 voxel)
        {
            voxel = math.clamp(voxel, int3.zero, h.Dimensions - 1);
            int3 chunk = voxel / h.ChunkSize;
            int offset = Offsets[h.OffsetStart + (chunk.z * h.ChunkCounts.y + chunk.y) * h.ChunkCounts.x + chunk.x];

            if (offset == WormSdfData.FarChunk)
                return h.MaxDistance;

            if (offset == WormSdfData.SolidChunk)
                return -h.MaxDistance;

            int3 local = voxel - chunk * h.ChunkSize;
            return Values[h.ValueStart + offset + (local.z * h.ChunkSize + local.y) * h.ChunkSize + local.x];
        }
    }
}
