using System;
using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Level
{
    internal sealed class WorldLayout
    {
        public enum Site { Trailhead, Camp, Village, Cemetery, Lodge, Clearing, Infirmary }

        public readonly Vector2[] Sites = new Vector2[7];
        public readonly float[] Radii = { 10, 12, 31, 14, 16, 12, 16 };
        public readonly float Half;
        public const int Resolution = 513;
        private const float VerticalSize = 96;
        public const float Bottom = -48;
        private readonly WorldProfile profile;
        private readonly float[,] roads = new float[Resolution, Resolution];
        private readonly float[,] grades = new float[Resolution, Resolution];
        public readonly List<Vector2[]> Trails = new();
        private readonly float[] plateaus = new float[7];
        private readonly Vector2 phase;
        private readonly float step;

        public WorldLayout(WorldProfile settings, int seed)
        {
            profile = settings;
            Half = settings.size * 0.5f;
            step = settings.size / (Resolution - 1f);
            var rng = new System.Random(seed);
            float Range(float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());
            phase = new Vector2(Range(100, 800), Range(100, 800));
            float side = rng.Next(2) == 0 ? 1 : -1;
            Sites[0] = new Vector2(0, -0.72f) * Half;
            Sites[1] = new Vector2(Range(-0.13f, 0.13f), -0.40f) * Half;
            Sites[2] = new Vector2(Range(-0.10f, 0.10f), 0.015f) * Half;
            Sites[3] = new Vector2(side * Range(0.51f, 0.68f), 0.04f) * Half;
            Sites[4] = new Vector2(-side * Range(0.5f, 0.65f), -0.36f) * Half;
            Sites[5] = new Vector2(-side * Range(0.34f, 0.55f), 0.45f) * Half;
            Sites[6] = new Vector2(side * Range(0.23f, 0.37f), 0.6f) * Half;
            for (int i = 1; i < Sites.Length; i++)
                plateaus[i] = Mathf.Clamp(Elevation(Sites[i]) * 0.62f, -6, 6);

            for (int z = 0; z < Resolution; z++)
            {
                for (int x = 0; x < Resolution; x++)
                    roads[z, x] = 30;
            }

            Connect(0, 1);
            Connect(1, 2);
            Connect(1, 4);
            Connect(2, 3);
            Connect(2, 5);
            Connect(3, 6);
            Connect(5, 6);
            Connect(4, 5);
        }

        public static float Smooth(float start, float end, float value) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, value));

        public float Noise(Vector2 p, float frequency, float shift = 0) =>
            Mathf.PerlinNoise(phase.x + p.x * frequency + shift, phase.y + p.y * frequency);

        private float Elevation(Vector2 p)
        {
            float hills = (Noise(p, 0.009f) - 0.5f) * 1.5f + (Noise(p, 0.026f) - 0.5f) * 0.39f;
            float ravines = Mathf.Abs(Noise(p, 0.014f, 21) - 0.5f);
            float rim = Smooth(0.76f, 0.99f, Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) / Half);
            return profile.relief * (hills - 0.24f * Smooth(0.13f, 0, ravines)) + rim * 17;
        }

        private void Connect(int a, int b)
        {
            Vector2 from = Sites[a];
            Vector2 to = Sites[b];
            Vector2 delta = to - from;
            Vector2 axis = Mathf.Abs(delta.x) > Mathf.Abs(delta.y)
                ? Vector2.right * Mathf.Sign(delta.x) : Vector2.up * Mathf.Sign(delta.y);
            Vector2 start = from + axis * Radii[a];
            Vector2 end = to - axis * Radii[b];
            float length = Vector2.Distance(start, end);
            Vector2 gradient = (end - start) / (length * length);
            Vector2 normal = Vector2.Perpendicular((end - start).normalized);
            int count = Mathf.CeilToInt((length + Radii[a] + Radii[b]) * 2);
            var trail = new List<Vector2> { from };
            for (int i = 0; i <= count; i++)
            {
                float along = i * 0.5f - Radii[a];
                Vector2 center = Vector2.Lerp(start, end, along / length);
                if (along < 0)
                    center = start + axis * along;
                else if (along > length)
                    center = end + axis * (along - length);

                float bend = Smooth(0, 20, along) * Smooth(0, 20, length - along);
                center += normal * ((Noise(center, 0.021f, 62) - 0.5f) * 24 * bend);
                if (Vector2.Distance(trail[^1], center) >= 32 && Vector2.Distance(center, to) > 12)
                    trail.Add(center);
                CarveRoad(center, start, gradient, plateaus[a], plateaus[b]);
            }

            trail.Add(to);
            Trails.Add(trail.ToArray());
        }

        private void CarveRoad(Vector2 center, Vector2 start, Vector2 gradient, float startHeight, float endHeight)
        {
            int spread = Mathf.CeilToInt(17 / step);
            int centerX = Index(center.x);
            int centerZ = Index(center.y);
            for (int z = Mathf.Max(0, centerZ - spread); z <= Mathf.Min(Resolution - 1, centerZ + spread); z++)
            {
                for (int x = Mathf.Max(0, centerX - spread); x <= Mathf.Min(Resolution - 1, centerX + spread); x++)
                {
                    Vector2 point = Point(x, z);
                    float distance = Vector2.Distance(point, center);
                    if (distance >= roads[z, x])
                        continue;

                    roads[z, x] = distance;
                    grades[z, x] = Mathf.Lerp(startHeight, endHeight, Vector2.Dot(point - start, gradient));
                }
            }
        }

        private int Index(float v) => Mathf.Clamp(Mathf.RoundToInt((v + Half) / step), 0, Resolution - 1);
        private Vector2 Point(int x, int z) => new(x * step - Half, z * step - Half);
        public float RoadDistance(Vector2 p) => roads[Index(p.y), Index(p.x)];

        public float SiteDistance(Vector2 p)
        {
            float d = float.PositiveInfinity;
            for (int i = 0; i < Sites.Length; i++)
                d = Mathf.Min(d, Vector2.Distance(p, Sites[i]) - Radii[i]);
            return d;
        }

        public float Forest(Vector2 p)
        {
            float edge = Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)) / Half;
            return Mathf.Max(Smooth(0.28f, 0.65f, Noise(p, 0.016f, 90)), Smooth(0.73f, 0.88f, edge));
        }

        public void Sculpt(TerrainData data)
        {
            RaiseTerrain(data);
            PaintTerrain(data);
        }

        private void RaiseTerrain(TerrainData data)
        {
            data.heightmapResolution = Resolution;
            data.size = new Vector3(profile.size, VerticalSize, profile.size);
            var heights = new float[Resolution, Resolution];
            for (int z = 0; z < Resolution; z++)
            {
                for (int x = 0; x < Resolution; x++)
                {
                    Vector2 p = Point(x, z);
                    float h = Elevation(p);
                    h += (Noise(p, 0.08f) - 0.5f) * 0.8f * Smooth(3, 10, roads[z, x]);
                    for (int i = 0; i < Sites.Length; i++)
                    {
                        float d = Vector2.Distance(p, Sites[i]) - Radii[i];
                        if (d < 24)
                            h = Mathf.Lerp(plateaus[i], h, Smooth(0, 24, d));
                    }

                    float shoulder = Smooth(profile.pathWidth * 0.5f + 1, 17, roads[z, x]);
                    h = Mathf.Lerp(h, grades[z, x], (1 - shoulder) * Smooth(0, 5, SiteDistance(p)));
                    heights[z, x] = Mathf.Clamp01((h - Bottom) / VerticalSize);
                }
            }

            data.SetHeights(0, 0, heights);
        }

        private void PaintTerrain(TerrainData data)
        {
            data.alphamapResolution = Resolution - 1;
            data.terrainLayers = new[] { profile.forest, profile.meadow, profile.earth, profile.stone };
            int n = data.alphamapResolution;
            var paint = new float[n, n, 4];
            for (int z = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    Vector2 p = Point(x, z) + Vector2.one * (0.5f * step);
                    float breakup = Noise(p, 0.13f, 80) - 0.5f;
                    float trail = Smooth(-1, 1, profile.pathWidth * 0.5f - roads[z, x] + breakup);
                    float clearing = Smooth(3, -5, SiteDistance(p));
                    float soil = Mathf.Max(trail, clearing * (0.54f + breakup));
                    float rock = Smooth(17, 36, data.GetSteepness(x / (float)n, z / (float)n)) * (1 - soil);
                    float green = Mathf.Clamp01(1 - Forest(p) + breakup * 0.65f);
                    paint[z, x, 0] = (1 - soil - rock) * (1 - green);
                    paint[z, x, 1] = (1 - soil - rock) * green;
                    paint[z, x, 2] = soil;
                    paint[z, x, 3] = rock;
                }
            }

            data.SetAlphamaps(0, 0, paint);
        }
    }
}
