using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace RUSH.Level
{
    internal sealed class WorldScatter
    {
        readonly WorldProfile profile;
        readonly WorldLayout layout;
        readonly Terrain terrain;
        readonly Transform solids;
        readonly Bounds[] exclusions;
        readonly Vector3 origin;
        readonly Dictionary<Vector2Int, List<(Vector2 centre, float radius)>> occupied = new();
        public readonly ForestBatches Batches;

        public WorldScatter(WorldProfile settings, WorldLayout plan, Terrain ground, Transform parent,
            Vector3 centre, Bounds[] keepClear)
        {
            profile = settings;
            layout = plan;
            terrain = ground;
            origin = centre;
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
            terrain.terrainData.GetInterpolatedNormal(p.x / profile.size + .5f, p.y / profile.size + .5f);

        bool Free(Vector2 p, float radius, float fringe = 0)
        {
            if (layout.SiteDistance(p) < radius - fringe || layout.RoadDistance(p) < profile.pathWidth * .5f + radius + .65f)
                return false;

            return !Reserved(p, radius);
        }

        public bool Reserved(Vector2 p, float radius)
        {
            foreach (var area in exclusions)
                if (area.SqrDistance(new Vector3(p.x, area.center.y, p.y)) < radius * radius) return true;

            Vector2Int cell = Vector2Int.FloorToInt(p / 6);
            for (int x = -1; x <= 1; x++)
                for (int z = -1; z <= 1; z++)
                    if (occupied.TryGetValue(cell + new Vector2Int(x, z), out var entries))
                        foreach (var other in entries)
                            if ((p - other.centre).sqrMagnitude < (radius + other.radius) * (radius + other.radius))
                                return true;
            return false;
        }

        public void Reserve(Vector2 p, float radius)
        {
            Vector2Int cell = Vector2Int.FloorToInt(p / 6);
            if (!occupied.TryGetValue(cell, out var entries)) occupied.Add(cell, entries = new());
            entries.Add((p, radius));
        }

        float Slope(Vector2 p) => terrain.terrainData.GetSteepness(p.x / profile.size + .5f, p.y / profile.size + .5f);
        static float Roll(Random random) => (float)random.NextDouble();

        IEnumerable<Vector2> Samples(Random random, float spacing)
        {
            for (float x = -layout.Half + spacing * .5f; x < layout.Half - spacing * .5f; x += spacing)
                for (float z = -layout.Half + spacing * .5f; z < layout.Half - spacing * .5f; z += spacing)
                    yield return new Vector2(x, z) + new Vector2(Roll(random) - .5f, Roll(random) - .5f) * spacing;
        }

        public void Forest(int seed)
        {
            var rng = new Random(seed ^ 73691);
            foreach (Vector2 p in Samples(rng, profile.treeSpacing))
            {
                float density = layout.Forest(p);
                if (Roll(rng) > .04f + density * .96f || !Free(p, 1.5f, 1) || Slope(p) > 38) continue;
                float mix = layout.Noise(p, .012f, 17) + Roll(rng) * .24f;
                var model = mix < .57f ? profile.pine : mix < .68f ? profile.birch : profile.oak;
                bool dead = layout.Noise(p, .019f, 46) < .29f;
                if (dead || Roll(rng) < .045f) model = profile.stump;
                bool stump = model == profile.stump;
                float scale = stump ? .6f + Roll(rng) * .55f : 1.55f + Roll(rng) * 1.45f;
                Vector3 pos = Surface(p) - Vector3.up * .14f;
                Batches.Add(model, pos, Quaternion.Euler(0, Roll(rng) * 360, 0), scale, false);
                Reserve(p, stump ? .8f : 1.5f);

                var trunk = new GameObject(model.name);
                trunk.transform.SetParent(solids, false);
                trunk.transform.position = pos;
                var collider = trunk.AddComponent<CapsuleCollider>();
                collider.radius = stump ? .53f * scale : .135f * scale;
                collider.height = stump ? 1.1f * scale : 3.5f * scale;
                collider.center = Vector3.up * (collider.height * .5f - .28f);
            }
        }

        public void Rocks(int seed)
        {
            var rng = new Random(seed ^ 3083);
            foreach (var p in Samples(rng, 8))
            {
                float scale = .55f + Roll(rng) * 1.6f;
                if (Roll(rng) >= profile.rockDensity * (.3f + Slope(p) / 18) || !Free(p, scale * 1.18f)) continue;
                Vector3 pos = Surface(p) - Vector3.up * (.28f * scale);
                Quaternion rotation = Quaternion.Euler(0, Roll(rng) * 360, 0);
                Batches.Add(profile.boulders, pos, rotation, scale, false);
                Reserve(p, scale * 1.18f);
                var rock = new GameObject("Boulders");
                rock.transform.SetParent(solids, false);
                rock.transform.SetPositionAndRotation(pos, rotation);
                var box = rock.AddComponent<BoxCollider>();
                box.size = new Vector3(1.4f, 1.24f, 1.76f) * scale;
                box.center = Vector3.up * (.6f * scale);
            }
        }

        public void Vegetation(int seed)
        {
            var rng = new Random(seed ^ 1831);
            foreach (Vector2 p in Samples(rng, 1.6f))
            {
                if (Roll(rng) >= profile.groundCover || !Free(p, .23f, 4) || Slope(p) > 32) continue;
                float density = layout.Forest(p);
                float patch = layout.Noise(p, .084f, 77);
                float choice = Roll(rng);
                GameObject plant;
                if (density > .45f && patch > .61f) plant = choice < .35f ? profile.bush : profile.fern;
                else if (density > .6f && patch < .32f) plant = choice < .4f ? profile.mushrooms : profile.fern;
                else plant = patch > .55f ? profile.tallGrass : profile.grass;
                float scale = (.68f + Roll(rng) * .72f) * (plant == profile.mushrooms ? .4f : 1);
                Vector3 normal = Normal(p);
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, Roll(rng) * 360, 0);
                Batches.Add(plant, Surface(p) - Vector3.up * .035f, rotation, scale, true);
            }

            // Ragged field edges around the yards leave both crossing streets clear.
            var village = layout.Sites[(int)WorldLayout.Site.Village];
            for (int i = 0; i < 1400 * profile.groundCover; i++)
            {
                var offset = new Vector2(Roll(rng) - .5f, Roll(rng) - .5f) * 56;
                if (Mathf.Min(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) < 3.7f || offset.magnitude > 27) continue;
                var p = village + offset;
                if (!Free(p, .3f, 32) || layout.Noise(p, .19f, 29) < .45f) continue;
                bool outer = Mathf.Abs(offset.x) > 20 || Mathf.Abs(offset.y) > 20;
                if (!outer && Mathf.Abs(offset.x) > 7 && Mathf.Abs(offset.y) > 5) continue;
                var plant = outer && Roll(rng) < .18f ? profile.bush : profile.tallGrass;
                Batches.Add(plant, Surface(p) - Vector3.up * .05f, Quaternion.Euler(0, Roll(rng) * 360, 0),
                    .55f + Roll(rng) * .75f, true);
            }
        }
    }
}
