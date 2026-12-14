using System;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics.Sdf
{
    public class WormSdfData : ScriptableObject
    {
        public const int FarChunk = -1;
        public const int SolidChunk = -2;

        private const float Quantization = 127f;

        [SerializeField] private Vector3 origin;
        [SerializeField] private float voxelSize = 0.2f;
        [SerializeField] private int chunkSize = 8;
        [SerializeField] private Vector3Int chunkCounts;
        [SerializeField] private float maxDistance = 0.5f;
        [SerializeField] private int[] chunkOffsets = Array.Empty<int>();
        [SerializeField] private TextAsset voxelFile;
        [SerializeField] private int storedVoxels;
        [SerializeField] private float bakeSeconds;

        [NonSerialized] private float[] values;
        [NonSerialized] private Vector3Int dimensions;
        [NonSerialized] private float inverseVoxelSize;
        [NonSerialized] private int chunkVolume;
        [NonSerialized] private bool loaded;

        public Vector3 Origin => origin;
        public float VoxelSize => voxelSize;
        public int ChunkSize => chunkSize;
        public Vector3Int ChunkCounts => chunkCounts;
        public float MaxDistance => maxDistance;
        public int StoredVoxels => storedVoxels;
        public int StoredChunks => chunkOffsets.Length - CountChunks(FarChunk) - CountChunks(SolidChunk);
        public int TotalChunks => chunkOffsets.Length;
        public float BakeSeconds => bakeSeconds;
        public long MemoryBytes => (long)storedVoxels * sizeof(float);
        public TextAsset VoxelFile => voxelFile;
        public Vector3 Size => (Vector3)chunkCounts * (chunkSize * voxelSize);
        public Bounds WorldBounds => new(origin + Size * 0.5f, Size);
        public bool IsLoaded => loaded;
        internal int[] ChunkOffsets => chunkOffsets;
        internal float[] Values => values;

        public void Initialize(Vector3 worldOrigin, float voxel, int chunk, Vector3Int counts, float limit, int[] offsets, float[] voxelValues, float seconds)
        {
            origin = worldOrigin;
            voxelSize = voxel;
            chunkSize = chunk;
            chunkCounts = counts;
            maxDistance = limit;
            chunkOffsets = offsets;
            storedVoxels = voxelValues.Length;
            bakeSeconds = seconds;
            values = voxelValues;
            PrepareLookup();
        }

        public void SetVoxelFile(TextAsset file)
        {
            voxelFile = file;
        }

        public byte[] EncodeVoxels()
        {
            byte[] bytes = new byte[values.Length];
            for (int i = 0; i < values.Length; i++)
                bytes[i] = (byte)(sbyte)Mathf.RoundToInt(Mathf.Clamp(values[i] / maxDistance, -1f, 1f) * Quantization);

            return bytes;
        }

        public void Invalidate()
        {
            loaded = false;
            values = null;
        }

        public bool EnsureLoaded()
        {
            if (loaded)
                return true;

            if (storedVoxels > 0 && voxelFile == null)
                return false;

            values = new float[storedVoxels];
            if (storedVoxels > 0)
            {
                byte[] bytes = voxelFile.bytes;
                if (bytes.Length < storedVoxels)
                    return false;

                float scale = maxDistance / Quantization;
                for (int i = 0; i < storedVoxels; i++)
                    values[i] = (sbyte)bytes[i] * scale;
            }

            PrepareLookup();
            return true;
        }

        public bool Contains(Vector3 position)
        {
            Vector3 local = position - origin;
            Vector3 size = Size;
            return local.x >= 0f && local.y >= 0f && local.z >= 0f && local.x < size.x && local.y < size.y && local.z < size.z;
        }

        public float Sample(Vector3 position)
        {
            return Sample(position, out _);
        }

        public float Sample(Vector3 position, out Vector3 gradient)
        {
            Vector3 f = (position - origin) * inverseVoxelSize - new Vector3(0.5f, 0.5f, 0.5f);
            int x0 = Mathf.FloorToInt(f.x);
            int y0 = Mathf.FloorToInt(f.y);
            int z0 = Mathf.FloorToInt(f.z);
            float tx = f.x - x0;
            float ty = f.y - y0;
            float tz = f.z - z0;

            float c000 = Fetch(x0, y0, z0);
            float c100 = Fetch(x0 + 1, y0, z0);
            float c010 = Fetch(x0, y0 + 1, z0);
            float c110 = Fetch(x0 + 1, y0 + 1, z0);
            float c001 = Fetch(x0, y0, z0 + 1);
            float c101 = Fetch(x0 + 1, y0, z0 + 1);
            float c011 = Fetch(x0, y0 + 1, z0 + 1);
            float c111 = Fetch(x0 + 1, y0 + 1, z0 + 1);

            float c00 = Mathf.Lerp(c000, c100, tx);
            float c10 = Mathf.Lerp(c010, c110, tx);
            float c01 = Mathf.Lerp(c001, c101, tx);
            float c11 = Mathf.Lerp(c011, c111, tx);
            float c0 = Mathf.Lerp(c00, c10, ty);
            float c1 = Mathf.Lerp(c01, c11, ty);

            float dx = Mathf.Lerp(Mathf.Lerp(c100 - c000, c110 - c010, ty), Mathf.Lerp(c101 - c001, c111 - c011, ty), tz);
            float dy = Mathf.Lerp(c10 - c00, c11 - c01, tz);
            float dz = c1 - c0;
            gradient = new Vector3(dx, dy, dz) * inverseVoxelSize;

            return Mathf.Lerp(c0, c1, tz);
        }

        public float VoxelValue(int x, int y, int z) => Fetch(x, y, z);

        public Vector3 VoxelCenter(int x, int y, int z) => origin + new Vector3(x + 0.5f, y + 0.5f, z + 0.5f) * voxelSize;

        public int ChunkState(int chunk) => chunkOffsets[chunk];

        public Bounds ChunkBounds(int cx, int cy, int cz)
        {
            float size = chunkSize * voxelSize;
            Vector3 min = origin + new Vector3(cx, cy, cz) * size;
            return new Bounds(min + Vector3.one * (size * 0.5f), Vector3.one * size);
        }

        private float Fetch(int x, int y, int z)
        {
            x = Mathf.Clamp(x, 0, dimensions.x - 1);
            y = Mathf.Clamp(y, 0, dimensions.y - 1);
            z = Mathf.Clamp(z, 0, dimensions.z - 1);

            int cx = x / chunkSize;
            int cy = y / chunkSize;
            int cz = z / chunkSize;
            int offset = chunkOffsets[(cz * chunkCounts.y + cy) * chunkCounts.x + cx];

            if (offset == FarChunk)
                return maxDistance;

            if (offset == SolidChunk)
                return -maxDistance;

            int lx = x - cx * chunkSize;
            int ly = y - cy * chunkSize;
            int lz = z - cz * chunkSize;
            return values[offset + (lz * chunkSize + ly) * chunkSize + lx];
        }

        private void PrepareLookup()
        {
            dimensions = chunkCounts * chunkSize;
            inverseVoxelSize = 1f / voxelSize;
            chunkVolume = chunkSize * chunkSize * chunkSize;
            loaded = values != null && chunkOffsets.Length == chunkCounts.x * chunkCounts.y * chunkCounts.z && chunkVolume > 0;
        }

        private int CountChunks(int state)
        {
            int count = 0;
            foreach (int offset in chunkOffsets)
            {
                if (offset == state)
                    count++;
            }

            return count;
        }
    }
}
