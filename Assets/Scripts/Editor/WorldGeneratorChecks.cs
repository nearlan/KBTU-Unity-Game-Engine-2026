using System;
using System.Collections.Generic;
using RUSH.Enemies.Threats;
using RUSH.Items;
using RUSH.Level;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace RUSH.Editor
{
    public static class WorldGeneratorChecks
    {
        [MenuItem("Tools/RUSH/Check Village Generation")]
        public static void Check()
        {
            if (Application.isBatchMode && !Application.isPlaying)
                UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Stage01_Village.unity");
            var world = UnityEngine.Object.FindAnyObjectByType<WorldGenerator>();
            if (!world || Application.isPlaying)
                throw new InvalidOperationException("Open Stage01_Village in Edit Mode.");

            bool restore = world.Generated;
            int initial = world.ActiveSeed;
            try
            {
                var first = Inspect(world, world.seed);
                foreach (int seed in new[] { 77, 1838, 475717712, 89504 })
                    Inspect(world, seed);
                if (first != Inspect(world, world.seed))
                    throw new InvalidOperationException("Repeated seed changed the world.");

                Debug.Log("Village generation checks passed.", world);
            }
            finally
            {
                if (!restore)
                    world.Clear();
                else if (initial != world.ActiveSeed || !world.Generated)
                    world.Generate(initial);
            }
        }

        private static (int count, int hash) Inspect(WorldGenerator world, int seed)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            world.Generate(seed);
            InspectThreats(world);
            if (!world.ValidatePaths())
                throw new InvalidOperationException($"Broken trail with seed {seed}");

            TerrainData data = world.Ground.terrainData;
            if (data.size.x != world.profile.size || data.size.z != world.profile.size || data.alphamapLayers != 4)
                throw new InvalidOperationException("Unexpected terrain dimensions or layers.");

            int hash = InspectTrails(world, out float steepest);
            InspectSpawns(world);
            if (world.profile.supplies)
                hash = HashCode.Combine(hash, InspectSupplies(world));
            Debug.Log($"Village seed {seed}, {world.InstanceCount} instances, {world.Trails.Count} trails, " +
                      $"max waypoint slope {steepest:F1} degrees, {timer.ElapsedMilliseconds} ms");
            return (world.InstanceCount, hash);
        }

        private static void InspectThreats(WorldGenerator world)
        {
            WorldProfile profile = world.profile;
            foreach (ThreatSettings settings in new[] { profile.ram, profile.watcher, profile.weaver, profile.wormSwarm })
            {
                if (settings == null || !settings.prefab || settings.limit < 1)
                    throw new InvalidOperationException("Missing village threat prefab or spawn limit.");
            }

            foreach (ThreatKind kind in Enum.GetValues(typeof(ThreatKind)))
            {
                if (world.Count(kind) != 0)
                    throw new InvalidOperationException($"Unexpected {kind} in Edit Mode.");
            }
        }

        private static int InspectTrails(WorldGenerator world, out float steepest)
        {
            TerrainData data = world.Ground.terrainData;
            Vector3 origin = world.Ground.transform.position;
            int hash = 0;
            steepest = 0;
            foreach (Vector3[] trail in world.Trails)
            {
                foreach (Vector3 point in trail)
                {
                    hash = HashCode.Combine(hash, point);
                    Vector3 local = point - origin;
                    steepest = Mathf.Max(steepest, data.GetSteepness(local.x / data.size.x, local.z / data.size.z));
                }
            }

            if (steepest >= world.player.slopeLimit)
                throw new InvalidOperationException($"Trail waypoint too steep at seed {world.ActiveSeed}.");

            return hash;
        }

        private static void InspectSpawns(WorldGenerator world)
        {
            float radius = world.player.radius;
            foreach (Transform marker in new List<Transform>(world.EnemySpawns) { world.PlayerSpawn })
            {
                Vector3 foot = marker.position;
                Collider[] overlaps = Physics.OverlapCapsule(foot + Vector3.up * (radius + 0.08f),
                    foot + Vector3.up * (world.player.height - radius), radius, ~0, QueryTriggerInteraction.Ignore);
                foreach (Collider collider in overlaps)
                {
                    if (!collider.transform.IsChildOf(world.player.transform))
                        throw new InvalidOperationException($"Blocked spawn at {marker.name} by {collider.name}");
                }

                if (!NavMesh.SamplePosition(foot, out _, 0.6f, NavMesh.AllAreas))
                    throw new InvalidOperationException($"Off-mesh spawn at {marker.name}");
            }
        }

        private static int InspectSupplies(WorldGenerator world)
        {
            StageSupplies config = world.profile.supplies;
            StageObjective stage = world.Objective;
            Vector3 spawn = world.PlayerSpawn.position;
            if (!stage || !stage.Workbench || stage.Fuel.Count != config.fuelCount ||
                Vector3.Distance(spawn, stage.transform.position) > 8 ||
                Vector3.Distance(spawn, stage.Workbench.transform.position) > 8)
                throw new InvalidOperationException("Missing vehicle, workstation or fuel.");

            var path = new NavMeshPath();
            var sites = new HashSet<Transform>();
            int hash = 0;
            foreach (LargeItem can in stage.Fuel)
            {
                Vector3 pos = can.transform.position;
                if (Vector3.ProjectOnPlane(pos - spawn, Vector3.up).magnitude < config.minimumFuelDistance)
                    throw new InvalidOperationException("Fuel too close to the player spawn.");

                Transform nearest = null;
                foreach (Transform site in world.EnemySpawns)
                {
                    if (!nearest || (pos - site.position).sqrMagnitude < (pos - nearest.position).sqrMagnitude)
                        nearest = site;
                }

                if (!sites.Add(nearest) || !NavMesh.CalculatePath(nearest.position, pos, NavMesh.AllAreas, path) ||
                    path.status != NavMeshPathStatus.PathComplete)
                    throw new InvalidOperationException("Duplicate or unreachable fuel location.");

                hash = HashCode.Combine(hash, pos);
            }

            var pickups = world.Ground.transform.parent.GetComponentsInChildren<ItemPickup>();
            foreach (StageSupplies.MaterialDrop drop in config.materials)
            {
                if (drop.guaranteed && !Array.Exists(pickups, pickup => pickup.Definition == drop.item))
                    throw new InvalidOperationException($"Missing guaranteed supply {drop.item} for seed {world.ActiveSeed}.");
            }

            int nearSites = 0;
            foreach (ItemPickup pickup in pickups)
            {
                if (!pickup.Definition || pickup.Count < 1 || pickup.Count > pickup.Definition.MaxStack ||
                    !NavMesh.SamplePosition(pickup.transform.position, out _, 0.75f, NavMesh.AllAreas))
                    throw new InvalidOperationException($"Invalid material at {pickup.transform.position}.");

                if (pickup.transform.parent.name == "Site materials")
                    nearSites++;
                hash = HashCode.Combine(hash, pickup.transform.position, pickup.Definition.name, pickup.Count);
            }

            if (pickups.Length < config.minPickups || pickups.Length > config.maxPickups ||
                nearSites != Mathf.RoundToInt(config.siteFraction * pickups.Length))
                throw new InvalidOperationException("Incorrect material distribution.");

            Debug.Log($"Seed {world.ActiveSeed}: {stage.Fuel.Count} cans, {nearSites} site and {pickups.Length - nearSites} forest pickups.");
            return hash;
        }
    }
}
