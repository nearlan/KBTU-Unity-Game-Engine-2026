using System;
using System.Collections.Generic;
using RUSH.Enemies.Common;
using RUSH.Enemies.Threats;
using RUSH.Enemies.WormSwarm.Gameplay;
using RUSH.Saving;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RUSH.Level
{
    [ExecuteAlways, DefaultExecutionOrder(-1000)]
    public sealed class WorldGenerator : MonoBehaviour, IThreatWorld
    {
        public WorldProfile profile;
        public CharacterController player;
        public int seed = 428591;
        public bool randomizeOnPlay;
        [Tooltip("Build the temporary preview automatically when this scene opens.")]
        public bool preview = true;
        [Header("Generated layers")]
        public bool buildingsAndProps = true;
        public bool forest = true;
        public bool rocks = true;
        public bool vegetation = true;
        [Tooltip("Local XZ rectangles kept free of scattered trees, rocks and vegetation.")]
        public Bounds[] keepClear = Array.Empty<Bounds>();

        public Transform PlayerSpawn { get; private set; }
        public StageObjective Objective { get; private set; }
        public IReadOnlyList<Transform> EnemySpawns => enemySpawns;
        public IReadOnlyList<Vector3[]> Trails => trails;
        public int ActiveSeed { get; private set; }
        public int InstanceCount => batches?.Count ?? 0;
        public Terrain Ground { get; private set; }
        public bool Generated => root != null;
        public IReadOnlyList<Vector3> ZombiePositions => zombiePositions;
        public IReadOnlyList<Vector3> ThreatPositions => threats?.Positions ?? Array.Empty<Vector3>();
        internal IReadOnlyList<Enemy> Zombies => zombies;
        internal IReadOnlyList<Monster> Monsters => threats?.Monsters ?? Array.Empty<Monster>();
        internal IReadOnlyList<WormSwarmController> Swarms => threats?.Swarms ?? Array.Empty<WormSwarmController>();
        public IReadOnlyList<string> SkipReasons => threats?.SkipReasons ?? Array.Empty<string>();

        public int ZombieCount
        {
            get
            {
                int count = 0;
                foreach (Enemy zombie in zombies)
                {
                    if (zombie && !zombie.IsDead)
                        count++;
                }

                return count;
            }
        }

        public int ActiveSwarmSimulations
        {
            get
            {
                int count = 0;
                foreach (WormSwarmController swarm in ThreatSpawner.ActiveSwarms())
                {
                    if (swarm.IsSpawned)
                        count++;
                }

                return count;
            }
        }

        public Transform SwarmTarget
        {
            get
            {
                foreach (WormSwarmController swarm in ThreatSpawner.ActiveSwarms())
                {
                    if (swarm.Target)
                        return swarm.Target;
                }

                return null;
            }
        }

        private readonly List<Transform> enemySpawns = new();
        private readonly List<Vector3[]> trails = new();
        private readonly List<Enemy> zombies = new();
        private readonly List<Vector3> zombiePositions = new();
        private GameObject root;
        private TerrainData data;
        private ForestBatches batches;
        private NavMeshData navData;
        private NavMeshDataInstance navInstance;
        private ThreatSpawner threats;

        public static event Action<WorldGenerator> EditModeEnabled;

        private void OnEnable()
        {
            if (Application.IsPlaying(gameObject))
                Generate(StartingSeed());
            else
                EditModeEnabled?.Invoke(this);
        }

        private int StartingSeed()
        {
            SaveData save = SaveSystem.Pending;
            if (save != null && save.scene == gameObject.scene.name)
                return save.seed;

            return randomizeOnPlay ? Guid.NewGuid().GetHashCode() : seed;
        }

        private void OnDisable() => Clear();

        public void Clear()
        {
            if (batches != null)
                RenderPipelineManager.beginCameraRendering -= batches.Draw;
            batches = null;
            if (navInstance.valid)
                navInstance.Remove();
            if (root)
                root.SetActive(false);
            Release(root);
            Release(data);
            Release(navData);
            root = null;
            data = null;
            navData = null;
            Ground = null;
            PlayerSpawn = null;
            Objective = null;
            threats = null;
            enemySpawns.Clear();
            trails.Clear();
            zombies.Clear();
            zombiePositions.Clear();
        }

        private void Release(UnityEngine.Object obj)
        {
            if (!obj)
                return;

            if (Application.IsPlaying(gameObject))
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        public void Regenerate(int worldSeed) => Generate(worldSeed);

        public int Count(ThreatKind kind) => kind == ThreatKind.WormSwarm
            ? ThreatSpawner.ActiveSwarms().Count
            : threats?.Count(kind) ?? 0;

        public void Generate(int worldSeed)
        {
            if (!profile)
                throw new InvalidOperationException("Assign a World Profile first.");

            Clear();
            ActiveSeed = worldSeed;
            try
            {
                Build(worldSeed);
            }
            catch
            {
                Clear();
                throw;
            }
        }

        private void Build(int worldSeed)
        {
            bool playing = Application.IsPlaying(gameObject);
            var plan = new WorldLayout(profile, worldSeed);
            Vector3 center = transform.position;
            root = new GameObject($"Generated Village [{worldSeed}]");
            SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            root.transform.position = center;
            if (!playing)
                root.hideFlags = HideFlags.DontSave;

            CreateTerrain(plan);
            Transform blockers = Child("Obstacles", root.transform);
            Transform spawns = Child("Spawns", root.transform);
            AddBorders(blockers, plan.Half);
            var scatter = new WorldScatter(profile, plan, Ground, Child("Forest colliders", blockers), center, keepClear);
            foreach (Vector2[] trail in plan.Trails)
                trails.Add(Array.ConvertAll(trail, scatter.Surface));
            BuildSites(plan, scatter, spawns, blockers, worldSeed);

            if (forest)
                scatter.Forest(worldSeed);
            if (rocks)
                scatter.Rocks(worldSeed);
            Physics.SyncTransforms();
            Bake(blockers, center);
            if (Objective)
            {
                new LootGenerator(plan, scatter, profile.supplies, Objective, Child("Loot", root.transform), worldSeed).Populate();
                Physics.SyncTransforms();
            }

            if (playing)
                SpawnEnemies(worldSeed);
            if (vegetation)
                scatter.Vegetation(worldSeed);
            batches = scatter.Batches;
            RenderPipelineManager.beginCameraRendering += batches.Draw;
            if (playing && player)
                PlacePlayer();
        }

        private void CreateTerrain(WorldLayout plan)
        {
            data = new TerrainData { name = "Village heights", hideFlags = HideFlags.DontSave };
            plan.Sculpt(data);
            GameObject ground = Terrain.CreateTerrainGameObject(data);
            ground.name = "Terrain";
            ground.transform.SetParent(root.transform, false);
            ground.transform.localPosition = new Vector3(-plan.Half, WorldLayout.Bottom, -plan.Half);
            Ground = ground.GetComponent<Terrain>();
            Ground.materialTemplate = profile.terrainMaterial;
            Ground.drawInstanced = false;
            Ground.basemapDistance = 155;
            Ground.heightmapPixelError = 3;
            Ground.Flush();
        }

        private void BuildSites(WorldLayout plan, WorldScatter scatter, Transform spawns, Transform blockers, int worldSeed)
        {
            var sites = new VillageSites(profile, worldSeed);
            for (int i = 0; i < plan.Sites.Length; i++)
            {
                var site = (WorldLayout.Site)i;
                bool isStart = site == WorldLayout.Site.Trailhead;
                Transform marker = Child(isStart ? "Player" : "Enemy - " + site, spawns);
                marker.position = scatter.Surface(plan.Sites[i]);
                if (isStart)
                    PlayerSpawn = marker;
                else
                    enemySpawns.Add(marker);

                bool hasObjective = isStart && profile.supplies;
                if (!buildingsAndProps && !hasObjective)
                    continue;

                Transform group = Child(site.ToString(), blockers);
                group.position = marker.position;
                if (hasObjective)
                    Objective = sites.StartArea(group, player);
                if (buildingsAndProps)
                    sites.Dress(site, group);
            }
        }

        private void SpawnEnemies(int worldSeed)
        {
            Transform enemies = Child("Enemies", root.transform);
            SpawnZombies(enemies, worldSeed);
            threats = new ThreatSpawner(this, enemies, worldSeed);
            threats.Populate();
        }

        private void PlacePlayer()
        {
            bool wasEnabled = player.enabled;
            player.enabled = false;
            player.transform.SetPositionAndRotation(PlayerSpawn.position + Vector3.up * 0.12f, Quaternion.identity);
            player.enabled = wasEnabled;
        }

        private static Transform Child(string label, Transform parent)
        {
            Transform child = new GameObject(label).transform;
            child.SetParent(parent, false);
            return child;
        }

        private void SpawnZombies(Transform parent, int worldSeed)
        {
            if (!profile.zombie)
                return;

            var random = new System.Random(worldSeed ^ 52817);
            foreach (Transform marker in enemySpawns)
            {
                for (int i = 0; i < profile.zombiesPerSite; i++)
                {
                    float angle = (float)random.NextDouble() * Mathf.PI * 2;
                    float distance = 1.5f + (float)random.NextDouble() * profile.zombieSpread;
                    Vector3 point = marker.position + new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * distance;
                    Quaternion facing = Quaternion.Euler(0, random.Next(360), 0);
                    if (!NavMesh.SamplePosition(point, out NavMeshHit hit, 2, NavMesh.AllAreas))
                        continue;

                    Enemy zombie = Instantiate(profile.zombie, hit.position, facing, parent);
                    zombie.name = $"Zombie - {marker.name[8..]}";
                    zombies.Add(zombie);
                    zombiePositions.Add(hit.position);
                }
            }
        }

        private static void AddBorders(Transform parent, float half)
        {
            for (int i = 0; i < 4; i++)
            {
                Transform wall = Child("Map edge", parent);
                wall.localRotation = Quaternion.Euler(0, 90 * i, 0);
                wall.localPosition = wall.forward * (half - 3);
                wall.gameObject.AddComponent<BoxCollider>().size = new Vector3(2 * half, 104, 2);
            }
        }

        private void Bake(Transform blockers, Vector3 center)
        {
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>
            {
                new() { root = blockers, overrideArea = true, area = NavMesh.GetAreaFromName("Not Walkable") }
            };
            NavMeshBuilder.CollectSources(root.transform, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.25f;
            var bounds = new Bounds(center, new Vector3(profile.size, 100, profile.size));
            navData = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (!navData)
                throw new InvalidOperationException("Could not bake village navigation.");

            navInstance = NavMesh.AddNavMeshData(navData);
            if (!navInstance.valid)
                throw new InvalidOperationException("Could not register village navigation.");
        }

        public bool ValidatePaths()
        {
            if (!navInstance.valid || !PlayerSpawn || enemySpawns.Count != 6 || trails.Count == 0)
                return false;

            var path = new NavMeshPath();
            foreach (Vector3[] trail in trails)
            {
                if (!IsWalkable(trail, path))
                    return false;
            }

            HashSet<Vector3> reachable = ReachableFrom(PlayerSpawn.position);
            foreach (Transform spawn in enemySpawns)
            {
                if (!reachable.Contains(spawn.position))
                    return false;
            }

            return true;
        }

        private static bool IsWalkable(Vector3[] trail, NavMeshPath path)
        {
            if (!NavMesh.SamplePosition(trail[0], out NavMeshHit previous, 1, NavMesh.AllAreas))
                return false;

            for (int i = 1; i < trail.Length; i++)
            {
                if (!NavMesh.SamplePosition(trail[i], out NavMeshHit next, 1, NavMesh.AllAreas) ||
                    !IsConnected(previous.position, next.position, path) ||
                    !IsConnected(next.position, previous.position, path))
                    return false;

                previous = next;
            }

            return true;
        }

        private static bool IsConnected(Vector3 from, Vector3 to, NavMeshPath path) =>
            NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;

        private HashSet<Vector3> ReachableFrom(Vector3 start)
        {
            var reachable = new HashSet<Vector3> { start };
            int count;
            do
            {
                count = reachable.Count;
                foreach (Vector3[] trail in trails)
                {
                    if (reachable.Contains(trail[0]))
                        reachable.Add(trail[^1]);
                    if (reachable.Contains(trail[^1]))
                        reachable.Add(trail[0]);
                }
            } while (count != reachable.Count);

            return reachable;
        }

        private void OnDrawGizmosSelected()
        {
            if (!profile)
                return;

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position, new Vector3(profile.size, 1, profile.size));
            foreach (Bounds box in keepClear)
                Gizmos.DrawWireCube(transform.position + box.center, box.size);
            if (!PlayerSpawn)
                return;

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(PlayerSpawn.position, 2);
            Gizmos.color = Color.red;
            foreach (Transform point in enemySpawns)
                Gizmos.DrawWireSphere(point.position, 2);
            Gizmos.color = Color.cyan;
            foreach (Vector3[] road in trails)
            {
                foreach (Vector3 point in road)
                    Gizmos.DrawWireSphere(point, 0.6f);
            }
        }
    }
}
