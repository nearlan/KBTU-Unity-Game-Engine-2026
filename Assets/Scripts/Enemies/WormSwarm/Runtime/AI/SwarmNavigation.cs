using RUSH.Enemies.WormSwarm.Runtime.Core;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.AI;

namespace RUSH.Enemies.WormSwarm.Runtime.AI
{
    public sealed class SwarmNavigation
    {
        public const int MaxCorners = 32;

        private const float SampleDistance = 3f;

        private static readonly ProfilerMarker ClusterMarker = new("WormSwarm.Cluster");
        private static readonly ProfilerMarker PathMarker = new("WormSwarm.Paths");

        private readonly Group[] groups;
        private readonly int[] remap;
        private readonly int areaMask;

        public SwarmNavigation(int maxGroups, int areaMask = NavMesh.AllAreas)
        {
            this.areaMask = areaMask;
            groups = new Group[Mathf.Max(1, maxGroups)];
            remap = new int[groups.Length];
            for (int g = 0; g < groups.Length; g++)
                groups[g] = new Group();
        }

        public int GroupCount { get; private set; }
        public int MainGroup { get; private set; }

        public Vector3 Centroid(int group) => groups[group].Centroid;
        public int Members(int group) => groups[group].Count;
        public int CornerCount(int group) => groups[group].CornerCount;
        public Vector3 Corner(int group, int index) => groups[group].Corners[index];
        public Vector3 Destination(int group) => groups[group].Destination;

        public void Cluster(WormSimulation simulation, float linkDistance)
        {
            using (ClusterMarker.Auto())
            {
                int count = SeedFromPrevious();
                count = AssignWorms(simulation, count, linkDistance * linkDistance);
                GroupCount = RemoveEmptyGroups(simulation, count);
                UpdateCentroids();
            }
        }

        private int SeedFromPrevious()
        {
            int seeded = 0;
            for (int g = 0; g < groups.Length; g++)
            {
                Group group = groups[g];
                bool hasSeed = g < GroupCount && group.Count > 0;
                if (hasSeed)
                    seeded = g + 1;

                group.Seed = hasSeed ? group.Centroid : Vector3.zero;
                group.Sum = Vector3.zero;
                group.Count = 0;
            }

            return seeded;
        }

        private int AssignWorms(WormSimulation simulation, int count, float linkSquared)
        {
            WormData[] worms = simulation.Worms;
            for (int w = 0; w < simulation.WormCount; w++)
            {
                ref WormData worm = ref worms[w];
                if (!worm.Alive)
                    continue;

                Vector3 head = simulation.Positions[worm.FirstPoint];
                int nearest = NearestGroup(head, count, out float distanceSquared);
                if ((nearest < 0 || distanceSquared > linkSquared) && count < groups.Length)
                {
                    nearest = count++;
                    groups[nearest].Seed = head;
                }

                worm.Group = nearest;
                groups[nearest].Sum += head;
                groups[nearest].Count++;
            }

            return count;
        }

        private int NearestGroup(Vector3 head, int count, out float distanceSquared)
        {
            int nearest = -1;
            distanceSquared = float.MaxValue;
            for (int g = 0; g < count; g++)
            {
                Vector3 center = groups[g].Count > 0 ? groups[g].Sum / groups[g].Count : groups[g].Seed;
                float distance = (center - head).sqrMagnitude;
                if (distance >= distanceSquared)
                    continue;

                distanceSquared = distance;
                nearest = g;
            }

            return nearest;
        }

        private int RemoveEmptyGroups(WormSimulation simulation, int count)
        {
            int kept = 0;
            for (int g = 0; g < count; g++)
            {
                if (groups[g].Count == 0)
                {
                    remap[g] = -1;
                    continue;
                }

                remap[g] = kept;
                if (kept != g)
                    (groups[kept], groups[g]) = (groups[g], groups[kept]);
                kept++;
            }

            WormData[] worms = simulation.Worms;
            for (int w = 0; w < simulation.WormCount; w++)
            {
                if (worms[w].Alive)
                    worms[w].Group = remap[worms[w].Group];
            }

            return kept;
        }

        private void UpdateCentroids()
        {
            MainGroup = 0;
            for (int g = 0; g < GroupCount; g++)
            {
                groups[g].Centroid = groups[g].Sum / groups[g].Count;
                if (groups[g].Count > groups[MainGroup].Count)
                    MainGroup = g;
            }
        }

        public void SetDestination(int group, Vector3 destination)
        {
            groups[group].Destination = destination;
        }

        public void RecalculatePaths()
        {
            using (PathMarker.Auto())
            {
                for (int g = 0; g < GroupCount; g++)
                {
                    Group group = groups[g];
                    group.CornerCount = 0;

                    if (!NavMesh.SamplePosition(group.Centroid, out NavMeshHit start, SampleDistance, areaMask))
                        continue;

                    if (!NavMesh.SamplePosition(group.Destination, out NavMeshHit end, SampleDistance, areaMask))
                        continue;

                    if (!NavMesh.CalculatePath(start.position, end.position, areaMask, group.Path) ||
                        group.Path.status == NavMeshPathStatus.PathInvalid)
                        continue;

                    group.CornerCount = group.Path.GetCornersNonAlloc(group.Corners);
                }
            }
        }

        public Vector3 Waypoint(int group, Vector3 from, float reachDistance)
        {
            Group data = groups[group];
            if (data.CornerCount == 0)
                return data.Destination;

            int segment = 1;
            float best = float.MaxValue;
            for (int i = 1; i < data.CornerCount; i++)
            {
                float distance = DistanceToSegmentSquared(from, data.Corners[i - 1], data.Corners[i]);
                if (distance < best)
                {
                    best = distance;
                    segment = i;
                }
            }

            float reachSquared = reachDistance * reachDistance;
            while (segment < data.CornerCount && (data.Corners[segment] - from).sqrMagnitude < reachSquared)
                segment++;

            return segment < data.CornerCount ? data.Corners[segment] : data.Destination;
        }

        private static float DistanceToSegmentSquared(Vector3 point, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float lengthSquared = ab.sqrMagnitude;
            float t = lengthSquared > 1e-6f ? Mathf.Clamp01(Vector3.Dot(point - a, ab) / lengthSquared) : 0f;
            return (a + ab * t - point).sqrMagnitude;
        }

        private sealed class Group
        {
            public readonly NavMeshPath Path = new();
            public readonly Vector3[] Corners = new Vector3[MaxCorners];
            public int CornerCount;
            public Vector3 Centroid;
            public Vector3 Destination;
            public Vector3 Seed;
            public Vector3 Sum;
            public int Count;
        }
    }
}
