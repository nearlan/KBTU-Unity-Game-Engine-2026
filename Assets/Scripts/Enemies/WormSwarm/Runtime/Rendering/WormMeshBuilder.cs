using System;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Rendering
{
    public sealed class WormMeshBuilder : IDisposable
    {
        private const float HeadTipLength = 0.9f;
        private const float TailTipLength = 1.4f;

        private static readonly ProfilerMarker VerticesMarker = new("WormSwarm.MeshVertices");
        private static readonly ProfilerMarker IndicesMarker = new("WormSwarm.MeshIndices");

        private NativeArray<float> cosines;
        private NativeArray<float> sines;
        private NativeArray<float3> frameNormals;
        private NativeArray<float3> boundsMin;
        private NativeArray<float3> boundsMax;
        private NativeArray<Vector3> vertices;
        private NativeArray<Vector3> normals;
        private bool built;

        public WormMeshBuilder(int wormCount, int pointsPerWorm, int sides)
        {
            WormCount = wormCount;
            PointsPerWorm = pointsPerWorm;
            Sides = Mathf.Clamp(sides, 3, 8);
            VerticesPerWorm = PointsPerWorm * Sides + 2;
            IndicesPerWorm = ((PointsPerWorm - 1) * Sides * 2 + Sides * 2) * 3;

            vertices = new NativeArray<Vector3>(wormCount * VerticesPerWorm, Allocator.Persistent);
            normals = new NativeArray<Vector3>(vertices.Length, Allocator.Persistent);
            UVs = new Vector2[vertices.Length];
            Indices = new int[wormCount * IndicesPerWorm];

            cosines = new NativeArray<float>(Sides, Allocator.Persistent);
            sines = new NativeArray<float>(Sides, Allocator.Persistent);
            for (int s = 0; s < Sides; s++)
            {
                float angle = s * Mathf.PI * 2f / Sides;
                cosines[s] = Mathf.Cos(angle);
                sines[s] = Mathf.Sin(angle);
            }

            frameNormals = new NativeArray<float3>(wormCount, Allocator.Persistent);
            for (int w = 0; w < wormCount; w++)
                frameNormals[w] = new float3(0f, 1f, 0f);

            boundsMin = new NativeArray<float3>(wormCount, Allocator.Persistent);
            boundsMax = new NativeArray<float3>(wormCount, Allocator.Persistent);
        }

        public int WormCount { get; }
        public int PointsPerWorm { get; }
        public int Sides { get; }
        public int VerticesPerWorm { get; }
        public int IndicesPerWorm { get; }
        public int VertexCount => vertices.Length;
        public int IndexCount { get; private set; }
        public NativeArray<Vector3> Vertices => vertices;
        public NativeArray<Vector3> Normals => normals;
        public Vector2[] UVs { get; }
        public int[] Indices { get; }

        public void BuildUVs(WormData[] worms)
        {
            for (int w = 0; w < WormCount; w++)
            {
                int baseVertex = w * VerticesPerWorm;
                float u = worms[w].PaletteU;
                for (int k = 0; k < PointsPerWorm; k++)
                {
                    float v = k / (PointsPerWorm - 1f);
                    for (int s = 0; s < Sides; s++)
                        UVs[baseVertex + k * Sides + s] = new Vector2(u, v);
                }

                UVs[baseVertex + PointsPerWorm * Sides] = new Vector2(u, 0f);
                UVs[baseVertex + PointsPerWorm * Sides + 1] = new Vector2(u, 1f);
            }
        }

        public void BuildIndices(WormData[] worms)
        {
            using (IndicesMarker.Auto())
            {
                int index = 0;
                for (int w = 0; w < WormCount; w++)
                {
                    if (!worms[w].Alive)
                        continue;

                    int baseVertex = w * VerticesPerWorm;
                    for (int k = 0; k < PointsPerWorm - 1; k++)
                    {
                        int ring = baseVertex + k * Sides;
                        int next = ring + Sides;
                        for (int s = 0; s < Sides; s++)
                        {
                            int s1 = (s + 1) % Sides;
                            Indices[index++] = ring + s;
                            Indices[index++] = next + s;
                            Indices[index++] = ring + s1;
                            Indices[index++] = ring + s1;
                            Indices[index++] = next + s;
                            Indices[index++] = next + s1;
                        }
                    }

                    int headTip = baseVertex + PointsPerWorm * Sides;
                    int tailTip = headTip + 1;
                    int lastRing = baseVertex + (PointsPerWorm - 1) * Sides;
                    for (int s = 0; s < Sides; s++)
                    {
                        int s1 = (s + 1) % Sides;
                        Indices[index++] = headTip;
                        Indices[index++] = baseVertex + s;
                        Indices[index++] = baseVertex + s1;
                        Indices[index++] = tailTip;
                        Indices[index++] = lastRing + s1;
                        Indices[index++] = lastRing + s;
                    }
                }

                IndexCount = index;
            }
        }

        public Bounds BuildVertices(WormSimulation simulation)
        {
            using (VerticesMarker.Auto())
            {
                new MeshVerticesJob
                {
                    Positions = simulation.Points,
                    Radii = simulation.Radii,
                    Active = simulation.PointActive,
                    Dirty = simulation.WormDirty,
                    Force = !built,
                    Cosines = cosines,
                    Sines = sines,
                    Up = simulation.Up,
                    PointsPerWorm = PointsPerWorm,
                    Sides = Sides,
                    VerticesPerWorm = VerticesPerWorm,
                    FrameNormals = frameNormals,
                    BoundsMin = boundsMin,
                    BoundsMax = boundsMax,
                    Vertices = vertices.Reinterpret<float3>(),
                    Normals = normals.Reinterpret<float3>()
                }.ScheduleParallel(WormCount, 8, default).Complete();
                built = true;

                float3 min = new(float.MaxValue);
                float3 max = new(float.MinValue);
                for (int w = 0; w < WormCount; w++)
                {
                    if (simulation.PointActive[w * PointsPerWorm] == 0)
                        continue;

                    min = math.min(min, boundsMin[w]);
                    max = math.max(max, boundsMax[w]);
                }

                if (min.x > max.x)
                    return new Bounds(simulation.Positions[0], Vector3.one);

                Bounds bounds = new();
                bounds.SetMinMax(min, max);
                bounds.Expand(simulation.Settings.MaxPointRadius * 4f);
                return bounds;
            }
        }

        public void Dispose()
        {
            if (vertices.IsCreated)
                vertices.Dispose();
            if (normals.IsCreated)
                normals.Dispose();
            if (cosines.IsCreated)
                cosines.Dispose();
            if (sines.IsCreated)
                sines.Dispose();
            if (frameNormals.IsCreated)
                frameNormals.Dispose();
            if (boundsMin.IsCreated)
                boundsMin.Dispose();
            if (boundsMax.IsCreated)
                boundsMax.Dispose();
        }

        [BurstCompile]
        private struct MeshVerticesJob : IJobFor
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<float> Radii;
            [ReadOnly] public NativeArray<byte> Active;
            [ReadOnly] public NativeArray<float> Cosines;
            [ReadOnly] public NativeArray<float> Sines;
            public NativeArray<byte> Dirty;
            public bool Force;
            public float3 Up;
            public int PointsPerWorm;
            public int Sides;
            public int VerticesPerWorm;
            public NativeArray<float3> FrameNormals;
            public NativeArray<float3> BoundsMin;
            public NativeArray<float3> BoundsMax;
            [NativeDisableParallelForRestriction] public NativeArray<float3> Vertices;
            [NativeDisableParallelForRestriction] public NativeArray<float3> Normals;

            public void Execute(int w)
            {
                int first = w * PointsPerWorm;
                if (Active[first] == 0 || !Force && Dirty[w] == 0)
                    return;

                Dirty[w] = 0;

                int last = first + PointsPerWorm - 1;
                int baseVertex = w * VerticesPerWorm;
                float3 min = new(float.MaxValue);
                float3 max = new(float.MinValue);

                float3 tangent = Direction(Positions[first], Positions[first + 1], new float3(0f, 0f, 1f));
                float3 normal = Perpendicular(FrameNormals[w], tangent, Up);
                FrameNormals[w] = normal;

                for (int k = 0; k < PointsPerWorm; k++)
                {
                    int i = first + k;
                    if (k > 0)
                    {
                        float3 behind = k < PointsPerWorm - 1 ? Positions[i + 1] : Positions[i];
                        tangent = Direction(Positions[i - 1], behind, tangent);
                        normal = Perpendicular(normal, tangent, Up);
                    }

                    float3 binormal = math.cross(tangent, normal);
                    float3 center = Positions[i];
                    float radius = Radii[i];
                    int ring = baseVertex + k * Sides;

                    for (int s = 0; s < Sides; s++)
                    {
                        float3 radial = normal * Cosines[s] + binormal * Sines[s];
                        Vertices[ring + s] = center + radial * radius;
                        Normals[ring + s] = radial;
                    }

                    min = math.min(min, center - radius);
                    max = math.max(max, center + radius);
                }

                float3 headDirection = Direction(Positions[first], Positions[first + 1], new float3(0f, 0f, 1f));
                float3 tailDirection = Direction(Positions[last], Positions[last - 1], new float3(0f, 0f, -1f));
                int headTip = baseVertex + PointsPerWorm * Sides;
                Vertices[headTip] = Positions[first] + headDirection * (Radii[first] * HeadTipLength);
                Normals[headTip] = headDirection;
                Vertices[headTip + 1] = Positions[last] + tailDirection * (Radii[last] * TailTipLength);
                Normals[headTip + 1] = tailDirection;

                BoundsMin[w] = min;
                BoundsMax[w] = max;
            }

            private static float3 Direction(float3 from, float3 to, float3 fallback)
            {
                float3 direction = from - to;
                float length = math.length(direction);
                return length > 1e-6f ? direction / length : fallback;
            }

            private static float3 Perpendicular(float3 reference, float3 tangent, float3 up)
            {
                float3 projected = reference - tangent * math.dot(reference, tangent);
                float length = math.length(projected);
                if (length > 1e-3f)
                    return projected / length;

                projected = up - tangent * math.dot(up, tangent);
                length = math.length(projected);
                if (length > 1e-3f)
                    return projected / length;

                return math.normalizesafe(math.cross(tangent, new float3(1f, 0f, 0f)), new float3(0f, 1f, 0f));
            }
        }
    }
}
