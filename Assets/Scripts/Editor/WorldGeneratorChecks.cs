using System;
using System.Collections.Generic;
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
            if (!world || Application.isPlaying) throw new InvalidOperationException("Open Stage01_Village in Edit Mode.");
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
                if (!restore) world.Clear();
                else if (initial != world.ActiveSeed || !world.Generated) world.Generate(initial);
            }
        }

        static (int count, int hash) Inspect(WorldGenerator world, int seed)
        {
            var timer = System.Diagnostics.Stopwatch.StartNew();
            world.Generate(seed);
            if (!world.ValidatePaths()) throw new InvalidOperationException($"Broken trail with seed {seed}");
            var terrain = world.Ground;
            var data = terrain.terrainData;
            if (data.size.x != world.profile.size || data.size.z != world.profile.size || data.alphamapLayers != 4)
                throw new InvalidOperationException("Unexpected terrain dimensions or layers.");

            int hash = 0;
            float steepest = 0;
            foreach (var trail in world.Trails)
                foreach (var pos in trail)
                {
                    hash = HashCode.Combine(hash, pos);
                    Vector3 local = pos - terrain.transform.position;
                    steepest = Mathf.Max(steepest, data.GetSteepness(local.x / data.size.x, local.z / data.size.z));
                }
            if (steepest >= world.player.slopeLimit)
                throw new InvalidOperationException($"Trail waypoint too steep at seed {seed}.");
            var markers = new List<Transform>(world.EnemySpawns) { world.PlayerSpawn };
            foreach (var marker in markers)
            {
                Vector3 foot = marker.position;
                float r = world.player.radius;
                var overlaps = Physics.OverlapCapsule(foot + Vector3.up * (r + .08f),
                    foot + Vector3.up * (world.player.height - r), r, ~0, QueryTriggerInteraction.Ignore);
                foreach (var collider in overlaps)
                    if (!collider.transform.IsChildOf(world.player.transform))
                        throw new InvalidOperationException($"Blocked spawn at {marker.name} by {collider.name}");
                if (!NavMesh.SamplePosition(foot, out _, .6f, NavMesh.AllAreas))
                    throw new InvalidOperationException($"Off-mesh spawn at {marker.name}");
            }
            Debug.Log($"Village seed {seed}, {world.InstanceCount} instances, {world.Trails.Count} trails, " +
                      $"max waypoint slope {steepest:F1} degrees, {timer.ElapsedMilliseconds} ms");
            return (world.InstanceCount, hash);
        }
    }
}
