using System;
using System.Collections.Generic;
using RUSH.Enemies.WormSwarm.Runtime.Jobs;
using RUSH.Enemies.WormSwarm.Runtime.Physics;
using RUSH.Enemies.WormSwarm.Runtime.Rendering;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Core
{
    public sealed class WormSimulation : IDisposable
    {
        public const int MaxObstacles = 4;

        private const float MaxBendAngle = 70f;
        private const int WormBatch = 8;
        private const int PointBatch = 256;
        private const int LodGroups = 16;
        private const int ScaledConstraintPasses = 2;
        private const float LaunchWindow = 0.1f;

        private static readonly ProfilerMarker StepMarker = new("WormSwarm.Step");
        private static readonly ProfilerMarker JobsMarker = new("WormSwarm.Jobs");
        private static readonly ProfilerMarker EnvironmentMarker = new("WormSwarm.Environment");

        private NativeArray<float3> accelerations;
        private NativeArray<float3> corrections;
        private NativeArray<int> resolvedCounts;
        private NativeArray<int> totals;
        private NativeArray<WormJobData> wormJobs;
        private NativeArray<CapsuleData> obstacles;
        private float time;
        private int stepIndex;
        private bool anyScaled;
        private bool longStep;
        private readonly int[] groupIntervals = new int[LodGroups];
        private bool disposed;

        public WormSimulation(WormSwarmSettings settings) : this(settings, settings.wormCount, settings.pointsPerWorm)
        {
        }

        public WormSimulation(WormSwarmSettings settings, int wormCount, int pointsPerWorm)
        {
            if (settings == null)
                throw new ArgumentNullException(nameof(settings));

            Settings = settings;
            WormCount = Mathf.Max(1, wormCount);
            PointsPerWorm = Mathf.Clamp(pointsPerWorm, WormSwarmSettings.MinPointsPerWorm, WormSwarmSettings.MaxPointsPerWorm);
            PointCount = WormCount * PointsPerWorm;

            Worms = new WormData[WormCount];
            Positions = new NativeArray<Vector3>(PointCount, Allocator.Persistent);
            Previous = new NativeArray<Vector3>(PointCount, Allocator.Persistent);
            ContactNormals = new NativeArray<Vector3>(PointCount, Allocator.Persistent);
            Radii = new NativeArray<float>(PointCount, Allocator.Persistent);
            InverseMass = new NativeArray<float>(PointCount, Allocator.Persistent);
            PointWorm = new NativeArray<int>(PointCount, Allocator.Persistent);
            PointActive = new NativeArray<byte>(PointCount, Allocator.Persistent);
            Grounded = new NativeArray<byte>(PointCount, Allocator.Persistent);
            WallNormals = new NativeArray<float3>(PointCount, Allocator.Persistent);
            PointScale = new NativeArray<float>(PointCount, Allocator.Persistent);
            WormDirty = new NativeArray<byte>(WormCount, Allocator.Persistent);
            Points = Positions.Reinterpret<float3>();
            PreviousPoints = Previous.Reinterpret<float3>();
            Normals = ContactNormals.Reinterpret<float3>();

            accelerations = new NativeArray<float3>(PointCount, Allocator.Persistent);
            corrections = new NativeArray<float3>(PointCount, Allocator.Persistent);
            resolvedCounts = new NativeArray<int>(PointCount, Allocator.Persistent);
            totals = new NativeArray<int>(CounterSlot.Count, Allocator.Persistent);
            wormJobs = new NativeArray<WormJobData>(WormCount, Allocator.Persistent);
            obstacles = new NativeArray<CapsuleData>(MaxObstacles, Allocator.Persistent);
            Grid = new SpatialHashGrid(PointCount, settings.GridBucketsPowerOfTwo);
        }

        public WormSwarmSettings Settings { get; }
        public int WormCount { get; }
        public int PointsPerWorm { get; }
        public int PointCount { get; }
        public int AliveCount { get; private set; }
        public float Time => time;
        public bool IsDisposed => disposed;

        public WormData[] Worms { get; }

        public NativeArray<Vector3> Positions;
        public NativeArray<Vector3> Previous;
        public NativeArray<Vector3> ContactNormals;
        public NativeArray<float> Radii;
        public NativeArray<float> InverseMass;
        public NativeArray<int> PointWorm;
        public NativeArray<byte> PointActive;
        public NativeArray<byte> Grounded;
        public NativeArray<float3> WallNormals;
        public NativeArray<float> PointScale;
        public NativeArray<byte> WormDirty;
        public NativeArray<float3> Points;
        public NativeArray<float3> PreviousPoints;
        public NativeArray<float3> Normals;

        public SpatialHashGrid Grid { get; }
        public bool WormCollisionsEnabled { get; set; } = true;
        public int CollisionPairs { get; private set; }
        public int CollisionPairOverflow { get; private set; }
        public IEnvironmentCollider Environment { get; set; }
        public IEnvironmentCollider SecondaryEnvironment { get; set; }
        public int ObstacleCount { get; private set; }
        public bool HasLodReference { get; set; }
        public Vector3 LodReference { get; set; }

        public SwarmStats Stats;

        public Vector3 Up
        {
            get
            {
                Vector3 gravity = Settings.gravity;
                return gravity.sqrMagnitude > 1e-6f ? -gravity.normalized : Vector3.up;
            }
        }

        public void Spawn(Vector3 center, float radius, int seed)
        {
            System.Random random = new(seed);
            WormSwarmSettings s = Settings;

            for (int w = 0; w < WormCount; w++)
            {
                float segment = s.segmentLength * (1f + Range(random, -s.segmentLengthVariation, s.segmentLengthVariation));
                float bodyRadius = s.bodyRadius * (1f + Range(random, -s.bodyRadiusVariation, s.bodyRadiusVariation));
                float angle = Range(random, 0f, Mathf.PI * 2f);
                Vector3 heading = new(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                Vector2 disc = RandomInDisc(random) * radius;
                Vector3 head = center + new Vector3(disc.x, bodyRadius, disc.y);

                ref WormData worm = ref Worms[w];
                worm = new WormData
                {
                    FirstPoint = w * PointsPerWorm,
                    PointCount = PointsPerWorm,
                    SegmentLength = segment,
                    Radius = bodyRadius,
                    Speed = s.moveSpeed * (1f + Range(random, -s.moveSpeedVariation, s.moveSpeedVariation)),
                    WiggleFrequency = s.wiggleFrequency * (1f + Range(random, -s.wiggleFrequencyVariation, s.wiggleFrequencyVariation)),
                    Phase = Range(random, 0f, Mathf.PI * 2f),
                    PaletteU = (random.Next(WormPalette.Variants) + 0.5f) / WormPalette.Variants,
                    Alive = true,
                    Health = s.healthPerWorm,
                    SpeedMultiplier = 1f,
                    FormationOffset = RandomOffset(random, s.formationSpread),
                    ProgressAnchor = head,
                    LodInterval = 1,
                    LodScale = 1f,
                    LastDelta = s.fixedTimestep
                };
                WormDirty[w] = 1;

                for (int k = 0; k < PointsPerWorm; k++)
                {
                    int i = worm.FirstPoint + k;
                    Vector3 position = head - heading * (segment * k);
                    Positions[i] = position;
                    Previous[i] = position;
                    Radii[i] = bodyRadius * Taper(k, PointsPerWorm, s.headTaper, s.tailTaper);
                    InverseMass[i] = 1f;
                    PointWorm[i] = w;
                    PointActive[i] = 1;
                    PointScale[i] = 1f;
                    Grounded[i] = 0;
                    ContactNormals[i] = Vector3.up;
                    WallNormals[i] = new float3(0f, 1f, 0f);
                }
            }

            AliveCount = WormCount;
        }

        public void Step(float deltaTime)
        {
            longStep = deltaTime > Settings.fixedTimestep * 1.01f;
            using (StepMarker.Auto())
            {
                int substeps = Mathf.Max(1, Settings.substeps);
                float substep = deltaTime / substeps;
                Stats.CollisionChecks = 0;
                Stats.ResolvedCollisions = 0;
                Stats.EnvironmentQueries = 0;
                Stats.SdfPoints = 0;
                CollisionPairs = 0;
                CollisionPairOverflow = 0;

                PrepareWormJobs(deltaTime);
                if (Stats.UpdatedWorms == 0)
                {
                    time += deltaTime;
                    return;
                }

                new LodExpandJob
                {
                    Worms = wormJobs,
                    PointWorm = PointWorm,
                    Active = PointActive,
                    Positions = Points,
                    Previous = PreviousPoints,
                    Scale = PointScale
                }.ScheduleParallel(PointCount, PointBatch, default).Complete();
                new ResetCountersJob { Resolved = resolvedCounts, Totals = totals }.Run();

                (Environment as ScheduledCollisionSolver)?.Prepare(this, deltaTime);
                for (int s = 0; s < substeps; s++)
                    Substep(substep, s == 0);

                new SumResolvedJob { Resolved = resolvedCounts, Totals = totals }.Run();
                Stats.ResolvedCollisions = totals[CounterSlot.Resolved];
                Stats.CollisionChecks = totals[CounterSlot.Checks];
                Stats.SdfPoints += totals[CounterSlot.Clean];
                CollisionPairs = totals[CounterSlot.Pairs];
                CollisionPairOverflow = totals[CounterSlot.Overflow];
            }
        }

        public void SetObstacle(int index, Vector3 start, Vector3 end, float radius)
        {
            float3 segment = end - start;
            float lengthSquared = math.lengthsq(segment);
            obstacles[index] = new CapsuleData
            {
                Start = start,
                Segment = segment,
                InverseLengthSquared = lengthSquared > 1e-8f ? 1f / lengthSquared : 0f,
                Radius = radius
            };
            ObstacleCount = Mathf.Max(ObstacleCount, index + 1);
        }

        public void ClearObstacles()
        {
            ObstacleCount = 0;
        }

        public void MarkContact(int point, Vector3 normal)
        {
            SimulationMath.MarkContact(Grounded, Normals, WallNormals, point, normal, ContactKind.Surface);
        }

        public bool Kill(int worm)
        {
            ref WormData data = ref Worms[worm];
            if (!data.Alive)
                return false;

            data.Alive = false;
            data.Health = 0f;
            for (int i = data.FirstPoint; i < data.FirstPoint + data.PointCount; i++)
            {
                PointActive[i] = 0;
                PointScale[i] = 0f;
            }

            AliveCount--;
            return true;
        }

        public void Capture(List<float> health, List<Vector3> points)
        {
            foreach (WormData worm in Worms)
            {
                health.Add(worm.Alive ? worm.Health : 0f);
                if (!worm.Alive)
                    continue;

                for (int i = worm.FirstPoint; i < worm.FirstPoint + worm.PointCount; i++)
                    points.Add(Positions[i]);
            }
        }

        public bool Restore(IReadOnlyList<float> health, IReadOnlyList<Vector3> points)
        {
            int alive = 0;
            foreach (float value in health)
            {
                if (value > 0f)
                    alive++;
            }

            if (health.Count != WormCount || points.Count != alive * PointsPerWorm)
                return false;

            int next = 0;
            for (int w = 0; w < WormCount; w++)
            {
                if (health[w] <= 0f)
                {
                    Kill(w);
                    continue;
                }

                ref WormData worm = ref Worms[w];
                worm.Health = health[w];
                worm.ProgressAnchor = points[next];
                for (int i = worm.FirstPoint; i < worm.FirstPoint + worm.PointCount; i++)
                {
                    Positions[i] = points[next];
                    Previous[i] = points[next];
                    next++;
                }

                WormDirty[w] = 1;
            }

            return true;
        }

        public Vector3 HeadPosition(int worm) => Positions[Worms[worm].FirstPoint];

        public static float Taper(int index, int count, float headTaper, float tailTaper)
        {
            float t = count > 1 ? index / (count - 1f) : 0f;
            if (t < 0.2f)
                return Mathf.Lerp(headTaper, 1f, Mathf.SmoothStep(0f, 1f, t / 0.2f));

            return Mathf.Lerp(1f, tailTaper, Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.8f));
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            Positions.Dispose();
            Previous.Dispose();
            ContactNormals.Dispose();
            WallNormals.Dispose();
            Radii.Dispose();
            InverseMass.Dispose();
            PointWorm.Dispose();
            PointActive.Dispose();
            Grounded.Dispose();
            PointScale.Dispose();
            WormDirty.Dispose();
            accelerations.Dispose();
            corrections.Dispose();
            resolvedCounts.Dispose();
            totals.Dispose();
            wormJobs.Dispose();
            obstacles.Dispose();
            Grid.Dispose();
        }

        public float LastSubstep(in WormData worm)
        {
            float delta = worm.LastDelta > 0f ? worm.LastDelta : Settings.fixedTimestep;
            return delta / Mathf.Max(1, Settings.substeps);
        }

        public bool IsLeaping(int worm) => Worms[worm].LeapTimer > 0f || Worms[worm].LeapWindup > 0f;

        public Vector3 BodyCenter(int worm)
        {
            WormData data = Worms[worm];
            Vector3 sum = Vector3.zero;
            for (int i = data.FirstPoint; i < data.FirstPoint + data.PointCount; i++)
                sum += Positions[i];
            return sum / Mathf.Max(1, data.PointCount);
        }

        public void Launch(int worm, Vector3 velocity, float flightTime, float windup = 0f)
        {
            ref WormData data = ref Worms[worm];
            if (!data.Alive)
                return;

            data.LeapVelocity = velocity;
            data.LeapFlight = Mathf.Max(0f, flightTime);
            if (windup > 0f)
            {
                data.LeapWindup = windup;
                return;
            }

            Release(ref data);
        }

        private void Release(ref WormData data)
        {
            float substep = LastSubstep(data);
            Vector3 displacement = data.LeapVelocity * substep;
            for (int i = data.FirstPoint; i < data.FirstPoint + data.PointCount; i++)
                Previous[i] = Positions[i] - displacement;

            data.LeapTimer = data.LeapFlight;
            data.LeapElapsed = 0f;
            data.LeapWindup = 0f;
        }

        private void PrepareWormJobs(float deltaTime)
        {
            WormSwarmSettings s = Settings;
            float bendRest = 2f * Mathf.Cos(MaxBendAngle * 0.5f * Mathf.Deg2Rad);
            bool lod = s.enableLod && HasLodReference;
            float nearSquared = s.lodNearDistance * s.lodNearDistance;
            float farSquared = s.lodFarDistance * s.lodFarDistance;
            int midInterval = Mathf.Max(1, s.lodMidInterval);
            int farInterval = Mathf.Max(midInterval, s.lodFarInterval);
            Vector3 reference = LodReference;
            int near = 0;
            int mid = 0;
            int far = 0;
            int updated = 0;
            anyScaled = false;
            stepIndex++;

            for (int g = 0; g < LodGroups; g++)
                groupIntervals[g] = farInterval;

            if (lod)
            {
                for (int w = 0; w < WormCount; w++)
                {
                    ref WormData worm = ref Worms[w];
                    if (!worm.Alive)
                        continue;

                    float distanceSquared = (Positions[worm.FirstPoint] - reference).sqrMagnitude;
                    int interval = distanceSquared > farSquared ? farInterval : distanceSquared > nearSquared ? midInterval : 1;
                    int group = LodGroup(worm.Group);
                    groupIntervals[group] = Mathf.Min(groupIntervals[group], interval);
                }
            }

            for (int w = 0; w < WormCount; w++)
            {
                ref WormData worm = ref Worms[w];
                float scale = 0f;
                float ratio = 1f;
                if (worm.LeapWindup > 0f)
                {
                    worm.LeapWindup -= deltaTime;
                    if (worm.LeapWindup <= 0f && worm.Alive)
                        Release(ref worm);
                }
                else if (worm.LeapTimer > 0f)
                {
                    worm.LeapTimer -= deltaTime;
                    worm.LeapElapsed += deltaTime;
                }

                if (worm.Alive)
                {
                    int group = LodGroup(worm.Group);
                    int interval = lod ? groupIntervals[group] : 1;

                    if (interval == 1)
                        near++;
                    else if (interval == farInterval)
                        far++;
                    else
                        mid++;

                    worm.LodInterval = interval;
                    worm.LodPending++;
                    if (worm.LodPending >= interval || (stepIndex + group) % interval == 0)
                    {
                        scale = worm.LodPending;
                        float effective = deltaTime * scale;
                        ratio = worm.LastDelta > 0f ? effective / worm.LastDelta : 1f;
                        worm.LastDelta = effective;
                        worm.LodScale = scale;
                        worm.LodPending = 0;
                        WormDirty[w] = 1;
                        updated++;
                        anyScaled |= scale > 1f;
                    }
                }

                wormJobs[w] = new WormJobData
                {
                    FirstPoint = worm.FirstPoint,
                    PointCount = worm.PointCount,
                    SegmentLength = worm.SegmentLength,
                    BendRestLength = worm.SegmentLength * bendRest,
                    Speed = Mathf.Min(worm.Speed * worm.SpeedMultiplier, s.maxCrawlSpeed),
                    WiggleFrequency = worm.WiggleFrequency,
                    Phase = worm.Phase,
                    UnstickTimer = worm.UnstickTimer,
                    Scale = scale,
                    VelocityRatio = ratio,
                    Target = worm.Target,
                    UnstickDirection = worm.UnstickDirection,
                    Alive = worm.Alive ? (byte)1 : (byte)0,
                    HasTarget = worm.HasTarget ? (byte)1 : (byte)0,
                    Leaping = worm.LeapTimer > 0f ? (byte)1 : (byte)0,
                    Launching = worm.LeapTimer > 0f && worm.LeapElapsed < LaunchWindow ? (byte)1 : (byte)0,
                    Winding = worm.LeapWindup > 0f ? (byte)1 : (byte)0,
                    Rear = worm.RearWeight
                };
            }

            Stats.NearWorms = near;
            Stats.MidWorms = mid;
            Stats.FarWorms = far;
            Stats.UpdatedWorms = updated;
        }

        private static int LodGroup(int group) => group < 0 ? 0 : group % LodGroups;

        private StepConstants BuildConstants(float deltaTime)
        {
            WormSwarmSettings s = Settings;
            return new StepConstants
            {
                Gravity = s.gravity,
                Up = Up,
                DeltaTime = deltaTime,
                InverseDeltaTime = 1f / deltaTime,
                Time = time,
                Keep = Mathf.Exp(-s.damping * deltaTime),
                MaxStep = s.maxPointSpeed * deltaTime,
                Acceleration = s.acceleration,
                WiggleAmplitude = s.wiggleAmplitude,
                WavePhasePerPoint = s.wavePhasePerPoint,
                FrictionAlong = s.frictionAlong,
                BodyPush = s.bodyPush,
                KeepAlong = Mathf.Exp(-s.frictionAlong * deltaTime),
                KeepLateral = Mathf.Exp(-s.frictionLateral * deltaTime),
                BendingStiffness = s.bendingStiffness,
                CollisionStiffness = s.collisionStiffness,
                Climbing = s.climbing,
                Adhesion = s.climbing ? s.adhesion : 0f,
                SurfaceGravity = s.climbing ? s.surfaceGravity : 1f,
                PileGravity = s.climbing ? s.pileGravity : 1f,
                RearInterval = s.rearInterval,
                RearDuration = s.rearDuration,
                RearLift = s.rearLift,
                RearLength = s.rearLength,
                LeapWiggle = s.leapWiggle
            };
        }

        private void Substep(float deltaTime, bool rebuildNeighbors)
        {
            StepConstants constants = BuildConstants(deltaTime);
            ScheduledCollisionSolver scheduled = Environment as ScheduledCollisionSolver;
            JobHandle handle;

            using (JobsMarker.Auto())
            {
                handle = new ForcesJob
                {
                    Worms = wormJobs,
                    Positions = Points,
                    Previous = PreviousPoints,
                    ContactNormals = Normals,
                    WallNormals = WallNormals,
                    Grounded = Grounded,
                    Accelerations = accelerations,
                    Constants = constants
                }.ScheduleParallel(WormCount, WormBatch, default);

                handle = new IntegrateJob
                {
                    Positions = Points,
                    Previous = PreviousPoints,
                    Accelerations = accelerations,
                    Active = PointActive,
                    Scale = PointScale,
                    Grounded = Grounded,
                    Constants = constants
                }.ScheduleParallel(PointCount, PointBatch, handle);

                if (WormCollisionsEnabled && rebuildNeighbors)
                {
                    handle = Grid.ScheduleBuild(Points, Radii, PointWorm, PointActive, PointCount, Settings.gridCellSize, handle);
                    handle = Grid.ScheduleNeighbors(Points, Radii, PointWorm, PointScale, PointCount, Settings.gridCellSize,
                        Settings.PairMargin, handle);
                    handle = Grid.ScheduleSumCounters(totals, PointCount, handle);
                }

                for (int iteration = 0; iteration < Settings.solverIterations; iteration++)
                {
                    handle = new ConstraintJob
                    {
                        Worms = wormJobs,
                        InverseMass = InverseMass,
                        Positions = Points,
                        BendingStiffness = constants.BendingStiffness
                    }.ScheduleParallel(WormCount, WormBatch, handle);

                    if (WormCollisionsEnabled)
                    {
                        handle = new CollisionGatherJob
                        {
                            Positions = Points,
                            Radii = Radii,
                            InverseMass = InverseMass,
                            Scale = PointScale,
                            Neighbors = Grid.Neighbors,
                            NeighborCounts = Grid.NeighborCounts,
                            Corrections = corrections,
                            Grounded = Grounded,
                            ContactNormals = Normals,
                            WallNormals = WallNormals,
                            Resolved = resolvedCounts,
                            Stiffness = constants.CollisionStiffness,
                            SupportY = constants.Climbing ? StepConstants.PileSupportNormalY : StepConstants.SupportNormalY
                        }.ScheduleParallel(PointCount, PointBatch, handle);
                    }

                    handle = new ApplyCorrectionsJob
                    {
                        Positions = Points,
                        Corrections = corrections,
                        Radii = Radii,
                        Scale = PointScale,
                        Obstacles = obstacles,
                        Grounded = Grounded,
                        ContactNormals = Normals,
                        WallNormals = WallNormals,
                        ObstacleCount = ObstacleCount,
                        UseCorrections = WormCollisionsEnabled
                    }.ScheduleParallel(PointCount, PointBatch, handle);
                }

                if (anyScaled || longStep)
                {
                    for (int pass = 0; pass < ScaledConstraintPasses; pass++)
                    {
                        handle = new ConstraintJob
                        {
                            Worms = wormJobs,
                            InverseMass = InverseMass,
                            Positions = Points,
                            BendingStiffness = constants.BendingStiffness,
                            MinScale = longStep ? 0f : 1.5f
                        }.ScheduleParallel(WormCount, WormBatch, handle);
                    }
                }

                if (scheduled != null)
                    handle = scheduled.Schedule(this, totals, handle);

                handle.Complete();
            }

            using (EnvironmentMarker.Auto())
            {
                if (scheduled != null)
                    scheduled.ResolveFallback(this, totals);
                else
                    Environment?.Resolve(this, deltaTime);

                SecondaryEnvironment?.Resolve(this, deltaTime);
            }

            new FrictionJob
            {
                Positions = Points,
                Scale = PointScale,
                Grounded = Grounded,
                ContactNormals = Normals,
                PointWorm = PointWorm,
                Worms = wormJobs,
                Previous = PreviousPoints,
                KeepAlong = constants.KeepAlong,
                KeepLateral = constants.KeepLateral
            }.ScheduleParallel(PointCount, PointBatch, default).Complete();

            time += deltaTime;
        }

        private static Vector3 RandomOffset(System.Random random, float radius)
        {
            Vector2 disc = RandomInDisc(random) * radius;
            return new Vector3(disc.x, 0f, disc.y);
        }

        private static Vector2 RandomInDisc(System.Random random)
        {
            float angle = Range(random, 0f, Mathf.PI * 2f);
            float distance = Mathf.Sqrt((float)random.NextDouble());
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
        }

        private static float Range(System.Random random, float min, float max)
        {
            return min + (float)random.NextDouble() * (max - min);
        }
    }
}
