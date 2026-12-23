using System;
using System.Collections.Generic;
using RUSH.Items;
using RUSH.Items.Definitions;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace RUSH.Level
{
    internal sealed class LootGenerator
    {
        private readonly WorldLayout plan;
        private readonly WorldScatter scatter;
        private readonly StageSupplies settings;
        private readonly StageObjective objective;
        private readonly Transform parent;
        private readonly Random random;
        private readonly int seed;
        private readonly List<Vector2> placed = new();
        private readonly NavMeshPath path = new();

        public LootGenerator(WorldLayout layout, WorldScatter surface, StageSupplies supplies,
            StageObjective stage, Transform root, int worldSeed)
        {
            plan = layout;
            scatter = surface;
            settings = supplies;
            objective = stage;
            parent = root;
            seed = worldSeed;
            random = new Random(worldSeed ^ 82463);
        }

        public void Populate()
        {
            PlaceFuel();
            Transform sites = Group("Site materials");
            Transform forest = Group("Forest materials");
            int count = random.Next(settings.minPickups, Math.Max(settings.minPickups, settings.maxPickups) + 1);
            int siteCount = Mathf.RoundToInt(count * settings.siteFraction);
            StageSupplies.MaterialDrop[] guaranteed = Array.FindAll(settings.materials, entry => entry.guaranteed);
            if (guaranteed.Length > count)
                throw new InvalidOperationException("More guaranteed supplies than pickup locations.");

            for (int i = 0; i < count; i++)
            {
                bool nearSite = i < siteCount;
                StageSupplies.MaterialDrop? required = i < guaranteed.Length ? guaranteed[i] : null;
                Transform group = nearSite ? sites : forest;
                bool success = false;
                for (int attempt = 0; attempt < 160 && !success; attempt++)
                    success = TryPlaceMaterial(nearSite, i % 2 == 0, required, group);

                if (!success)
                    throw new InvalidOperationException($"No space for material {i + 1} (seed {seed}).");
            }
        }

        private bool TryPlaceMaterial(bool nearSite, bool roadside, StageSupplies.MaterialDrop? required, Transform group)
        {
            int site = random.Next(1, plan.Sites.Length);
            Vector2 point = nearSite ? AroundSite(random, site) : OutsideSites(roadside);
            if (!nearSite && plan.SiteDistance(point) < 3)
                return false;

            if (!TryGround(point, random, out Vector3 ground, out Quaternion rotation))
                return false;

            StageSupplies.MaterialDrop entry = required ?? Choose(nearSite);
            int amount = random.Next(1, Mathf.Clamp(entry.maxStack, 1, entry.item.MaxStack) + 1);
            ItemPickup pickup = ItemPickup.Spawn(new ItemStack(entry.item, amount),
                RestingPosition(entry.item.WorldPrefab, ground, rotation), rotation, Vector3.zero, group);
            pickup.GetComponent<Rigidbody>().isKinematic = true;
            Occupy(point, 0.55f);
            return true;
        }

        private void Occupy(Vector2 point, float radius)
        {
            placed.Add(point);
            scatter.Reserve(point, radius);
        }

        private Transform Group(string name)
        {
            Transform group = new GameObject(name).transform;
            group.SetParent(parent, false);
            return group;
        }

        private void PlaceFuel()
        {
            var fuelRandom = new Random(seed ^ 61591);
            var sites = new List<int>();
            for (int i = 1; i < plan.Sites.Length; i++)
                sites.Add(i);
            Transform group = Group("Fuel");
            while (sites.Count > 0 && objective.Fuel.Count < settings.fuelCount)
            {
                int index = fuelRandom.Next(sites.Count);
                int site = sites[index];
                sites.RemoveAt(index);
                if (Vector2.Distance(plan.Sites[site], plan.Sites[0]) + plan.Radii[site] < settings.minimumFuelDistance)
                    continue;

                bool success = false;
                for (int attempt = 0; attempt < 120 && !success; attempt++)
                    success = TryPlaceFuel(fuelRandom, site, group);
            }

            if (objective.Fuel.Count != settings.fuelCount)
                throw new InvalidOperationException($"Not enough reachable fuel sites for seed {seed}. Check fuel distance.");
        }

        private bool TryPlaceFuel(Random fuelRandom, int site, Transform group)
        {
            Vector2 point = AroundSite(fuelRandom, site);
            if (Vector2.Distance(point, plan.Sites[0]) < settings.minimumFuelDistance ||
                !TryGround(point, fuelRandom, out Vector3 ground, out Quaternion rotation) ||
                !NavMesh.CalculatePath(scatter.Surface(plan.Sites[site]), ground, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete)
                return false;

            LargeItem can = Object.Instantiate(settings.fuel, RestingPosition(settings.fuel, ground, rotation), rotation, group);
            can.GetComponent<Rigidbody>().isKinematic = true;
            objective.AddFuel(can);
            Occupy(point, 0.9f);
            return true;
        }

        private static Vector3 RestingPosition(Component prefab, Vector3 ground, Quaternion rotation)
        {
            var box = prefab.GetComponent<BoxCollider>();
            return ground + rotation * (Vector3.up * (box.size.y * 0.5f + 0.008f) - box.center);
        }

        private Vector2 AroundSite(Random rng, int site)
        {
            float radius = Mathf.Lerp(3.2f, plan.Radii[site] - 1.5f, (float)rng.NextDouble());
            float angle = (float)rng.NextDouble() * Mathf.PI * 2;
            return plan.Sites[site] + radius * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }

        private Vector2 OutsideSites(bool roadside)
        {
            if (roadside)
            {
                Vector2[] trail = plan.Trails[random.Next(plan.Trails.Count)];
                int i = random.Next(1, trail.Length);
                Vector2 a = trail[i - 1];
                Vector2 b = trail[i];
                Vector2 verge = Vector2.Perpendicular((b - a).normalized) * (random.Next(2) == 0 ? 1 : -1);
                return Vector2.Lerp(a, b, (float)random.NextDouble()) + verge * 3.5f;
            }

            float radius = plan.Half * 0.77f;
            return new Vector2((float)random.NextDouble() * 2 - 1, (float)random.NextDouble() * 2 - 1) * radius;
        }

        private bool TryGround(Vector2 point, Random rng, out Vector3 ground, out Quaternion rotation)
        {
            ground = scatter.Surface(point);
            rotation = Quaternion.identity;
            foreach (Vector2 other in placed)
            {
                if ((other - point).sqrMagnitude < settings.spacing * settings.spacing)
                    return false;
            }

            if (scatter.Reserved(point, 0.45f) || !NavMesh.SamplePosition(ground, out _, 0.45f, NavMesh.AllAreas) ||
                Physics.CheckSphere(ground + Vector3.up * 0.48f, 0.44f, ~0, QueryTriggerInteraction.Ignore))
                return false;

            Vector3 normal = scatter.Normal(point);
            if (normal.y < 0.965f)
                return false;

            rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, rng.Next(360), 0);
            return true;
        }

        private StageSupplies.MaterialDrop Choose(bool nearSite)
        {
            int total = 0;
            foreach (StageSupplies.MaterialDrop entry in settings.materials)
                total += nearSite ? entry.siteWeight : entry.forestWeight;
            int roll = random.Next(total);
            foreach (StageSupplies.MaterialDrop entry in settings.materials)
            {
                roll -= nearSite ? entry.siteWeight : entry.forestWeight;
                if (roll < 0)
                    return entry;
            }

            throw new InvalidOperationException("Assign positive material weights in Stage Supplies.");
        }
    }
}
