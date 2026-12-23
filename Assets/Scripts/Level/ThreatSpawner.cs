using System.Collections.Generic;
using RUSH.Core.Combat;
using RUSH.Enemies.Threats;
using RUSH.Enemies.WormSwarm.Gameplay;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Items;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace RUSH.Level
{
    internal sealed class ThreatSpawner
    {
        const int SeedSalt = 39119;
        const int MaxAttempts = 320;
        const int PointsPerRing = 12;
        const int SlopeDirections = 8;
        const float SampleDistance = 1;
        const float MinAnchorDistance = 1;
        static readonly float[] Rings = { 5, 7, 9, 12, 16, 21, 26 };

        readonly WorldGenerator world;
        readonly Terrain ground;
        readonly Transform parent;
        readonly Random random;
        readonly int seed;
        readonly NavMeshPath path = new();
        readonly List<Vector3> primary = new();
        readonly List<Vector3> reserve = new();
        readonly List<Vector3> anchors = new();
        readonly List<ThreatKeepOut> occupied = new();
        readonly List<Monster> monsters = new();
        readonly List<WormSwarmController> swarms = new();
        readonly List<Vector3> positions = new();
        readonly List<string> skipReasons = new();

        public ThreatSpawner(WorldGenerator generator, Transform root, int worldSeed)
        {
            world = generator;
            ground = generator.Ground;
            parent = root;
            seed = worldSeed;
            random = new Random(worldSeed ^ SeedSalt);
        }

        public IReadOnlyList<Vector3> Positions => positions;
        public IReadOnlyList<Monster> Monsters => monsters;
        public IReadOnlyList<WormSwarmController> Swarms => swarms;
        public IReadOnlyList<string> SkipReasons => skipReasons;

        public static List<WormSwarmController> ActiveSwarms()
        {
            var active = new List<WormSwarmController>();
            foreach (var swarm in Object.FindObjectsByType<WormSwarmController>())
                if (swarm.enabled && swarm.gameObject.activeInHierarchy && !swarm.IsDead)
                    active.Add(swarm);
            return active;
        }

        public int Count(ThreatKind kind)
        {
            int count = 0;
            foreach (var monster in monsters)
                if (monster && monster.Kind == kind && !monster.IsDead)
                    count++;
            return count;
        }

        public void Populate()
        {
            CollectCandidates();
            var profile = world.profile;
            SpawnSwarm(profile.wormSwarm);
            SpawnMonsters(ThreatKind.Ram, profile.ram);
            SpawnMonsters(ThreatKind.Watcher, profile.watcher);
            SpawnMonsters(ThreatKind.Weaver, profile.weaver);
        }

        void CollectCandidates()
        {
            foreach (var marker in world.EnemySpawns)
            {
                anchors.Add(marker.position);
                for (int ring = 0; ring < Rings.Length; ring++)
                    for (int i = 0; i < PointsPerRing; i++)
                    {
                        float angle = Mathf.PI * 2 * (i + ring * .5f) / PointsPerRing;
                        primary.Add(Surface(marker.position + Direction(angle) * Rings[ring]));
                    }
            }
            foreach (var trail in world.Trails)
            {
                anchors.AddRange(trail);
                for (int i = 1; i < trail.Length - 1; i++) reserve.Add(trail[i]);
            }
        }

        void SpawnSwarm(ThreatSettings settings)
        {
            var active = ActiveSwarms();
            foreach (var swarm in active)
                occupied.Add(new ThreatKeepOut(swarm.transform.position, settings?.threatDistance ?? 0));
            if (!IsEnabled(settings)) return;

            int limit = settings.limit - active.Count;
            if (limit <= 0) return;
            if (!settings.prefab.TryGetComponent(out WormSwarmController controller) || !controller.Settings)
            {
                Skip(ThreatKind.WormSwarm, "prefab has no configured WormSwarmController");
                return;
            }

            float radius = Mathf.Max(settings.radius, controller.Settings.spawnRadius);
            var config = controller.Settings;
            using var body = new WormSimulation(config);
            body.Spawn(Vector3.zero, config.spawnRadius, config.seed);
            Spawn(ThreatKind.WormSwarm, settings, limit, radius, body);
        }

        static float SwarmHeight(Terrain terrain, Vector3 centre, WormSimulation body)
        {
            float height = centre.y;
            float originY = terrain.transform.position.y;
            for (int i = 0; i < body.PointCount; i++)
            {
                Vector3 offset = body.Positions[i];
                float surface = originY + terrain.SampleHeight(centre + offset);
                height = Mathf.Max(height, surface + body.Radii[i] - offset.y);
            }
            return height;
        }

        void SpawnMonsters(ThreatKind kind, ThreatSettings settings)
        {
            if (!IsEnabled(settings)) return;
            if (!settings.prefab.TryGetComponent(out IThreat threat) || threat.Kind != kind)
            {
                Skip(kind, "prefab has no matching IThreat component");
                return;
            }
            Spawn(kind, settings, settings.limit, settings.radius, null);
        }

        static bool IsEnabled(ThreatSettings settings) =>
            settings != null && settings.prefab && settings.limit > 0;

        void Spawn(ThreatKind kind, ThreatSettings settings, int limit, float radius, WormSimulation body)
        {
            var rejections = new SortedDictionary<string, int>();
            bool Check(Vector3 candidate, out Vector3 position)
            {
                string problem = FindProblem(candidate, radius, settings, body, out position);
                if (problem == null) return true;
                rejections.TryGetValue(problem, out int count);
                rejections[problem] = count + 1;
                return false;
            }

            var result = ThreatPlacement.Select(new ThreatPlacementRequest
            {
                Random = random,
                Primary = primary,
                Reserve = reserve,
                KeepOuts = KeepOuts(settings),
                Limit = limit,
                MinSpacing = settings.threatDistance,
                MaxAttempts = MaxAttempts,
                Check = Check
            });

            for (int i = 0; i < result.Positions.Count; i++)
            {
                Vector3 position = result.Positions[i];
                Quaternion facing = Quaternion.Euler(0, random.Next(360), 0);
                var instance = Object.Instantiate(settings.prefab, position, facing, parent);
                instance.name = $"{kind} {i + 1}";
                if (instance.TryGetComponent(out Monster monster)) monsters.Add(monster);
                if (instance.TryGetComponent(out WormSwarmController swarm)) swarms.Add(swarm);
                positions.Add(position);
                occupied.Add(new ThreatKeepOut(position, settings.threatDistance));
            }

            if (!result.HasShortage) return;
            var details = new List<string>();
            foreach (var entry in rejections) details.Add($"{entry.Key} {entry.Value}");
            Skip(kind, details.Count == 0 ? result.SkipReason : $"{result.SkipReason}; {string.Join(", ", details)}");
        }

        List<ThreatKeepOut> KeepOuts(ThreatSettings settings)
        {
            var areas = new List<ThreatKeepOut> { new(world.PlayerSpawn.position, settings.playerDistance) };
            if (world.Objective)
            {
                areas.Add(new ThreatKeepOut(world.Objective.transform.position, settings.objectiveDistance));
                foreach (var can in world.Objective.Fuel)
                    if (can) areas.Add(new ThreatKeepOut(can.transform.position, settings.fuelDistance));
            }
            foreach (var zombie in world.ZombiePositions)
                areas.Add(new ThreatKeepOut(zombie, settings.zombieDistance));
            foreach (var threat in occupied)
                areas.Add(new ThreatKeepOut(threat.Position, Mathf.Max(threat.Distance, settings.threatDistance)));
            return areas;
        }

        string FindProblem(Vector3 candidate, float radius, ThreatSettings settings, WormSimulation body,
            out Vector3 position)
        {
            position = candidate;
            if (!NavMesh.SamplePosition(candidate, out var hit, SampleDistance, NavMesh.AllAreas))
                return "off NavMesh";
            position = Surface(hit.position);
            if (!NavMesh.FindClosestEdge(hit.position, out var edge, NavMesh.AllAreas) || edge.distance < radius)
                return "near NavMesh edge";
            if (IsSteep(position, radius, settings.maxSlope)) return "too steep";
            if (IsBlocked(position, radius, settings)) return "no free space";
            if (body != null)
            {
                float height = SwarmHeight(ground, position, body);
                if (height - position.y > radius * Mathf.Tan(settings.maxSlope * Mathf.Deg2Rad) + .001f)
                    return "swarm height exceeds slope allowance";
                position.y = height;
                string problem = FindBodyProblem(hit.position, position, settings.maxSlope, radius, body);
                if (problem != null) return problem;
            }
            return IsReachable(hit.position) ? null : "unreachable";
        }

        string FindBodyProblem(Vector3 navCentre, Vector3 position, float maxSlope, float radius, WormSimulation body)
        {
            for (int i = 0; i < body.PointCount; i++)
            {
                Vector3 offset = body.Positions[i];
                float pointRadius = body.Radii[i];
                if (new Vector2(offset.x, offset.z).magnitude + pointRadius <= radius) continue;
                Vector3 point = position + offset;
                Vector3 surface = Surface(point);
                if (NavMesh.Raycast(navCentre, surface, out _, NavMesh.AllAreas)) return "body off NavMesh";
                if (Steepness(point) > maxSlope) return "body on steep ground";
                var overlaps = Physics.OverlapCapsule(surface + Vector3.up * pointRadius, point, pointRadius, ~0,
                    QueryTriggerInteraction.Ignore);
                foreach (var collider in overlaps)
                    if (IsObstacle(collider)) return "body blocked";
            }
            return null;
        }

        bool IsSteep(Vector3 position, float radius, float maxSlope)
        {
            if (Steepness(position) > maxSlope) return true;
            for (int i = 0; i < SlopeDirections; i++)
            {
                Vector3 offset = Direction(Mathf.PI * 2 * i / SlopeDirections) * radius;
                if (Steepness(position + offset * .5f) > maxSlope || Steepness(position + offset) > maxSlope)
                    return true;
            }
            return false;
        }

        bool IsBlocked(Vector3 position, float radius, ThreatSettings settings)
        {
            float rise = radius * Mathf.Tan(settings.maxSlope * Mathf.Deg2Rad);
            float halfHeight = settings.height * .5f;
            var overlaps = Physics.OverlapBox(position + Vector3.up * halfHeight,
                new Vector3(radius, halfHeight + rise, radius), Quaternion.identity, ~0,
                QueryTriggerInteraction.Ignore);
            foreach (var collider in overlaps)
                if (IsObstacle(collider)) return true;
            return false;
        }

        bool IsObstacle(Collider collider)
        {
            if (collider.gameObject == ground.gameObject || collider.transform.IsChildOf(parent)) return false;
            if (world.player && collider.transform.IsChildOf(world.player.transform)) return false;
            if ((collider.gameObject.hideFlags & HideFlags.DontSave) != 0) return false;
            if (collider.attachedRigidbody && !collider.attachedRigidbody.isKinematic) return false;
            return !collider.GetComponentInParent<Entity>() && !collider.GetComponentInParent<ItemPickup>();
        }

        bool IsReachable(Vector3 position)
        {
            Vector3 nearest = default;
            float best = float.PositiveInfinity;
            foreach (var anchor in anchors)
            {
                float x = anchor.x - position.x;
                float z = anchor.z - position.z;
                float distance = x * x + z * z;
                if (distance < MinAnchorDistance * MinAnchorDistance || distance >= best) continue;
                best = distance;
                nearest = anchor;
            }
            return !float.IsPositiveInfinity(best) &&
                   NavMesh.SamplePosition(nearest, out var start, SampleDistance, NavMesh.AllAreas) &&
                   NavMesh.CalculatePath(start.position, position, NavMesh.AllAreas, path) &&
                   path.status == NavMeshPathStatus.PathComplete;
        }

        void Skip(ThreatKind kind, string reason)
        {
            string entry = $"{kind}: {reason}";
            skipReasons.Add(entry);
            Debug.LogWarning($"Village seed {seed}, skipped threat {entry}", world);
        }

        Vector3 Surface(Vector3 point)
        {
            point.y = ground.transform.position.y + ground.SampleHeight(point);
            return point;
        }

        float Steepness(Vector3 point)
        {
            Vector3 local = point - ground.transform.position;
            Vector3 size = ground.terrainData.size;
            return ground.terrainData.GetSteepness(Mathf.Clamp01(local.x / size.x), Mathf.Clamp01(local.z / size.z));
        }

        static Vector3 Direction(float angle) => new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
    }
}
