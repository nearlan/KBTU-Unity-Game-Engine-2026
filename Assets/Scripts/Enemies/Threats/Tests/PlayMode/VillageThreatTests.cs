#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RUSH.Enemies.Threats.Tests
{
    public class VillageThreatTests
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private static readonly int[] Seeds = { 428591, 77, 1838 };
        private static readonly ThreatKind[] Kinds = (ThreatKind[])System.Enum.GetValues(typeof(ThreatKind));

        private IThreatWorld world;
        private SerializedObject generator;
        private SerializedObject settings;
        private Object original;
        private Object clone;
        private float speed;

        internal static IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/Scenes/Stage01_Village.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
        }

        internal static MonoBehaviour[] Behaviours() => Object.FindObjectsByType<MonoBehaviour>();

        internal static IThreatWorld World => Behaviours().OfType<IThreatWorld>().Single();

        internal static T Get<T>(object source, string property) =>
            (T)source.GetType().GetProperty(property).GetValue(source);

        internal static IThreatTrap Deploy(IThreat weaver, Vector3 position)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/Threats/WebTrap.prefab");
            Transform parent = ((Component)weaver).transform.parent;
            var trap = Object.Instantiate(prefab, position, Quaternion.identity, parent).GetComponent<IThreatTrap>();
            trap.GetType().GetMethod("Deploy").Invoke(trap, new object[] { weaver });
            return trap;
        }

        internal static NavMeshData BuildNavMesh(Vector3 surface, Vector3 size)
        {
            var sources = new List<NavMeshBuildSource>
            {
                new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.Box,
                    size = size,
                    transform = Matrix4x4.TRS(surface - Vector3.up * (size.y * 0.5f), Quaternion.identity, Vector3.one)
                }
            };
            return NavMeshBuilder.BuildNavMeshData(NavMesh.GetSettingsByIndex(0), sources,
                new Bounds(surface, size + Vector3.one * 5), Vector3.zero, Quaternion.identity);
        }

        [UnitySetUp]
        public IEnumerator Setup()
        {
            speed = Time.timeScale;
            yield return Load();
            Time.timeScale = 1;
            world = World;
            generator = new SerializedObject((MonoBehaviour)world);
            original = generator.FindProperty("profile").objectReferenceValue;
            clone = Object.Instantiate(original);
            settings = new SerializedObject(clone);
            Assign(clone);
            world.Clear();
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            Time.timeScale = speed;
            if (world != null && (Object)world)
            {
                world.Clear();
                if (original)
                    Assign(original);
            }

            if (clone)
                Object.Destroy(clone);
            yield return null;
        }

        private void Assign(Object profile)
        {
            generator.Update();
            generator.FindProperty("profile").objectReferenceValue = profile;
            generator.ApplyModifiedPropertiesWithoutUndo();
        }

        private static string Field(ThreatKind kind)
        {
            string name = kind.ToString();
            return char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        private float Setting(ThreatKind kind, string name) => settings.FindProperty(Field(kind) + "." + name).floatValue;

        private void SetSetting(ThreatKind kind, string name, float value)
        {
            settings.Update();
            settings.FindProperty(Field(kind) + "." + name).floatValue = value;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private void SetLimit(ThreatKind kind, int limit)
        {
            settings.Update();
            settings.FindProperty(Field(kind) + ".limit").intValue = limit;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private void SetLimits(int limit)
        {
            foreach (ThreatKind kind in Kinds)
                SetLimit(kind, limit);
        }

        private void AssertCounts(int seed, params ThreatKind[] missing)
        {
            foreach (ThreatKind kind in Kinds)
                Assert.AreEqual(missing.Contains(kind) ? 0 : 1, world.Count(kind),
                    $"Seed {seed}, {kind}. {string.Join(", ", world.SkipReasons)}");
        }

        private static float Flat(Vector3 a, Vector3 b) => Vector3.ProjectOnPlane(a - b, Vector3.up).magnitude;

        private static Component Locate(ThreatKind kind) => kind == ThreatKind.WormSwarm
            ? (Component)Behaviours().OfType<IWormSwarm>().Single()
            : (Component)Behaviours().OfType<IThreat>().Single(t => t.Kind == kind);

        private static int SwarmObjects() =>
            Resources.FindObjectsOfTypeAll<GameObject>().Count(o => o && o.name == "WormSwarmCollisionProbe") +
            Resources.FindObjectsOfTypeAll<Mesh>().Count(o => o && o.name == "WormSwarm") +
            Resources.FindObjectsOfTypeAll<Texture2D>().Count(o => o && o.name == "WormSwarmPalette");

        private Transform Obstacles => Get<Terrain>(world, "Ground").transform.parent.Find("Obstacles");

        private static void AssertFar(Vector3 a, Vector3 b, float distance, string label) =>
            Assert.GreaterOrEqual(Flat(a, b), distance - 0.01f, label);

        private void CheckPlacement(int seed)
        {
            Physics.SyncTransforms();
            Vector3 spawn = Get<Transform>(world, "PlayerSpawn").position;
            var objective = Get<Component>(world, "Objective");
            Assert.IsTrue(objective, "Missing vehicle");
            Vector3[] fuel = Get<IEnumerable>(objective, "Fuel").Cast<Component>().Select(c => c.transform.position).ToArray();
            Assert.IsNotEmpty(fuel);
            var terrain = Get<Terrain>(world, "Ground");
            Transform obstacles = Obstacles;
            Vector3[] anchors = Get<IReadOnlyList<Transform>>(world, "EnemySpawns").Select(t => t.position)
                .Concat(Get<IReadOnlyList<Vector3[]>>(world, "Trails").SelectMany(t => t)).ToArray();
            var path = new NavMeshPath();
            Assert.AreEqual(Kinds.Length, world.ThreatPositions.Count);

            foreach (ThreatKind kind in Kinds)
            {
                string label = $"Seed {seed}, {kind}";
                Vector3 actual = Locate(kind).transform.position;
                Vector3 position = world.ThreatPositions.OrderBy(p => Flat(p, actual)).First();
                Assert.Less(Flat(position, actual), 0.3f, label);
                AssertFar(position, spawn, Setting(kind, "playerDistance"), label + " near player");
                AssertFar(position, objective.transform.position, Setting(kind, "objectiveDistance"), label + " near car");
                foreach (Vector3 can in fuel)
                    AssertFar(position, can, Setting(kind, "fuelDistance"), label + " near fuel");
                foreach (Vector3 zombie in world.ZombiePositions)
                    AssertFar(position, zombie, Setting(kind, "zombieDistance"), label + " near zombie");
                foreach (Vector3 other in world.ThreatPositions)
                {
                    if (other != position)
                        AssertFar(position, other, Setting(kind, "threatDistance"), label + " near threat");
                }

                float radius = Setting(kind, "radius");
                float height = Setting(kind, "height");
                Assert.IsTrue(NavMesh.SamplePosition(position, out NavMeshHit hit, 1, NavMesh.AllAreas), label + " off NavMesh");
                Assert.IsTrue(NavMesh.FindClosestEdge(hit.position, out NavMeshHit edge, NavMesh.AllAreas), label);
                Assert.GreaterOrEqual(edge.distance, radius - 0.05f, label + " near NavMesh edge");
                for (int i = 0; i <= 8; i++)
                {
                    Vector3 offset = i == 8 ? Vector3.zero : Quaternion.Euler(0, 45 * i, 0) * Vector3.right * radius;
                    Vector3 local = position + offset - terrain.transform.position;
                    Vector3 size = terrain.terrainData.size;
                    Assert.LessOrEqual(terrain.terrainData.GetSteepness(local.x / size.x, local.z / size.z),
                        Setting(kind, "maxSlope") + 0.5f, label + " on steep ground");
                }

                Collider[] blockers = Physics.OverlapBox(position + Vector3.up * (height * 0.5f),
                    new Vector3(radius, height * 0.5f, radius), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                Assert.IsFalse(blockers.Any(c => c.transform.IsChildOf(obstacles)), label + " overlaps an obstacle");
                Vector3 anchor = anchors.Where(a => Flat(a, position) > 1).OrderBy(a => Flat(a, position)).First();
                Assert.IsTrue(NavMesh.SamplePosition(anchor, out NavMeshHit start, 1, NavMesh.AllAreas), label);
                Assert.IsTrue(NavMesh.CalculatePath(start.position, hit.position, NavMesh.AllAreas, path), label);
                Assert.AreEqual(NavMeshPathStatus.PathComplete, path.status, label + " unreachable");
            }
        }

        private const float GroundTolerance = 0.001f;

        private static void AssertAboveGround(Terrain terrain, Vector3 point, float radius, int index)
        {
            float ground = terrain.transform.position.y + terrain.SampleHeight(point);
            Assert.GreaterOrEqual(point.y - radius, ground - GroundTolerance, $"Buried swarm point {index}");
        }

        [UnityTest]
        public IEnumerator SwarmClearsUphillSegmentsBeforePhysics()
        {
            var prefab = settings.FindProperty("wormSwarm.prefab").objectReferenceValue as GameObject;
            var swarm = Get<WormSwarmSettings>(prefab.GetComponent<IWormSwarm>(), "Settings");
            var data = new TerrainData { heightmapResolution = 33, size = new Vector3(32, 8, 32) };
            var heights = new float[33, 33];
            for (int z = 0; z <= 32; z++)
            {
                for (int x = 0; x <= 32; x++)
                    heights[z, x] = 0.1f + x * Mathf.Tan(8 * Mathf.Deg2Rad) / data.size.y;
            }

            data.SetHeights(0, 0, heights);
            GameObject slope = Terrain.CreateTerrainGameObject(data);
            try
            {
                slope.transform.position = new Vector3(1500, 120, 1500);
                var terrain = slope.GetComponent<Terrain>();
                Vector3 center = slope.transform.position + new Vector3(16, 0, 16);
                center.y += terrain.SampleHeight(center);
                using var body = new WormSimulation(swarm);
                body.Spawn(Vector3.zero, swarm.spawnRadius, swarm.seed);
                var spawner = world.GetType().Assembly.GetType("RUSH.Level.ThreatSpawner", true);
                MethodInfo method = spawner.GetMethod("SwarmHeight", BindingFlags.Static | BindingFlags.NonPublic);
                float y = (float)method.Invoke(null, new object[] { terrain, center, body });
                Assert.Greater(y, center.y + GroundTolerance, "Slope must require lifting the spawn plane");
                center.y = y;
                body.Spawn(center, swarm.spawnRadius, swarm.seed);
                Assert.Zero(body.Time);
                for (int i = 0; i < body.PointCount; i++)
                    AssertAboveGround(terrain, body.Positions[i], body.Radii[i], i);
            }
            finally
            {
                Object.Destroy(slope);
                Object.Destroy(data);
            }

            yield return null;
        }

        private void CheckSwarmBodies(int seed, WormSimulation simulation)
        {
            Assert.Zero(simulation.Time, "Check initial placement before physics can displace segments");
            Transform obstacles = Obstacles;
            var terrain = Get<Terrain>(world, "Ground");
            for (int i = 0; i < simulation.PointCount; i++)
            {
                Vector3 point = simulation.Positions[i];
                AssertAboveGround(terrain, point, simulation.Radii[i], i);
                Vector3 surface = point;
                surface.y = terrain.transform.position.y + terrain.SampleHeight(point);
                Assert.IsTrue(NavMesh.SamplePosition(surface, out _, 1, NavMesh.AllAreas),
                    $"Seed {seed}, swarm point {i} off NavMesh");
                Collider[] overlaps = Physics.OverlapSphere(point, simulation.Radii[i] * 0.8f, ~0, QueryTriggerInteraction.Ignore);
                Assert.IsFalse(overlaps.Any(c => c.transform.IsChildOf(obstacles)),
                    $"Seed {seed}, swarm point {i} inside an obstacle");
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator PlacementAndCleanup([ValueSource(nameof(Seeds))] int seed)
        {
            int baseline = SwarmObjects();
            SetLimits(1);
            Time.timeScale = 0;
            world.Regenerate(seed);
            AssertCounts(seed);
            CheckPlacement(seed);
            Vector3[] threats = world.ThreatPositions.ToArray();
            Vector3[] zombies = world.ZombiePositions.ToArray();
            yield return null;

            Debug.Log($"Seed {seed}: ram={world.Count(ThreatKind.Ram)}, watcher={world.Count(ThreatKind.Watcher)}, " +
                $"weaver={world.Count(ThreatKind.Weaver)}, swarm={world.Count(ThreatKind.WormSwarm)}, " +
                $"zombies={world.ZombieCount}, skips={string.Join(", ", world.SkipReasons)}");
            Assert.AreEqual(18, zombies.Length, $"Seed {seed}: expected six sites with three zombies each");
            Assert.AreEqual(18, world.ZombieCount, $"Seed {seed}: missing live zombies");
            Assert.IsEmpty(world.SkipReasons);
            Assert.AreEqual(1, world.ActiveSwarmSimulations);
            Assert.IsTrue(world.SwarmTarget && world.SwarmTarget.CompareTag("Player"));
            WormSimulation simulation = ((IWormSwarm)Locate(ThreatKind.WormSwarm)).Simulation;
            Assert.IsFalse(simulation.IsDisposed);
            CheckSwarmBodies(seed, simulation);
            Time.timeScale = 1;
            int spawned = SwarmObjects();
            Assert.Greater(spawned, baseline);

            Transform player = GameObject.FindWithTag("Player").transform;
            var slow = player.GetComponent<IThreatSlowable>();
            var weaver = (IThreat)Locate(ThreatKind.Weaver);
            weaver.SetTarget(player);
            IThreatTrap trap = Deploy(weaver, player.position);
            float end = Time.realtimeSinceStartup + 8;
            while (slow.SpeedMultiplier >= 1f && Time.realtimeSinceStartup < end)
                yield return null;
            Assert.Less(slow.SpeedMultiplier, 1f, "Slow must be active before regeneration");

            world.Regenerate(seed);
            Assert.AreEqual(1f, slow.SpeedMultiplier, "Regeneration kept the slow");
            CollectionAssert.AreEqual(threats, world.ThreatPositions);
            CollectionAssert.AreEqual(zombies, world.ZombiePositions);
            yield return null;
            yield return null;
            Assert.IsFalse((Object)trap, "Trap survived regeneration");
            Assert.IsFalse((Object)weaver, "Old monster survived regeneration");
            Assert.IsTrue(simulation.IsDisposed);
            Assert.IsFalse(simulation.Positions.IsCreated);
            Assert.AreEqual(spawned, SwarmObjects(), "Swarm resources leaked on regeneration");
            Assert.AreEqual(1, world.ActiveSwarmSimulations);
            AssertCounts(seed);

            simulation = ((IWormSwarm)Locate(ThreatKind.WormSwarm)).Simulation;
            world.Clear();
            yield return null;
            yield return null;
            Assert.IsTrue(simulation.IsDisposed);
            Assert.IsFalse(simulation.Positions.IsCreated);
            Assert.AreEqual(baseline, SwarmObjects(), "Swarm resources leaked on clear");
            Assert.AreEqual(0, world.ActiveSwarmSimulations);
            Assert.IsFalse(Behaviours().Any(m => m is IThreat || m is IThreatTrap || m is IWormSwarm));
            Assert.AreEqual(1f, slow.SpeedMultiplier);

            SetLimits(0);
            world.Regenerate(seed);
            CollectionAssert.AreEqual(zombies, world.ZombiePositions);
            Assert.IsEmpty(world.ThreatPositions);
            Assert.IsEmpty(world.SkipReasons);
            AssertCounts(seed, Kinds);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator EachKindCanBeDisabled()
        {
            foreach (ThreatKind disabled in Kinds)
            {
                SetLimits(1);
                SetLimit(disabled, 0);
                world.Regenerate(77);
                AssertCounts(77, disabled);
                Assert.IsNotEmpty(world.ZombiePositions);
                yield return null;
            }

            SetLimits(1);
            settings.Update();
            settings.FindProperty("zombie").objectReferenceValue = null;
            settings.ApplyModifiedPropertiesWithoutUndo();
            world.Regenerate(77);
            Assert.AreEqual(0, world.ZombieCount);
            AssertCounts(77);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ShortageSkipsOnlyUnplaceableKinds()
        {
            SetLimits(1);
            SetSetting(ThreatKind.Ram, "playerDistance", 5000);
            SetSetting(ThreatKind.Watcher, "radius", 300);
            world.Regenerate(77);
            AssertCounts(77, ThreatKind.Ram, ThreatKind.Watcher);
            Assert.AreEqual(2, world.SkipReasons.Count);
            Assert.IsTrue(world.SkipReasons.Any(r => r.StartsWith("Ram:")));
            Assert.IsTrue(world.SkipReasons.Any(r => r.StartsWith("Watcher:") && r.Contains("near NavMesh edge")));
            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator IsolatedNavMeshIsUnreachable()
        {
            SetLimits(1);
            world.Regenerate(77);
            var island = new Vector3(1500, 120, 1500);
            NavMeshData data = BuildNavMesh(island, new Vector3(20, 1, 20));
            NavMeshDataInstance instance = NavMesh.AddNavMeshData(data);
            try
            {
                Assert.IsTrue(NavMesh.SamplePosition(island, out NavMeshHit isolated, 1, NavMesh.AllAreas));
                Assert.IsTrue(NavMesh.SamplePosition(world.ThreatPositions[0], out NavMeshHit placed, 1, NavMesh.AllAreas));
                object spawner = world.GetType().GetField("threats", Hidden).GetValue(world);
                MethodInfo reachable = spawner.GetType().GetMethod("IsReachable", Hidden);
                Assert.IsTrue((bool)reachable.Invoke(spawner, new object[] { placed.position }));
                Assert.IsFalse((bool)reachable.Invoke(spawner, new object[] { isolated.position }));
            }
            finally
            {
                instance.Remove();
                Object.Destroy(data);
            }

            yield return null;
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator ManualSwarmCountsTowardsLimit()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Enemies/WormSwarm/WormSwarm.prefab");
            GameObject manual = Object.Instantiate(prefab, new Vector3(1500, 120, 1500), Quaternion.identity);
            try
            {
                SetLimits(1);
                world.Regenerate(77);
                AssertCounts(77);
                Assert.AreEqual(1, Behaviours().OfType<IWormSwarm>().Count());
                Assert.AreEqual(3, world.ThreatPositions.Count);
            }
            finally
            {
                Object.Destroy(manual);
            }

            yield return null;
        }
    }
}
#endif
