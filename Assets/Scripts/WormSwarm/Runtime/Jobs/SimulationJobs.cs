using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace RUSH.WormSwarm
{
    public struct WormJobData
    {
        public int FirstPoint;
        public int PointCount;
        public float SegmentLength;
        public float BendRestLength;
        public float Speed;
        public float WiggleFrequency;
        public float Phase;
        public float UnstickTimer;
        public float Scale;
        public float VelocityRatio;
        public float3 Target;
        public float3 UnstickDirection;
        public byte Alive;
        public byte HasTarget;
    }

    public struct CapsuleData
    {
        public float3 Start;
        public float3 Segment;
        public float InverseLengthSquared;
        public float Radius;

        public float3 ClosestPoint(float3 point)
        {
            float t = math.saturate(math.dot(point - Start, Segment) * InverseLengthSquared);
            return Start + Segment * t;
        }
    }

    public struct StepConstants
    {
        public const float SteeringResponse = 6f;
        public const float AirControl = 0.25f;
        public const float IdleActivity = 0.3f;
        public const float UnstickLift = 8f;
        public const float SupportNormalY = 0.5f;

        public float3 Gravity;
        public float3 Up;
        public float DeltaTime;
        public float InverseDeltaTime;
        public float Time;
        public float Keep;
        public float MaxStep;
        public float Acceleration;
        public float WiggleAmplitude;
        public float WavePhasePerPoint;
        public float FrictionAlong;
        public float BodyPush;
        public float KeepAlong;
        public float KeepLateral;
        public float BendingStiffness;
        public float CollisionStiffness;
    }

    public static class SimulationMath
    {
        public static float3 Normalized(float3 value, float3 fallback)
        {
            float length = math.length(value);
            return length > 1e-6f ? value / length : fallback;
        }

        public static float3 Planar(float3 value, float3 up) => value - up * math.dot(value, up);

        public static float3 ClampLength(float3 value, float max)
        {
            float length = math.length(value);
            return length > max && length > 1e-6f ? value * (max / length) : value;
        }

        public static void MarkContact(NativeArray<byte> grounded, NativeArray<float3> normals, int point, float3 normal)
        {
            if (grounded[point] == 0 || normal.y > normals[point].y)
                normals[point] = normal;

            grounded[point] = 1;
        }
    }

    [BurstCompile]
    public struct ForcesJob : IJobFor
    {
        [ReadOnly] public NativeArray<WormJobData> Worms;
        [ReadOnly] public NativeArray<float3> Positions;
        [ReadOnly] public NativeArray<float3> Previous;
        [ReadOnly] public NativeArray<float3> ContactNormals;
        [ReadOnly] public NativeArray<byte> Grounded;
        [NativeDisableParallelForRestriction] public NativeArray<float3> Accelerations;
        public StepConstants Constants;

        public void Execute(int w)
        {
            WormJobData worm = Worms[w];
            if (worm.Alive == 0 || worm.Scale <= 0f)
                return;

            StepConstants c = Constants;
            int first = worm.FirstPoint;
            int count = worm.PointCount;
            float3 up = c.Up;
            float3 head = Positions[first];
            float3 headTangent = SimulationMath.Normalized(head - Positions[first + 1], new float3(0f, 0f, 1f));
            bool headGrounded = Grounded[first] != 0 || Grounded[first + 1] != 0;
            bool unsticking = worm.UnstickTimer > 0f;
            float control = headGrounded ? 1f : StepConstants.AirControl;
            float activity = worm.HasTarget != 0 || unsticking ? 1f : StepConstants.IdleActivity;

            float3 steering = float3.zero;
            if (unsticking || worm.HasTarget != 0)
            {
                float3 surface = headGrounded ? ContactNormals[Grounded[first] != 0 ? first : first + 1] : up;
                float3 fallback = SimulationMath.Planar(headTangent, up);
                float3 desired = unsticking ? worm.UnstickDirection : SimulationMath.Planar(worm.Target - head, up);
                desired = SimulationMath.Normalized(SimulationMath.Planar(SimulationMath.Normalized(desired, fallback), surface), fallback);
                float3 velocity = (head - Previous[first]) * (c.InverseDeltaTime / worm.Scale);
                float3 planarVelocity = SimulationMath.Planar(velocity, surface);
                steering = SimulationMath.ClampLength((desired * worm.Speed - planarVelocity) * StepConstants.SteeringResponse, c.Acceleration) * control;
            }

            float omega = 2f * math.PI * worm.WiggleFrequency;
            float push = c.FrictionAlong * worm.Speed * c.BodyPush * activity;

            for (int k = 0; k < count; k++)
            {
                int i = first + k;
                float3 tangent = k == 0 ? headTangent : SimulationMath.Normalized(Positions[i - 1] - Positions[i], headTangent);
                float3 lateral = math.cross(up, tangent);
                float lateralLength = math.length(lateral);
                float3 acceleration = c.Gravity;

                if (lateralLength > 1e-4f)
                {
                    float envelope = 0.35f + 0.65f * math.sin(math.PI * (k + 0.5f) / count);
                    float phase = omega * c.Time + worm.Phase - k * c.WavePhasePerPoint;
                    acceleration += lateral * (c.WiggleAmplitude * activity * envelope * math.sin(phase) / lateralLength);
                }

                if (Grounded[i] != 0)
                    acceleration += tangent * push;

                if (k == 0)
                {
                    acceleration += steering;
                    if (unsticking)
                        acceleration += up * StepConstants.UnstickLift;
                }

                Accelerations[i] = acceleration;
            }
        }
    }

    [BurstCompile]
    public struct LodExpandJob : IJobFor
    {
        [ReadOnly] public NativeArray<WormJobData> Worms;
        [ReadOnly] public NativeArray<int> PointWorm;
        [ReadOnly] public NativeArray<byte> Active;
        [ReadOnly] public NativeArray<float3> Positions;
        public NativeArray<float3> Previous;
        public NativeArray<float> Scale;

        public void Execute(int i)
        {
            WormJobData worm = Worms[PointWorm[i]];
            float scale = Active[i] != 0 ? worm.Scale : 0f;
            Scale[i] = scale;
            if (scale > 0f && worm.VelocityRatio != 1f)
                Previous[i] = Positions[i] - (Positions[i] - Previous[i]) * worm.VelocityRatio;
        }
    }

    [BurstCompile]
    public struct IntegrateJob : IJobFor
    {
        public NativeArray<float3> Positions;
        public NativeArray<float3> Previous;
        [ReadOnly] public NativeArray<float3> Accelerations;
        [ReadOnly] public NativeArray<byte> Active;
        [ReadOnly] public NativeArray<float> Scale;
        public NativeArray<byte> Grounded;
        public StepConstants Constants;

        public void Execute(int i)
        {
            float scale = Scale[i];
            if (scale <= 0f)
            {
                if (Active[i] == 0)
                    Grounded[i] = 0;
                return;
            }

            Grounded[i] = 0;
            float3 position = Positions[i];
            float3 previous = Previous[i];
            float dt = Constants.DeltaTime * scale;
            VerletSolver.IntegratePoint(ref position, ref previous, Accelerations[i], dt * dt, math.pow(Constants.Keep, scale), Constants.MaxStep * scale);
            Positions[i] = position;
            Previous[i] = previous;
        }
    }

    [BurstCompile]
    public struct ConstraintJob : IJobFor
    {
        [ReadOnly] public NativeArray<WormJobData> Worms;
        [ReadOnly] public NativeArray<float> InverseMass;
        [NativeDisableParallelForRestriction] public NativeArray<float3> Positions;
        public float BendingStiffness;
        public float MinScale;

        public void Execute(int w)
        {
            WormJobData worm = Worms[w];
            if (worm.Alive == 0 || worm.Scale <= 0f || worm.Scale < MinScale)
                return;

            ConstraintSolver.SolveWorm(Positions, InverseMass, worm.FirstPoint, worm.PointCount, worm.SegmentLength, worm.BendRestLength, BendingStiffness);
        }
    }

    [BurstCompile]
    public struct CollisionGatherJob : IJobFor
    {
        [ReadOnly] public NativeArray<float3> Positions;
        [ReadOnly] public NativeArray<float> Radii;
        [ReadOnly] public NativeArray<float> InverseMass;
        [ReadOnly] public NativeArray<float> Scale;
        [ReadOnly] public NativeArray<int> Neighbors;
        [ReadOnly] public NativeArray<int> NeighborCounts;
        public NativeArray<float3> Corrections;
        public NativeArray<byte> Grounded;
        public NativeArray<float3> ContactNormals;
        public NativeArray<int> Resolved;
        public float Stiffness;

        public void Execute(int i)
        {
            float3 correction = float3.zero;
            if (Scale[i] > 0f)
            {
                float3 position = Positions[i];
                float radius = Radii[i];
                float weight = InverseMass[i];
                int baseIndex = i * SpatialHashGrid.NeighborsPerPoint;
                int count = NeighborCounts[i];
                int resolved = 0;

                for (int n = 0; n < count; n++)
                {
                    int j = Neighbors[baseIndex + n];
                    float3 delta = Positions[j] - position;
                    float minimum = radius + Radii[j];
                    float distanceSquared = math.lengthsq(delta);
                    if (distanceSquared >= minimum * minimum || distanceSquared < 1e-12f)
                        continue;

                    float total = weight + InverseMass[j];
                    if (total <= 0f)
                        continue;

                    float distance = math.sqrt(distanceSquared);
                    float3 normal = delta / distance;
                    correction -= normal * ((minimum - distance) * Stiffness * weight / total);
                    resolved++;

                    if (-normal.y > StepConstants.SupportNormalY)
                        SimulationMath.MarkContact(Grounded, ContactNormals, i, -normal);
                }

                Resolved[i] += resolved;
            }

            Corrections[i] = correction;
        }
    }

    [BurstCompile]
    public struct ApplyCorrectionsJob : IJobFor
    {
        public NativeArray<float3> Positions;
        [ReadOnly] public NativeArray<float3> Corrections;
        [ReadOnly] public NativeArray<float> Radii;
        [ReadOnly] public NativeArray<float> Scale;
        [ReadOnly] public NativeArray<CapsuleData> Obstacles;
        public NativeArray<byte> Grounded;
        public NativeArray<float3> ContactNormals;
        public int ObstacleCount;
        public bool UseCorrections;

        public void Execute(int i)
        {
            if (Scale[i] <= 0f)
                return;

            float3 position = Positions[i];
            if (UseCorrections)
                position += Corrections[i];

            for (int o = 0; o < ObstacleCount; o++)
            {
                CapsuleData obstacle = Obstacles[o];
                float3 closest = obstacle.ClosestPoint(position);
                float3 offset = position - closest;
                float minimum = obstacle.Radius + Radii[i];
                float distanceSquared = math.lengthsq(offset);
                if (distanceSquared >= minimum * minimum)
                    continue;

                float distance = math.sqrt(distanceSquared);
                float3 normal = distance > 1e-5f ? offset / distance : new float3(0f, 1f, 0f);
                position = closest + normal * minimum;
                SimulationMath.MarkContact(Grounded, ContactNormals, i, normal);
            }

            Positions[i] = position;
        }
    }

    [BurstCompile]
    public struct FrictionJob : IJobFor
    {
        [ReadOnly] public NativeArray<float3> Positions;
        [ReadOnly] public NativeArray<float> Scale;
        [ReadOnly] public NativeArray<byte> Grounded;
        [ReadOnly] public NativeArray<float3> ContactNormals;
        [ReadOnly] public NativeArray<int> PointWorm;
        [ReadOnly] public NativeArray<WormJobData> Worms;
        public NativeArray<float3> Previous;
        public float KeepAlong;
        public float KeepLateral;

        public void Execute(int i)
        {
            float scale = Scale[i];
            if (scale <= 0f || Grounded[i] == 0)
                return;

            WormJobData worm = Worms[PointWorm[i]];
            int k = i - worm.FirstPoint;
            float3 position = Positions[i];
            float3 direction = k == 0 ? position - Positions[i + 1] : Positions[i - 1] - position;
            float3 body = SimulationMath.Normalized(direction, new float3(0f, 0f, 1f));

            float3 normal = ContactNormals[i];
            float3 velocity = position - Previous[i];
            float normalSpeed = math.dot(velocity, normal);
            float3 tangential = velocity - normal * normalSpeed;
            float3 along = body * math.dot(tangential, body);
            float3 lateral = tangential - along;
            float keepAlong = scale == 1f ? KeepAlong : math.pow(KeepAlong, scale);
            float keepLateral = scale == 1f ? KeepLateral : math.pow(KeepLateral, scale);
            Previous[i] = position - (along * keepAlong + lateral * keepLateral + normal * math.max(0f, normalSpeed));
        }
    }
}
