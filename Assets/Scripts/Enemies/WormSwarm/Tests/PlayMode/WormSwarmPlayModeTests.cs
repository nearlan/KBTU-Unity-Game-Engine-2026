using System.Collections;
using RUSH.Enemies.WormSwarm.Runtime.AI;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RUSH.Enemies.WormSwarm.Tests.PlayMode
{
    public class WormSwarmPlayModeTests
    {
        private const string ScenePath = "Assets/Scenes/Tests/WormSwarmTest.unity";
        private const string ProbeName = "WormSwarmCollisionProbe";
        private const string PaletteName = "WormSwarmPalette";
        private const string CrawlClipName = "S_Worm_Loop_Crawl";
        private const string DeathClipName = "S_Worm_Death_01";
        private const float FloorTolerance = 0.02f;
        private const float ArenaHalfSize = 30f;
        private const float MaxSegmentError = 0.35f;

        private static readonly Vector2Int[] Configurations =
        {
            new(1, 8), new(20, 8), new(50, 12), new(100, 12), new(250, 12), new(500, 12)
        };

        private IWormSwarm swarm;
        private GameObject player;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
#if UNITY_EDITOR
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
#else
            Assert.Ignore("The worm swarm test scene is loaded through the editor.");
#endif
            yield return null;
            yield return null;

            swarm = FindSwarm();
            player = GameObject.FindWithTag("Player");
            Assert.NotNull(swarm, "The test scene has no worm swarm.");
            Assert.NotNull(player, "The test scene has no player.");
            Assert.IsTrue(swarm.IsSpawned);
        }

        [UnityTest]
        public IEnumerator Scene_SpawnsSwarmThatSettlesOnTheFloor()
        {
            WormSimulation simulation = swarm.Simulation;
            Assert.AreEqual(simulation.Settings.wormCount, simulation.AliveCount);

            yield return WaitSeconds(3f);

            AssertBodies(simulation);
            Assert.Greater(simulation.Stats.MeshTriangles, 0);
            Assert.AreEqual(SwarmState.Idle, swarm.State, "The player is outside the detection radius.");
        }

        [UnityTest]
        public IEnumerator Swarm_ChasesAndAttacksPlayer()
        {
            MovePlayer(new Vector3(0f, 0.1f, 12f));
            bool chased = false;
            float end = Time.time + 30f;

            while (Time.time < end && swarm.Attacks == 0)
            {
                chased |= swarm.State == SwarmState.Chasing;
                yield return null;
            }

            Assert.IsTrue(chased, "The swarm never entered the chasing state.");
            Assert.Greater(swarm.Attacks, 0, "The swarm never damaged the player.");
            Assert.Greater(swarm.LastAttackDamage, 0f);
            AssertBodies(swarm.Simulation);
        }

        [UnityTest]
        public IEnumerator Shooting_KillsWormsUntilColonyDies()
        {
            yield return WaitSeconds(1f);
            WormSimulation simulation = swarm.Simulation;
            int total = simulation.AliveCount;

            Ray miss = new(new Vector3(0f, 50f, -29f), Vector3.up);
            Assert.IsFalse(swarm.Shoot(miss, 100f, 1000f));

            Ray single = HeadRay(simulation, FirstAlive(simulation));
            Assert.IsTrue(swarm.Shoot(single, 10f, 1000f));
            Assert.AreEqual(total - 1, simulation.AliveCount);

            yield return null;
            int triangles = simulation.Stats.MeshTriangles;

            for (int attempt = 0; attempt < total * 4 && simulation.AliveCount > 0; attempt++)
                swarm.Shoot(HeadRay(simulation, FirstAlive(simulation)), 10f, 1000f);

            Assert.AreEqual(0, simulation.AliveCount);
            Assert.IsTrue(swarm.IsDead);
            Assert.GreaterOrEqual(swarm.Hits, total);

            yield return null;
            yield return null;

            Assert.AreEqual(SwarmState.Dead, swarm.State);
            Assert.Greater(triangles, 0);
            Assert.AreEqual(0, simulation.Stats.MeshTriangles);
        }

        [UnityTest]
        public IEnumerator Audio_PlaysCrawlLoopAndDeathSound()
        {
            yield return WaitSeconds(1.5f);
            Transform root = ((Component)swarm).transform;
            Assert.Greater(CountPlaying(root, CrawlClipName), 0, "No crawl emitter is playing.");
            Assert.AreEqual(0, CountPlaying(root, DeathClipName));

            WormSimulation simulation = swarm.Simulation;
            Assert.IsTrue(swarm.Shoot(HeadRay(simulation, FirstAlive(simulation)), 10f, 1000f));
            yield return null;

            Assert.AreEqual(1, CountPlaying(root, DeathClipName), "Killing a worm must play exactly one death sound.");
        }

        [UnityTest]
        public IEnumerator Death_PlaysParticleEffect()
        {
            yield return WaitSeconds(0.5f);
            Transform root = ((Component)swarm).transform;
            Assert.AreEqual(0, CountPlayingEffects(root));

            WormSimulation simulation = swarm.Simulation;
            Assert.IsTrue(swarm.Shoot(HeadRay(simulation, FirstAlive(simulation)), 10f, 1000f));
            yield return null;

            Assert.AreEqual(1, CountPlayingEffects(root), "Killing a worm must play exactly one death effect.");
        }

        [UnityTest]
        public IEnumerator Respawn_ReleasesPreviousSimulation()
        {
            WormSimulation previous = swarm.Simulation;
            int probes = CountObjects<GameObject>(ProbeName);
            int palettes = CountObjects<Texture2D>(PaletteName);
            int meshes = CountObjects<Mesh>("WormSwarm");
            swarm.Spawn(20, 8);
            Assert.IsTrue(previous.IsDisposed);
            Assert.AreNotSame(previous, swarm.Simulation);

            yield return null;
            yield return null;

            Assert.AreEqual(probes, CountObjects<GameObject>(ProbeName));
            Assert.AreEqual(palettes, CountObjects<Texture2D>(PaletteName));
            Assert.AreEqual(meshes, CountObjects<Mesh>("WormSwarm"));
            Assert.AreEqual(20, swarm.Simulation.AliveCount);
        }

        [UnityTest]
        public IEnumerator Destroy_ReleasesAllResources()
        {
            yield return WaitSeconds(0.5f);
            WormSimulation simulation = swarm.Simulation;
            int probes = CountObjects<GameObject>(ProbeName);
            int palettes = CountObjects<Texture2D>(PaletteName);
            int meshes = CountObjects<Mesh>("WormSwarm");
            Assert.GreaterOrEqual(probes, 1);
            Assert.GreaterOrEqual(palettes, 1);
            Assert.GreaterOrEqual(meshes, 1);

            Object.Destroy(((Component)swarm).gameObject);
            yield return null;
            yield return null;

            Assert.IsTrue(simulation.IsDisposed);
            Assert.IsFalse(simulation.Positions.IsCreated);
            Assert.AreEqual(probes - 1, CountObjects<GameObject>(ProbeName));
            Assert.AreEqual(palettes - 1, CountObjects<Texture2D>(PaletteName));
            Assert.AreEqual(meshes - 1, CountObjects<Mesh>("WormSwarm"));
        }

        [UnityTest]
        public IEnumerator Configuration_RunsStably([ValueSource(nameof(Configurations))] Vector2Int configuration)
        {
            swarm.Spawn(configuration.x, configuration.y);
            WormSimulation simulation = swarm.Simulation;
            Assert.AreEqual(configuration.x * configuration.y, simulation.PointCount);

            yield return WaitSeconds(1f);

            float simulationTime = 0f;
            float renderingTime = 0f;
            int frames = 0;
            float end = Time.time + 3f;
            while (Time.time < end)
            {
                yield return null;
                simulationTime += simulation.Stats.SimulationMilliseconds;
                renderingTime += simulation.Stats.RenderingMilliseconds;
                frames++;
            }

            AssertBodies(simulation);
            Assert.AreEqual(configuration.x, simulation.AliveCount);
            Assert.AreEqual(configuration.x * configuration.y, simulation.Stats.ActivePoints);
            Assert.Greater(simulation.Stats.MeshTriangles, 0);
            Debug.Log($"[WormSwarm] {configuration.x}x{configuration.y}: simulation {simulationTime / frames:0.00} ms, mesh {renderingTime / frames:0.00} ms per frame over {frames} frames");
        }

        private static IWormSwarm FindSwarm()
        {
            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>())
            {
                if (behaviour is IWormSwarm found)
                    return found;
            }

            return null;
        }

        private void MovePlayer(Vector3 position)
        {
            CharacterController controller = player.GetComponentInParent<CharacterController>();
            Transform root = controller != null ? controller.transform : player.transform;
            if (controller != null)
                controller.enabled = false;
            root.position = position;
            if (controller != null)
                controller.enabled = true;
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
                yield return null;
        }

        private static int FirstAlive(WormSimulation simulation)
        {
            for (int w = 0; w < simulation.WormCount; w++)
            {
                if (simulation.Worms[w].Alive)
                    return w;
            }

            return -1;
        }

        private static Ray HeadRay(WormSimulation simulation, int worm)
        {
            Vector3 head = simulation.HeadPosition(worm);
            return new Ray(head + Vector3.up * 2f, Vector3.down);
        }

        private static int CountPlaying(Transform root, string clipName)
        {
            int playing = 0;
            foreach (AudioSource source in root.GetComponentsInChildren<AudioSource>())
            {
                if (source.isPlaying && source.volume > 0f && source.clip != null && source.clip.name == clipName)
                    playing++;
            }

            return playing;
        }

        private static int CountPlayingEffects(Transform root)
        {
            int playing = 0;
            foreach (ParticleSystem effect in root.GetComponentsInChildren<ParticleSystem>())
            {
                if (effect.isPlaying && effect.transform.parent == root)
                    playing++;
            }

            return playing;
        }

        private static int CountObjects<T>(string name) where T : Object
        {
            int count = 0;
            foreach (T item in Resources.FindObjectsOfTypeAll<T>())
            {
                if (item != null && item.name == name)
                    count++;
            }

            return count;
        }

        private static void AssertBodies(WormSimulation simulation)
        {
            for (int w = 0; w < simulation.WormCount; w++)
            {
                WormData worm = simulation.Worms[w];
                if (!worm.Alive)
                    continue;

                for (int k = 0; k < worm.PointCount; k++)
                {
                    int i = worm.FirstPoint + k;
                    Vector3 position = simulation.Positions[i];
                    Assert.IsTrue(float.IsFinite(position.x) && float.IsFinite(position.y) && float.IsFinite(position.z),
                        $"Worm {w} point {k} is not finite.");
                    Assert.GreaterOrEqual(position.y - simulation.Radii[i], -FloorTolerance, $"Worm {w} point {k} is below the floor.");
                    Assert.Less(Mathf.Abs(position.x), ArenaHalfSize, $"Worm {w} point {k} left the arena.");
                    Assert.Less(Mathf.Abs(position.z), ArenaHalfSize, $"Worm {w} point {k} left the arena.");

                    if (k == worm.PointCount - 1)
                        continue;

                    float error = Mathf.Abs(Vector3.Distance(position,
                        simulation.Positions[i + 1]) - worm.SegmentLength) / worm.SegmentLength;
                    Assert.LessOrEqual(error, MaxSegmentError, $"Worm {w} segment {k} is stretched by {error:P0}.");
                }
            }
        }
    }
}
