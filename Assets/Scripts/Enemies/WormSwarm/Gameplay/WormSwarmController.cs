using System.Collections.Generic;
using System.Diagnostics;
using RUSH.Core.Combat;
using RUSH.Core.Interfaces;
using RUSH.Enemies.WormSwarm.Runtime.AI;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using RUSH.Enemies.WormSwarm.Runtime.Physics.Sdf;
using RUSH.Enemies.WormSwarm.Runtime.Rendering;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace RUSH.Enemies.WormSwarm.Gameplay
{
    [DisallowMultipleComponent]
    public class WormSwarmController : MonoBehaviour, IWormSwarm
    {
        private const float StatsRefreshInterval = 0.25f;

        [SerializeField] private WormSwarmSettings settings;
        [SerializeField] private Material material;
        [SerializeField] private Transform target;
        [SerializeField] private string targetTag = "Player";
        [SerializeField] private bool spawnOnStart = true;

        [Header("Debug")]
        [SerializeField] private bool drawPoints;
        [SerializeField] private bool drawConstraints;
        [SerializeField] private bool drawTargets;
        [SerializeField] private bool drawNavigation = true;
        [SerializeField] private bool drawBounds = true;
        [SerializeField] private bool showStats;

        private readonly Stopwatch stopwatch = new();
        private WormMeshRenderer meshRenderer;
        private EnvironmentCollisionSolver environment;
        private EnvironmentCollisionSolver dynamicEnvironment;
        private readonly List<WormSdfData> sdfVolumes = new();
        private CharacterController targetController;
        private SwarmNavigation navigation;
        private SwarmHitDetection hitDetection;
        private ISwarmListener[] listeners;
        private IDamageable targetDamageable;
        private Vector3 obstacleStart;
        private Vector3 obstacleEnd;
        private float obstacleRadius;
        private bool hasObstacle;
        private float accumulator;
        private float simulationTime;
        private GUIContent statsContent;
        private float nextStatsTime;

        public WormSimulation Simulation { get; private set; }
        public WormSwarmSettings Settings => settings;
        public Transform Target => target;
        public SwarmStats Stats => Simulation?.Stats ?? default;
        public SwarmAI AI { get; private set; }
        public SwarmState State => AI?.State ?? SwarmState.Idle;
        public SwarmHealth Health { get; private set; }
        public SwarmAttack Attack { get; private set; }
        public bool IsSpawned => Simulation != null;
        public bool IsDead => Health != null && Health.IsDead;
        public int Hits => hitDetection?.Hits ?? 0;
        public int Attacks => Attack?.Attacks ?? 0;
        public float LastAttackDamage => Attack?.LastDamage ?? 0f;

        public bool Shoot(Ray ray, float maxDistance, float damage)
        {
            if (hitDetection == null || !ShootableRegistry.Raycast(ray, maxDistance, out ShootableHit hit) || hit.Target != hitDetection)
                return false;

            hit.Target.ApplyHit(hit, new DamageInfo(damage, hit.Point, ray.direction, null));
            return true;
        }

        private void Start()
        {
            if (target == null && !string.IsNullOrEmpty(targetTag))
            {
                GameObject found = GameObject.FindGameObjectWithTag(targetTag);
                if (found != null)
                    target = found.transform;
            }

            if (target != null)
            {
                targetController = target.GetComponentInParent<CharacterController>();
                targetDamageable = target.GetComponentInParent<IDamageable>();
            }

            if (spawnOnStart)
                Spawn(settings.wormCount, settings.pointsPerWorm);
        }

        public void Spawn(int wormCount, int pointsPerWorm)
        {
            if (settings == null)
            {
                Debug.LogError("[WormSwarm] Settings are not assigned.", this);
                return;
            }

            if (!settings.Validate(out string message))
                Debug.LogWarning("[WormSwarm] " + message, this);

            ReleaseSimulation();
            Transform ignored = target != null ? target.root : null;
            environment = new EnvironmentCollisionSolver(settings.environmentMask, ignored, transform);
            dynamicEnvironment = settings.dynamicObstacleMask != 0
                ? new EnvironmentCollisionSolver(settings.dynamicObstacleMask, ignored, transform) : null;
            Simulation = new WormSimulation(settings, wormCount, pointsPerWorm)
            {
                Environment = CreateStaticEnvironment(),
                SecondaryEnvironment = dynamicEnvironment
            };
            Simulation.Spawn(transform.position, settings.spawnRadius, settings.seed);
            navigation = new SwarmNavigation(settings.maxNavigationGroups);
            AI = new SwarmAI(settings, navigation, transform.position);
            accumulator = 0f;
            simulationTime = 0f;

            if (meshRenderer == null)
            {
                GameObject meshObject = new("WormSwarmMesh", typeof(MeshFilter), typeof(MeshRenderer), typeof(WormMeshRenderer));
                meshObject.transform.SetParent(transform, false);
                meshRenderer = meshObject.GetComponent<WormMeshRenderer>();
            }

            meshRenderer.Initialize(Simulation, material);

            if (hitDetection != null)
                ShootableRegistry.Unregister(hitDetection);

            Health = new SwarmHealth(Simulation, meshRenderer);
            Health.Died += HandleColonyDied;
            listeners = GetComponents<ISwarmListener>();
            foreach (ISwarmListener listener in listeners)
                listener.Bind(Simulation, Health);
            Attack = new SwarmAttack(Simulation, gameObject);
            hitDetection = new SwarmHitDetection(Simulation, Health);
            if (isActiveAndEnabled)
                ShootableRegistry.Register(hitDetection);
        }

        public bool Restore(IReadOnlyList<float> health, IReadOnlyList<Vector3> points)
        {
            Spawn(settings.wormCount, settings.pointsPerWorm);
            if (Simulation == null || !Simulation.Restore(health, points))
                return false;

            meshRenderer.MarkTopologyDirty();
            return true;
        }

        private void OnEnable()
        {
            if (hitDetection != null)
                ShootableRegistry.Register(hitDetection);
        }

        private void OnDisable()
        {
            if (hitDetection != null)
                ShootableRegistry.Unregister(hitDetection);
        }

        private void HandleColonyDied()
        {
            Simulation.ClearObstacles();
            AI.Step(Simulation, false, Vector3.zero, 0f, simulationTime);
        }

        private void Update()
        {
            if (Simulation == null || Health.IsDead)
                return;

            stopwatch.Restart();
            float step = settings.fixedTimestep;
            accumulator = Mathf.Min(accumulator + Time.deltaTime, step * settings.maxStepsPerFrame);
            int steps = Mathf.FloorToInt(accumulator / step + 1e-4f);

            if (steps > 0)
            {
                float delta = step * steps;
                UpdateTargetObstacle();
                if (hasObstacle)
                    AI.SetEngulfTarget(obstacleStart, obstacleEnd, obstacleRadius);
                else
                    AI.ClearEngulfTarget();
                bool hasTarget = HasLiveTarget();
                AI.Step(Simulation, hasTarget, hasTarget ? target.position : Vector3.zero, delta, simulationTime);
                UpdateLodReference();
                Simulation.Step(delta);
                simulationTime += delta;

                if (hasObstacle)
                    Attack.Update(targetDamageable, obstacleStart, obstacleEnd, obstacleRadius, simulationTime);
                accumulator = Mathf.Max(0f, accumulator - delta);
            }

            stopwatch.Stop();
            Simulation.Stats.StepsLastFrame = steps;
            Simulation.Stats.SimulationMilliseconds = (float)stopwatch.Elapsed.TotalMilliseconds;
        }

        private void LateUpdate()
        {
            if (Simulation == null || meshRenderer == null)
                return;

            stopwatch.Restart();
            meshRenderer.Render();
            stopwatch.Stop();

            Simulation.Stats.RenderingMilliseconds = (float)stopwatch.Elapsed.TotalMilliseconds;
            Simulation.Stats.ActiveWorms = Simulation.AliveCount;
            Simulation.Stats.ActivePoints = Simulation.AliveCount * Simulation.PointsPerWorm;
            Simulation.Stats.MeshVertices = meshRenderer.VertexCount;
            Simulation.Stats.MeshTriangles = meshRenderer.TriangleCount;
        }

        private bool HasLiveTarget()
        {
            return target != null && target.gameObject.activeInHierarchy && (targetDamageable == null || !targetDamageable.IsDead);
        }

        private IEnvironmentCollider CreateStaticEnvironment()
        {
            sdfVolumes.Clear();
            if (settings.useSdf)
            {
                foreach (WormSdfVolume volume in WormSdfVolume.Active)
                {
                    if (volume.TryGetData(out WormSdfData data))
                        sdfVolumes.Add(data);
                }
            }

            return sdfVolumes.Count > 0 ? new SdfCollisionSolver(sdfVolumes, environment) : new ColliderCollisionSolver(environment);
        }

        private void OnDestroy()
        {
            ReleaseSimulation();
        }

        private void ReleaseSimulation()
        {
            if (listeners != null)
            {
                foreach (ISwarmListener listener in listeners)
                    listener.Unbind();
            }

            if (hitDetection != null)
                ShootableRegistry.Unregister(hitDetection);

            if (meshRenderer != null)
                meshRenderer.Release();

            (Simulation?.Environment as ScheduledCollisionSolver)?.Dispose();
            Simulation?.Dispose();
            environment?.Dispose();
            dynamicEnvironment?.Dispose();
            Simulation = null;
            environment = null;
            dynamicEnvironment = null;
            hitDetection = null;
        }

        private void UpdateLodReference()
        {
            Transform reference = target != null ? target : Camera.main != null ? Camera.main.transform : null;
            Simulation.HasLodReference = reference != null;
            if (reference != null)
                Simulation.LodReference = reference.position;
        }

        private void UpdateTargetObstacle()
        {
            hasObstacle = targetController != null && targetController.enabled;
            if (!hasObstacle)
            {
                Simulation.ClearObstacles();
                return;
            }

            Transform body = targetController.transform;
            Vector3 center = body.TransformPoint(targetController.center);
            float scale = Mathf.Max(Mathf.Abs(body.lossyScale.x), Mathf.Abs(body.lossyScale.z));
            float radius = targetController.radius * scale;
            float halfSegment = Mathf.Max(0f, targetController.height * Mathf.Abs(body.lossyScale.y) * 0.5f - radius);
            Vector3 up = body.up * halfSegment;
            obstacleStart = center - up;
            obstacleEnd = center + up;
            obstacleRadius = radius;
            Simulation.SetObstacle(0, obstacleStart, obstacleEnd, obstacleRadius);
        }

        private void OnGUI()
        {
            if (!showStats || Simulation == null)
                return;

            if (statsContent == null || Event.current.type == EventType.Repaint && Time.unscaledTime >= nextStatsTime)
            {
                statsContent ??= new GUIContent();
                statsContent.text = BuildStatsText();
                nextStatsTime = Time.unscaledTime + StatsRefreshInterval;
            }

            GUI.Label(new Rect(10f, 10f, 520f, 180f), statsContent);
        }

        private string BuildStatsText()
        {
            SwarmStats stats = Simulation.Stats;
            return
                $"State {State}  groups {navigation.GroupCount}  closest {AI.ClosestDistance:0.0} m  touching {Attack.TouchingWorms}  hits {hitDetection.Hits}  leaps {AI.Leaps}\n" +
                $"Worms {stats.ActiveWorms}/{Simulation.WormCount}  points {stats.ActivePoints}\n" +
                $"Simulation {stats.SimulationMilliseconds:0.00} ms ({stats.StepsLastFrame} steps)  mesh {stats.RenderingMilliseconds:0.00} ms\n" +
                $"Collision checks {stats.CollisionChecks}  resolved {stats.ResolvedCollisions}  env queries {stats.EnvironmentQueries}  sdf points {stats.SdfPoints} ({sdfVolumes.Count} volumes)\n" +
                $"LOD near {stats.NearWorms}  mid {stats.MidWorms}  far {stats.FarWorms}  updated {stats.UpdatedWorms}\n" +
                $"Vertices {stats.MeshVertices}  triangles {stats.MeshTriangles}";
        }

        private void OnDrawGizmos()
        {
            if (Simulation == null)
                return;

            var positions = Simulation.Positions;
            WormData[] worms = Simulation.Worms;

            for (int w = 0; w < Simulation.WormCount; w++)
            {
                WormData worm = worms[w];
                if (!worm.Alive)
                    continue;

                for (int k = 0; k < worm.PointCount; k++)
                {
                    int i = worm.FirstPoint + k;
                    if (drawPoints)
                    {
                        Gizmos.color = Simulation.Grounded[i] != 0 ? Color.green : Color.yellow;
                        Gizmos.DrawWireSphere(positions[i], Simulation.Radii[i]);
                    }

                    if (drawConstraints && k > 0)
                    {
                        Gizmos.color = Color.cyan;
                        Gizmos.DrawLine(positions[i - 1], positions[i]);
                    }
                }

                if (drawTargets && worm.HasTarget)
                {
                    Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.4f);
                    Gizmos.DrawLine(positions[worm.FirstPoint], worm.Target);
                }
            }

            if (drawNavigation && navigation != null)
            {
                for (int g = 0; g < navigation.GroupCount; g++)
                {
                    Gizmos.color = g == navigation.MainGroup ? Color.magenta : new Color(0.6f, 0.3f, 1f);
                    Gizmos.DrawWireSphere(navigation.Centroid(g), 0.4f + Mathf.Sqrt(navigation.Members(g)) * 0.1f);
                    for (int c = 1; c < navigation.CornerCount(g); c++)
                        Gizmos.DrawLine(navigation.Corner(g, c - 1) + Vector3.up * 0.1f, navigation.Corner(g, c) + Vector3.up * 0.1f);
                }
            }

            if (drawBounds && meshRenderer != null && meshRenderer.Mesh != null)
            {
                Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
                Bounds bounds = meshRenderer.Mesh.bounds;
                Gizmos.DrawWireCube(bounds.center, bounds.size);
            }
        }
    }
}
