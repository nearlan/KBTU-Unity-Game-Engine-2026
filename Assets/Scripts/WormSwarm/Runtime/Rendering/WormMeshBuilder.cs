using Unity.Profiling;
using UnityEngine;

namespace RUSH.WormSwarm
{
    public sealed class WormMeshBuilder
    {
        private const float HeadTipLength = 0.9f;
        private const float TailTipLength = 1.4f;

        private static readonly ProfilerMarker VerticesMarker = new("WormSwarm.MeshVertices");
        private static readonly ProfilerMarker IndicesMarker = new("WormSwarm.MeshIndices");

        private readonly float[] cosines;
        private readonly float[] sines;

        public WormMeshBuilder(int wormCount, int pointsPerWorm, int sides)
        {
            WormCount = wormCount;
            PointsPerWorm = pointsPerWorm;
            Sides = Mathf.Clamp(sides, 3, 8);
            VerticesPerWorm = PointsPerWorm * Sides + 2;
            IndicesPerWorm = ((PointsPerWorm - 1) * Sides * 2 + Sides * 2) * 3;

            Vertices = new Vector3[wormCount * VerticesPerWorm];
            Normals = new Vector3[Vertices.Length];
            UVs = new Vector2[Vertices.Length];
            Indices = new int[wormCount * IndicesPerWorm];

            cosines = new float[Sides];
            sines = new float[Sides];
            for (int s = 0; s < Sides; s++)
            {
                float angle = s * Mathf.PI * 2f / Sides;
                cosines[s] = Mathf.Cos(angle);
                sines[s] = Mathf.Sin(angle);
            }
        }

        public int WormCount { get; }
        public int PointsPerWorm { get; }
        public int Sides { get; }
        public int VerticesPerWorm { get; }
        public int IndicesPerWorm { get; }
        public int VertexCount => Vertices.Length;
        public int IndexCount { get; private set; }
        public Vector3[] Vertices { get; }
        public Vector3[] Normals { get; }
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
                Vector3[] positions = simulation.Positions;
                float[] radii = simulation.Radii;
                WormData[] worms = simulation.Worms;
                Vector3 min = new(float.MaxValue, float.MaxValue, float.MaxValue);
                Vector3 max = new(float.MinValue, float.MinValue, float.MinValue);
                Vector3 up = simulation.Up;

                for (int w = 0; w < WormCount; w++)
                {
                    ref WormData worm = ref worms[w];
                    if (!worm.Alive)
                        continue;

                    int first = worm.FirstPoint;
                    int last = first + PointsPerWorm - 1;
                    int baseVertex = w * VerticesPerWorm;

                    Vector3 tangent = Direction(positions[first], positions[first + 1], Vector3.forward);
                    Vector3 normal = Perpendicular(worm.FrameNormal, tangent, up);
                    worm.FrameNormal = normal;

                    for (int k = 0; k < PointsPerWorm; k++)
                    {
                        int i = first + k;
                        if (k > 0)
                        {
                            Vector3 ahead = positions[i - 1];
                            Vector3 behind = k < PointsPerWorm - 1 ? positions[i + 1] : positions[i];
                            tangent = Direction(ahead, behind, tangent);
                            normal = Perpendicular(normal, tangent, up);
                        }

                        Vector3 binormal = Vector3.Cross(tangent, normal);
                        Vector3 center = positions[i];
                        float radius = radii[i];
                        int ring = baseVertex + k * Sides;

                        for (int s = 0; s < Sides; s++)
                        {
                            Vector3 radial = normal * cosines[s] + binormal * sines[s];
                            Vertices[ring + s] = center + radial * radius;
                            Normals[ring + s] = radial;
                        }

                        min = Vector3.Min(min, center - Vector3.one * radius);
                        max = Vector3.Max(max, center + Vector3.one * radius);
                    }

                    Vector3 headDirection = Direction(positions[first], positions[first + 1], Vector3.forward);
                    Vector3 tailDirection = Direction(positions[last], positions[last - 1], Vector3.back);
                    int headTip = baseVertex + PointsPerWorm * Sides;
                    Vertices[headTip] = positions[first] + headDirection * (radii[first] * HeadTipLength);
                    Normals[headTip] = headDirection;
                    Vertices[headTip + 1] = positions[last] + tailDirection * (radii[last] * TailTipLength);
                    Normals[headTip + 1] = tailDirection;
                }

                if (min.x > max.x)
                    return new Bounds(simulation.Positions[0], Vector3.one);

                Bounds bounds = new();
                bounds.SetMinMax(min, max);
                bounds.Expand(simulation.Settings.MaxPointRadius * 4f);
                return bounds;
            }
        }

        private static Vector3 Direction(Vector3 from, Vector3 to, Vector3 fallback)
        {
            Vector3 direction = from - to;
            float length = direction.magnitude;
            return length > 1e-6f ? direction / length : fallback;
        }

        private static Vector3 Perpendicular(Vector3 reference, Vector3 tangent, Vector3 up)
        {
            Vector3 projected = reference - tangent * Vector3.Dot(reference, tangent);
            float length = projected.magnitude;
            if (length > 1e-3f)
                return projected / length;

            projected = up - tangent * Vector3.Dot(up, tangent);
            length = projected.magnitude;
            if (length > 1e-3f)
                return projected / length;

            projected = Vector3.Cross(tangent, Vector3.right);
            return projected.normalized;
        }
    }
}
