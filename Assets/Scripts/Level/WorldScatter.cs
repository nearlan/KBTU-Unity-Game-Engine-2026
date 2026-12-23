using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace RUSH.Level
{
    internal sealed class WorldScatter
    {
        private readonly WorldProfile profile;
        private readonly WorldLayout layout;
        private readonly Terrain terrain;
        private readonly Transform solids;
        private readonly Bounds[] exclusions;
        private readonly Vector3 origin;
        private readonly Dictionary<Vector2Int, List<(Vector2 center, float radius)>> occupied = new();
        public readonly ForestBatches Batches;

        private const float CellSize = 6;

        public WorldScatter(WorldProfile settings, WorldLayout plan, Terrain ground, Transform parent,
            Vector3 center, Bounds[] keepClear)
        {
            profile = settings;
            layout = plan;
            terrain = ground;
            origin = center;
            solids = parent;
            exclusions = keepClear;
            Batches = new ForestBatches(profile);
        }

        public Vector3 Surface(Vector2 p)
        {
            Vector3 pos = origin + new Vector3(p.x, 0, p.y);
            pos.y = terrain.transform.position.y + terrain.SampleHeight(pos);
            return pos;
        }

        public Vector3 Normal(Vector2 p) =>
            terrain.terrainData.GetInterpolatedNormal(p.x / profile.size + 0.5f, p.y / profile.size + 0.5f);

        private bool Free(Vector2 p, float radius, float fringe = 0)
        {
            if (layout.SiteDistance(p) < radius - fringe || layout.RoadDistance(p) < profile.pathWidth * 0.5f + radius + 0.65f)
                return false;

            return !Reserved(p, radius);
        }

        public bool Reserved(Vector2 p, float radius)
        {
            foreach (Bounds area in exclusions)
            {
                if (area.SqrDistance(new Vector3(p.x, area.center.y, p.y)) < radius * radius)
                    return true;
            }

            Vector2Int cell = Vector2Int.FloorToInt(p / CellSize);
            for (int x = -1; x <= 1; x++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    if (Occupied(cell + new Vector2Int(x, z), p, radius))
                        return true;
                }
            }

            return false;
        }

        private bool Occupied(Vector2Int cell, Vector2 p, float radius)
        {
            if (!occupied.TryGetValue(cell, out List<(Vector2 center, float radius)> entries))
                return false;

            foreach ((Vector2 center, float otherRadius) in entries)
            {
                float reach = radius + otherRadius;
                if ((p - center).sqrMagnitude < reach * reach)
                    return true;
            }

            return false;
        }

        public void Reserve(Vector2 p, float radius)
        {
            Vector2Int cell = Vector2Int.FloorToInt(p / CellSize);
            if (!occupied.TryGetValue(cell, out List<(Vector2 center, float radius)> entries))
                occupied.Add(cell, entries = new());
            entries.Add((p, radius));
        }

        private float Slope(Vector2 p) => terrain.terrainData.GetSteepness(p.x / profile.size + 0.5f, p.y / profile.size + 0.5f);
        private static float Roll(Random random) => (float)random.NextDouble();

        private IEnumerable<Vector2> Samples(Random random, float spacing)
        {
            for (float x = -layout.Half + spacing * 0.5f; x < layout.Half - spacing * 0.5f; x += spacing)
            {
                for (float z = -layout.Half + spacing * 0.5f; z < layout.Half - spacing * 0.5f; z += spacing)
                    yield return new Vector2(x, z) + new Vector2(Roll(random) - 0.5f, Roll(random) - 0.5f) * spacing;
            }
        }

        public void Forest(int seed)
        {
            var rng = new Random(seed ^ 73691);
            foreach (Vector2 p in Samples(rng, profile.treeSpacing))
            {
                float density = layout.Forest(p);
                if (Roll(rng) > 0.04f + density * 0.96f || !Free(p, 1.5f, 1) || Slope(p) > 38)
                    continue;

                GameObject model = ChooseTree(rng, p);
                bool stump = model == profile.stump;
                float scale = stump ? 0.6f + Roll(rng) * 0.55f : 1.55f + Roll(rng) * 1.45f;
                Vector3 pos = Surface(p) - Vector3.up * 0.14f;
                Batches.Add(model, pos, Quaternion.Euler(0, Roll(rng) * 360, 0), scale, false);
                Reserve(p, stump ? 0.8f : 1.5f);

                var collider = AddSolid<CapsuleCollider>(model.name, pos, Quaternion.identity);
                collider.radius = stump ? 0.53f * scale : 0.135f * scale;
                collider.height = stump ? 1.1f * scale : 3.5f * scale;
                collider.center = Vector3.up * (collider.height * 0.5f - 0.28f);
            }
        }

        private GameObject ChooseTree(Random rng, Vector2 p)
        {
            float mix = layout.Noise(p, 0.012f, 17) + Roll(rng) * 0.24f;
            bool dead = layout.Noise(p, 0.019f, 46) < 0.29f;
            if (dead || Roll(rng) < 0.045f)
                return profile.stump;

            if (mix < 0.57f)
                return profile.pine;

            return mix < 0.68f ? profile.birch : profile.oak;
        }

        private T AddSolid<T>(string name, Vector3 position, Quaternion rotation) where T : Collider
        {
            var solid = new GameObject(name);
            solid.transform.SetParent(solids, false);
            solid.transform.SetPositionAndRotation(position, rotation);
            return solid.AddComponent<T>();
        }

        public void Rocks(int seed)
        {
            var rng = new Random(seed ^ 3083);
            foreach (Vector2 p in Samples(rng, 8))
            {
                float scale = 0.55f + Roll(rng) * 1.6f;
                if (Roll(rng) >= profile.rockDensity * (0.3f + Slope(p) / 18) || !Free(p, scale * 1.18f))
                    continue;

                Vector3 pos = Surface(p) - Vector3.up * (0.28f * scale);
                Quaternion rotation = Quaternion.Euler(0, Roll(rng) * 360, 0);
                Batches.Add(profile.boulders, pos, rotation, scale, false);
                Reserve(p, scale * 1.18f);
                var box = AddSolid<BoxCollider>("Boulders", pos, rotation);
                box.size = new Vector3(1.4f, 1.24f, 1.76f) * scale;
                box.center = Vector3.up * (0.6f * scale);
            }
        }

        public void Vegetation(int seed)
        {
            var rng = new Random(seed ^ 1831);
            GroundCover(rng);
            VillageGrass(rng);
        }

        private void GroundCover(Random rng)
        {
            foreach (Vector2 p in Samples(rng, 1.6f))
            {
                if (Roll(rng) >= profile.groundCover || !Free(p, 0.23f, 4) || Slope(p) > 32)
                    continue;

                GameObject plant = ChoosePlant(rng, p);
                float scale = (0.68f + Roll(rng) * 0.72f) * (plant == profile.mushrooms ? 0.4f : 1);
                Vector3 normal = Normal(p);
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, Roll(rng) * 360, 0);
                Batches.Add(plant, Surface(p) - Vector3.up * 0.035f, rotation, scale, true);
            }
        }

        private GameObject ChoosePlant(Random rng, Vector2 p)
        {
            float density = layout.Forest(p);
            float patch = layout.Noise(p, 0.084f, 77);
            float choice = Roll(rng);
            if (density > 0.45f && patch > 0.61f)
                return choice < 0.35f ? profile.bush : profile.fern;

            if (density > 0.6f && patch < 0.32f)
                return choice < 0.4f ? profile.mushrooms : profile.fern;

            return patch > 0.55f ? profile.tallGrass : profile.grass;
        }

        private void VillageGrass(Random rng)
        {
            Vector2 village = layout.Sites[(int)WorldLayout.Site.Village];
            for (int i = 0; i < 1400 * profile.groundCover; i++)
            {
                Vector2 offset = new Vector2(Roll(rng) - 0.5f, Roll(rng) - 0.5f) * 56;
                if (Mathf.Min(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) < 3.7f || offset.magnitude > 27)
                    continue;

                Vector2 p = village + offset;
                if (!Free(p, 0.3f, 32) || layout.Noise(p, 0.19f, 29) < 0.45f)
                    continue;

                bool outer = Mathf.Abs(offset.x) > 20 || Mathf.Abs(offset.y) > 20;
                if (!outer && Mathf.Abs(offset.x) > 7 && Mathf.Abs(offset.y) > 5)
                    continue;

                GameObject plant = outer && Roll(rng) < 0.18f ? profile.bush : profile.tallGrass;
                Batches.Add(plant, Surface(p) - Vector3.up * 0.05f, Quaternion.Euler(0, Roll(rng) * 360, 0),
                    0.55f + Roll(rng) * 0.75f, true);
            }
        }
    }
}
