using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics
{
    public struct TerrainField : IDisposable
    {
        [ReadOnly] private NativeArray<float> heights;
        private int resolution;
        private float3 origin;
        private float3 size;
        private float2 cellSize;

        public static TerrainField Create(TerrainCollider collider)
        {
            TerrainData data = collider != null ? collider.terrainData : null;
            if (data == null)
                return new TerrainField { heights = new NativeArray<float>(1, Allocator.Persistent) };

            int resolution = data.heightmapResolution;
            float3 size = data.size;
            float[,] source = data.GetHeights(0, 0, resolution, resolution);
            NativeArray<float> heights = new(resolution * resolution, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                    heights[z * resolution + x] = source[z, x] * size.y;
            }

            return new TerrainField
            {
                heights = heights,
                resolution = resolution,
                origin = collider.transform.position,
                size = size,
                cellSize = size.xz / (resolution - 1)
            };
        }

        public bool Contains(float3 point)
        {
            float2 local = point.xz - origin.xz;
            return resolution > 0 && math.all(local >= 0f & local <= size.xz);
        }

        public float Height(float3 point) => origin.y + LocalHeight((point.xz - origin.xz) / cellSize);

        public float3 Normal(float3 point)
        {
            float2 grid = (point.xz - origin.xz) / cellSize;
            float2 x = new(1f, 0f);
            float2 z = new(0f, 1f);
            return math.normalize(new float3(
                (LocalHeight(grid - x) - LocalHeight(grid + x)) / (2f * cellSize.x),
                1f,
                (LocalHeight(grid - z) - LocalHeight(grid + z)) / (2f * cellSize.y)));
        }

        public void Dispose()
        {
            if (heights.IsCreated)
                heights.Dispose();
        }

        private float LocalHeight(float2 grid)
        {
            grid = math.clamp(grid, 0f, resolution - 1);
            int2 cell = math.min((int2)grid, resolution - 2);
            float2 t = grid - cell;
            int index = cell.y * resolution + cell.x;
            float corner = heights[index];
            float opposite = heights[index + resolution + 1];

            if (t.x > t.y)
            {
                float right = heights[index + 1];
                return corner + (right - corner) * t.x + (opposite - right) * t.y;
            }

            float up = heights[index + resolution];
            return corner + (opposite - up) * t.x + (up - corner) * t.y;
        }
    }
}
