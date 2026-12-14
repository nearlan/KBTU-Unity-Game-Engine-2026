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
        public bool HasPath(int group) => groups[group].CornerCount > 0;
        public int CornerCount(int group) => groups[group].CornerCount;
        public Vector3 Corner(int group, int index) => groups[group].Corners[index];
        public Vector3 Destination(int group) => groups[group].Destination;

        public void Cluster(WormSimulation simulation, float linkDistance)
        {
            using (ClusterMarker.Auto())
            {
                WormData[] worms = simulation.Worms;
                float linkSquared = linkDistance * linkDistance;
                int previousCount = GroupCount;

                for (int g = 0; g < groups.Length; g++)
                {
                    groups[g].Seed = g < previousCount && groups[g].Count > 0 ? groups[g].Centroid : Vector3.zero;
                    groups[g].HasSeed = g < previousCount && groups[g].Count > 0;
                    groups[g].Sum = Vector3.zero;
                    groups[g].Count = 0;
                }

                int count = 0;
                for (int g = 0; g < previousCount; g++)
                {
                    if (groups[g].HasSeed)
                        count = g + 1;
                }

                for (int w = 0; w < simulation.WormCount; w++)
                {
                    ref WormData worm = ref worms[w];
                    if (!worm.Alive)
                        continue;

                    Vector3 head = simulation.Positions[worm.FirstPoint];
                    int best = -1;
                    float bestDistance = float.MaxValue;
                    for (int g = 0; g < count; g++)
                    {
                        Vector3 center = groups[g].Count > 0 ? groups[g].Sum / groups[g].Count : groups[g].Seed;
                        float distance = (center - head).sqrMagnitude;
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            best = g;
                        }
                    }

                    if ((best < 0 || bestDistance > linkSquared) && count < groups.Length)
                    {
                        best = count++;
                        groups[best].Seed = head;
                        groups[best].HasSeed = true;
                    }

                    worm.Group = best;
                    groups[best].Sum += head;
                    groups[best].Count++;
                }

                int compact = 0;
                for (int g = 0; g < count; g++)
                {
                    if (groups[g].Count == 0)
                    {
                        remap[g] = -1;
                        continue;
                    }

                    remap[g] = compact;
                    if (compact != g)
                        (groups[compact], groups[g]) = (groups[g], groups[compact]);
                    compact++;
                }

                for (int w = 0; w < simulation.WormCount; w++)
                {
                    if (worms[w].Alive)
                        worms[w].Group = remap[worms[w].Group];
                }

                GroupCount = compact;
                MainGroup = 0;
                for (int g = 0; g < GroupCount; g++)
                {
                    groups[g].Centroid = groups[g].Sum / groups[g].Count;
                    if (groups[g].Count > groups[MainGroup].Count)
                        MainGroup = g;
                }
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

                    if (!NavMesh.CalculatePath(start.position, end.position, areaMask, group.Path) || group.Path.status == NavMeshPathStatus.PathInvalid)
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
            public bool HasSeed;
            public Vector3 Sum;
            public int Count;
        }
    }
}
