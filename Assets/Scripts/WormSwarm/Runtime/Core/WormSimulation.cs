using System;
using Unity.Profiling;
using UnityEngine;

namespace RUSH.WormSwarm
{
    public sealed class WormSimulation
    {
        public const int MaxObstacles = 4;

        private const float SteeringResponse = 6f;
        private const float AirControl = 0.25f;
        private const float IdleActivity = 0.3f;
        private const float UnstickLift = 8f;
        private const float MaxBendAngle = 70f;

        private static readonly ProfilerMarker StepMarker = new("WormSwarm.Step");
        private static readonly ProfilerMarker ForcesMarker = new("WormSwarm.Forces");
        private static readonly ProfilerMarker ConstraintsMarker = new("WormSwarm.Constraints");
        private static readonly ProfilerMarker EnvironmentMarker = new("WormSwarm.Environment");
        private static readonly ProfilerMarker FrictionMarker = new("WormSwarm.Friction");

        private readonly Vector3[] accelerations;
        private readonly PointCollisionSolver pointCollisions;
        private readonly CapsuleObstacle[] obstacles = new CapsuleObstacle[MaxObstacles];
        private float time;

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
            Positions = new Vector3[PointCount];
            Previous = new Vector3[PointCount];
            Radii = new float[PointCount];
            InverseMass = new float[PointCount];
            PointWorm = new int[PointCount];
            PointActive = new byte[PointCount];
            Grounded = new byte[PointCount];
            ContactNormals = new Vector3[PointCount];
            accelerations = new Vector3[PointCount];
            Grid = new SpatialHashGrid(PointCount, settings.GridBucketsPowerOfTwo, settings.gridCellSize);
            pointCollisions = new PointCollisionSolver(PointCount);
        }

        public WormSwarmSettings Settings { get; }
        public int WormCount { get; }
        public int PointsPerWorm { get; }
        public int PointCount { get; }
        public int AliveCount { get; private set; }
        public float Time => time;

        public WormData[] Worms { get; }
        public Vector3[] Positions { get; }
        public Vector3[] Previous { get; }
        public float[] Radii { get; }
        public float[] InverseMass { get; }
        public int[] PointWorm { get; }
        public byte[] PointActive { get; }
        public byte[] Grounded { get; }
        public Vector3[] ContactNormals { get; }

        public SpatialHashGrid Grid { get; }
        public bool WormCollisionsEnabled { get; set; } = true;
        public int CollisionPairs => pointCollisions.PairCount;
        public int CollisionPairOverflow => pointCollisions.Overflow;
        public IEnvironmentCollider Environment { get; set; }
        public IEnvironmentCollider SecondaryEnvironment { get; set; }
        public int ObstacleCount { get; private set; }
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
                    FrameNormal = Vector3.up
                };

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
                    Grounded[i] = 0;
                    ContactNormals[i] = Vector3.up;
                }
            }

            AliveCount = WormCount;
        }

        public void Step(float deltaTime)
        {
            using (StepMarker.Auto())
            {
                int substeps = Mathf.Max(1, Settings.substeps);
                float substep = deltaTime / substeps;
                Stats.CollisionChecks = 0;
                Stats.ResolvedCollisions = 0;
                Stats.EnvironmentQueries = 0;
                Stats.SdfPoints = 0;

                for (int s = 0; s < substeps; s++)
                    Substep(substep);
            }
        }

        public void SetObstacle(int index, Vector3 start, Vector3 end, float radius)
        {
            obstacles[index] = new CapsuleObstacle(start, end, radius);
            ObstacleCount = Mathf.Max(ObstacleCount, index + 1);
        }

        public void ClearObstacles()
        {
            ObstacleCount = 0;
        }

        public void MarkContact(int point, Vector3 normal)
        {
            if (Grounded[point] == 0 || normal.y > ContactNormals[point].y)
                ContactNormals[point] = normal;

            Grounded[point] = 1;
        }

        public bool Kill(int worm)
        {
            ref WormData data = ref Worms[worm];
            if (!data.Alive)
                return false;

            data.Alive = false;
            data.Health = 0f;
            for (int i = data.FirstPoint; i < data.FirstPoint + data.PointCount; i++)
                PointActive[i] = 0;

            AliveCount--;
            return true;
        }

        public Vector3 HeadPosition(int worm) => Positions[Worms[worm].FirstPoint];

        public Vector3 Tangent(int point)
        {
            WormData worm = Worms[PointWorm[point]];
            int k = point - worm.FirstPoint;
            Vector3 direction = k == 0 ? Positions[point] - Positions[point + 1] : Positions[point - 1] - Positions[point];
            float length = direction.magnitude;
            return length > 1e-6f ? direction / length : Vector3.forward;
        }

        public static float Taper(int index, int count, float headTaper, float tailTaper)
        {
            float t = count > 1 ? index / (count - 1f) : 0f;
            if (t < 0.2f)
                return Mathf.Lerp(headTaper, 1f, Mathf.SmoothStep(0f, 1f, t / 0.2f));

            return Mathf.Lerp(1f, tailTaper, Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.8f));
        }

        private void Substep(float deltaTime)
        {
            ComputeAccelerations(deltaTime);
            Array.Clear(Grounded, 0, PointCount);

            float damping = 1f - Mathf.Exp(-Settings.damping * deltaTime);
            VerletSolver.Integrate(Positions, Previous, accelerations, PointActive, PointCount, deltaTime, damping, Settings.maxPointSpeed);

            if (WormCollisionsEnabled)
            {
                Grid.CellSize = Settings.gridCellSize;
                Grid.Build(Positions, PointActive, PointCount);
                pointCollisions.CollectPairs(this, Grid, Settings.PairMargin);
            }

            using (ConstraintsMarker.Auto())
            {
                float bendRest = 2f * Mathf.Cos(MaxBendAngle * 0.5f * Mathf.Deg2Rad);
                for (int iteration = 0; iteration < Settings.solverIterations; iteration++)
                {
                    for (int w = 0; w < WormCount; w++)
                    {
                        ref WormData worm = ref Worms[w];
                        if (!worm.Alive)
                            continue;

                        ConstraintSolver.SolveWorm(Positions, InverseMass, worm.FirstPoint, worm.PointCount,
                            worm.SegmentLength, worm.SegmentLength * bendRest, Settings.bendingStiffness);
                    }

                    if (WormCollisionsEnabled)
                        pointCollisions.Solve(this, Settings.collisionStiffness);

                    SolveObstacles();
                }
            }

            using (EnvironmentMarker.Auto())
            {
                Environment?.Resolve(this, deltaTime);
                SecondaryEnvironment?.Resolve(this, deltaTime);
            }

            ApplyFriction(deltaTime);
            time += deltaTime;
        }

        private void ComputeAccelerations(float deltaTime)
        {
            using (ForcesMarker.Auto())
            {
                WormSwarmSettings s = Settings;
                Vector3 gravity = s.gravity;
                Vector3 up = Up;
                float inverseDelta = 1f / deltaTime;
                float wave = Mathf.PI * 2f;

                for (int w = 0; w < WormCount; w++)
                {
                    ref WormData worm = ref Worms[w];
                    if (!worm.Alive)
                        continue;

                    int first = worm.FirstPoint;
                    int count = worm.PointCount;
                    Vector3 head = Positions[first];
                    Vector3 headTangent = Normalized(head - Positions[first + 1], Vector3.forward);
                    bool headGrounded = Grounded[first] != 0 || Grounded[first + 1] != 0;
                    float control = headGrounded ? 1f : AirControl;
                    float activity = worm.HasTarget || worm.UnstickTimer > 0f ? 1f : IdleActivity;

                    Vector3 steering = Vector3.zero;
                    if (worm.UnstickTimer > 0f || worm.HasTarget)
                    {
                        Vector3 surface = headGrounded ? ContactNormals[Grounded[first] != 0 ? first : first + 1] : up;
                        Vector3 desired = worm.UnstickTimer > 0f ? worm.UnstickDirection : Planar(worm.Target - head, up);
                        desired = Normalized(Planar(Normalized(desired, Planar(headTangent, up)), surface), Planar(headTangent, up));
                        Vector3 velocity = (head - Previous[first]) * inverseDelta;
                        Vector3 planarVelocity = Planar(velocity, surface);
                        Vector3 desiredVelocity = desired * (worm.Speed * worm.SpeedMultiplier);
                        steering = Vector3.ClampMagnitude((desiredVelocity - planarVelocity) * SteeringResponse, s.acceleration) * control;
                    }

                    float omega = wave * worm.WiggleFrequency;
                    float push = s.frictionAlong * worm.Speed * worm.SpeedMultiplier * s.bodyPush * activity;
                    for (int k = 0; k < count; k++)
                    {
                        int i = first + k;
                        Vector3 tangent = k == 0 ? headTangent : Normalized(Positions[i - 1] - Positions[i], headTangent);
                        Vector3 lateral = Vector3.Cross(up, tangent);
                        float lateralLength = lateral.magnitude;
                        Vector3 acceleration = gravity;

                        if (lateralLength > 1e-4f)
                        {
                            float envelope = 0.35f + 0.65f * Mathf.Sin(Mathf.PI * (k + 0.5f) / count);
                            float phase = omega * time + worm.Phase - k * s.wavePhasePerPoint;
                            acceleration += lateral * (s.wiggleAmplitude * activity * envelope * Mathf.Sin(phase) / lateralLength);
                        }

                        if (Grounded[i] != 0)
                            acceleration += tangent * push;

                        accelerations[i] = acceleration;
                    }

                    accelerations[first] += steering;
                    if (worm.UnstickTimer > 0f)
                        accelerations[first] += up * UnstickLift;
                }
            }
        }

        private void SolveObstacles()
        {
            for (int o = 0; o < ObstacleCount; o++)
            {
                CapsuleObstacle obstacle = obstacles[o];
                for (int i = 0; i < PointCount; i++)
                {
                    if (PointActive[i] == 0)
                        continue;

                    Vector3 position = Positions[i];
                    Vector3 closest = obstacle.ClosestPoint(position);
                    Vector3 offset = position - closest;
                    float minimum = obstacle.Radius + Radii[i];
                    float distanceSquared = offset.sqrMagnitude;
                    if (distanceSquared >= minimum * minimum)
                        continue;

                    float distance = Mathf.Sqrt(distanceSquared);
                    Vector3 normal = distance > 1e-5f ? offset / distance : Vector3.up;
                    Positions[i] = closest + normal * minimum;
                    MarkContact(i, normal);
                }
            }
        }

        private void ApplyFriction(float deltaTime)
        {
            using (FrictionMarker.Auto())
            {
                float keepAlong = Mathf.Exp(-Settings.frictionAlong * deltaTime);
                float keepLateral = Mathf.Exp(-Settings.frictionLateral * deltaTime);

                for (int i = 0; i < PointCount; i++)
                {
                    if (PointActive[i] == 0 || Grounded[i] == 0)
                        continue;

                    Vector3 normal = ContactNormals[i];
                    Vector3 velocity = Positions[i] - Previous[i];
                    float normalSpeed = Vector3.Dot(velocity, normal);
                    Vector3 tangential = velocity - normal * normalSpeed;
                    Vector3 bodyDirection = Tangent(i);
                    Vector3 along = bodyDirection * Vector3.Dot(tangential, bodyDirection);
                    Vector3 lateral = tangential - along;
                    Vector3 filtered = along * keepAlong + lateral * keepLateral + normal * Mathf.Max(0f, normalSpeed);
                    Previous[i] = Positions[i] - filtered;
                }
            }
        }

        private static Vector3 Planar(Vector3 vector, Vector3 up) => vector - up * Vector3.Dot(vector, up);

        private static Vector3 Normalized(Vector3 vector, Vector3 fallback)
        {
            float length = vector.magnitude;
            return length > 1e-6f ? vector / length : fallback;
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

        private readonly struct CapsuleObstacle
        {
            private readonly Vector3 start;
            private readonly Vector3 segment;
            private readonly float inverseLengthSquared;

            public CapsuleObstacle(Vector3 start, Vector3 end, float radius)
            {
                this.start = start;
                segment = end - start;
                float lengthSquared = segment.sqrMagnitude;
                inverseLengthSquared = lengthSquared > 1e-8f ? 1f / lengthSquared : 0f;
                Radius = radius;
            }

            public float Radius { get; }

            public Vector3 ClosestPoint(Vector3 point)
            {
                float t = Mathf.Clamp01(Vector3.Dot(point - start, segment) * inverseLengthSquared);
                return start + segment * t;
            }
        }
    }
}
