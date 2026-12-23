using RUSH.Enemies.WormSwarm.Runtime.Core;
using Unity.Profiling;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.AI
{
    public enum SwarmState
    {
        Idle,
        Searching,
        Chasing,
        Attacking,
        Regrouping,
        Dead
    }

    public sealed class SwarmAI
    {
        private const float IdleRear = 1f;
        private const float AttackRear = 0.6f;
        private const float SearchRear = 0.4f;
        private const float ChaseRear = 0.15f;
        private const float WrapSpeed = 0.7f;
        private const float WrapClearance = 0.08f;
        private const float WrapMinHeight = 0.15f;
        private const float LeapMinFlightTime = 0.25f;
        private const float LeapMaxFlightTime = 0.75f;
        private const float LeapSpeedMargin = 0.9f;
        private const float LeapMinHeight = 0.35f;
        private const float LeapMaxHeight = 0.95f;
        private const float LeapClearance = 0.25f;
        private const float LeapLaunchOffset = 0.05f;
        private const float FallbackLeapHeight = 1f;
        private const float TargetVelocitySmoothing = 8f;
        private const float AttackExitScale = 1.6f;
        private const float RegroupShare = 0.25f;
        private const float RegroupTimeout = 5f;
        private const float StuckDistance = 0.3f;
        private const float UnstickDuration = 0.8f;
        private const float IdleWanderRadius = 1f;
        private const float AttackSpread = 0.25f;
        private const float CornerSpread = 0.2f;
        private const float DirectAttackScale = 2.5f;

        private static readonly ProfilerMarker DecideMarker = new("WormSwarm.AI");

        private readonly WormSwarmSettings settings;
        private readonly SwarmNavigation navigation;
        private readonly System.Random random;
        private float nextNavigationTime;
        private float searchTimer;
        private bool targetDetected;
        private float leapBudget;
        private bool hasLastTarget;
        private Vector3 lastTargetPosition;
        private Vector3 targetVelocity;

        public SwarmAI(WormSwarmSettings settings, SwarmNavigation navigation, Vector3 home)
        {
            this.settings = settings;
            this.navigation = navigation;
            random = new System.Random(settings.seed ^ 0x5A17);
            Home = home;
        }

        public SwarmState State { get; private set; } = SwarmState.Idle;
        public float StateTime { get; private set; }
        public Vector3 Home { get; set; }
        public Vector3 LastKnownTarget { get; private set; }
        public float ClosestDistance { get; private set; } = float.MaxValue;
        public int Leaps { get; private set; }
        public bool HasEngulfTarget { get; private set; }
        public Vector3 EngulfStart { get; private set; }
        public Vector3 EngulfEnd { get; private set; }
        public float EngulfRadius { get; private set; }

        public void SetEngulfTarget(Vector3 start, Vector3 end, float radius)
        {
            HasEngulfTarget = true;
            EngulfStart = start;
            EngulfEnd = end;
            EngulfRadius = radius;
        }

        public void ClearEngulfTarget()
        {
            HasEngulfTarget = false;
        }

        public void Step(WormSimulation simulation, bool hasTarget, Vector3 targetPosition, float deltaTime, float time)
        {
            using (DecideMarker.Auto())
            {
                StateTime += deltaTime;

                if (simulation.AliveCount == 0)
                {
                    SetState(SwarmState.Dead);
                    ClearTargets(simulation);
                    return;
                }

                ClosestDistance = hasTarget ? ClosestHead(simulation, targetPosition) : float.MaxValue;
                UpdateTargetVelocity(hasTarget, targetPosition, deltaTime);

                if (time >= nextNavigationTime)
                {
                    nextNavigationTime = time + settings.navigationUpdateInterval;
                    navigation.Cluster(simulation, settings.groupLinkDistance);
                    Vector3 main = navigation.Centroid(navigation.MainGroup);
                    float nearest = Mathf.Min(ClosestDistance, Vector3.Distance(main, targetPosition));
                    targetDetected = hasTarget && nearest <= settings.detectionRadius;
                    if (targetDetected)
                        LastKnownTarget = targetPosition;

                    UpdateState(simulation);
                    AssignGroupDestinations(targetPosition);
                    navigation.RecalculatePaths();
                }
                else if (State == SwarmState.Attacking && ClosestDistance > settings.attackRange * AttackExitScale)
                {
                    SetState(SwarmState.Chasing);
                }
                else if (State == SwarmState.Chasing && ClosestDistance <= settings.attackRange)
                {
                    SetState(SwarmState.Attacking);
                }

                if (State == SwarmState.Searching)
                    searchTimer += deltaTime;

                AssignWormTargets(simulation, targetPosition, time);
                UpdateLeaps(simulation, hasTarget, targetPosition, deltaTime);
                UpdateStuck(simulation, deltaTime);
            }
        }

        private void UpdateState(WormSimulation simulation)
        {
            switch (State)
            {
                case SwarmState.Idle:
                    if (targetDetected)
                        SetState(SwarmState.Chasing);
                    break;

                case SwarmState.Searching:
                    if (targetDetected)
                        SetState(SwarmState.Chasing);
                    else if (searchTimer >= settings.searchTime)
                        SetState(SwarmState.Idle);
                    break;

                case SwarmState.Chasing:
                case SwarmState.Attacking:
                    if (!targetDetected)
                    {
                        searchTimer = 0f;
                        SetState(SwarmState.Searching);
                    }
                    else if (ShouldRegroup(simulation))
                    {
                        SetState(SwarmState.Regrouping);
                    }
                    else
                    {
                        SetState(ClosestDistance <= settings.attackRange ? SwarmState.Attacking : SwarmState.Chasing);
                    }
                    break;

                case SwarmState.Regrouping:
                    if (ClosestDistance <= settings.attackRange)
                        SetState(SwarmState.Attacking);
                    else if (!ShouldRegroup(simulation) || StateTime > RegroupTimeout)
                        SetState(targetDetected ? SwarmState.Chasing : SwarmState.Searching);
                    break;
            }
        }

        private bool ShouldRegroup(WormSimulation simulation)
        {
            if (navigation.GroupCount < 2)
                return false;

            Vector3 main = navigation.Centroid(navigation.MainGroup);
            float radiusSquared = settings.regroupRadius * settings.regroupRadius;
            int separated = 0;
            for (int g = 0; g < navigation.GroupCount; g++)
            {
                if (g != navigation.MainGroup && (navigation.Centroid(g) - main).sqrMagnitude > radiusSquared)
                    separated += navigation.Members(g);
            }

            return separated >= simulation.AliveCount * RegroupShare;
        }

        private void AssignGroupDestinations(Vector3 targetPosition)
        {
            Vector3 main = navigation.Centroid(navigation.MainGroup);
            for (int g = 0; g < navigation.GroupCount; g++)
            {
                Vector3 destination = State switch
                {
                    SwarmState.Chasing or SwarmState.Attacking => targetPosition,
                    SwarmState.Searching => LastKnownTarget,
                    SwarmState.Regrouping => main,
                    _ => Home
                };

                navigation.SetDestination(g, destination);
            }
        }

        private void AssignWormTargets(WormSimulation simulation, Vector3 targetPosition, float time)
        {
            WormData[] worms = simulation.Worms;
            Vector3 main = navigation.Centroid(navigation.MainGroup);

            for (int w = 0; w < simulation.WormCount; w++)
            {
                ref WormData worm = ref worms[w];
                if (!worm.Alive)
                    continue;

                Vector3 head = simulation.Positions[worm.FirstPoint];
                int group = Mathf.Clamp(worm.Group, 0, Mathf.Max(0, navigation.GroupCount - 1));
                worm.HasTarget = true;

                switch (State)
                {
                    case SwarmState.Idle:
                        float angle = time * 0.15f + worm.Phase;
                        worm.Target = Home + worm.FormationOffset * IdleWanderRadius + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                        worm.SpeedMultiplier = settings.idleSpeedMultiplier;
                        worm.RearWeight = IdleRear;
                        break;

                    case SwarmState.Attacking when (head - targetPosition).sqrMagnitude <= DirectAttackRangeSquared:
                        worm.Target = settings.climbing && HasEngulfTarget
                            ? WrapPoint(worm, time)
                            : targetPosition + worm.FormationOffset * AttackSpread;
                        worm.SpeedMultiplier = settings.attackSpeedMultiplier;
                        worm.RearWeight = AttackRear;
                        break;

                    case SwarmState.Regrouping when group == navigation.MainGroup:
                        worm.Target = main + worm.FormationOffset;
                        worm.SpeedMultiplier = settings.regroupHoldSpeedMultiplier;
                        worm.RearWeight = IdleRear;
                        break;

                    default:
                        FollowGroup(ref worm, head, group, targetPosition);
                        break;
                }
            }
        }

        private void FollowGroup(ref WormData worm, Vector3 head, int group, Vector3 targetPosition)
        {
            Vector3 destination = navigation.GroupCount > 0 ? navigation.Destination(group) : targetPosition;
            Vector3 waypoint = settings.climbing || navigation.GroupCount == 0
                ? destination
                : navigation.Waypoint(group, head, settings.waypointReachDistance);
            bool finalLeg = (waypoint - destination).sqrMagnitude < 0.01f;
            float spread = finalLeg
                ? Mathf.Clamp01(Vector3.Distance(head, destination) / (settings.formationSpread * 8f))
                : CornerSpread;

            worm.Target = waypoint + worm.FormationOffset * spread;
            worm.SpeedMultiplier = State switch
            {
                SwarmState.Searching => settings.searchSpeedMultiplier,
                SwarmState.Chasing => settings.chaseSpeedMultiplier,
                SwarmState.Attacking => settings.attackSpeedMultiplier,
                SwarmState.Regrouping => settings.chaseSpeedMultiplier,
                _ => 1f
            };
            worm.RearWeight = State == SwarmState.Searching ? SearchRear : ChaseRear;
        }

        private Vector3 WrapPoint(in WormData worm, float time)
        {
            Vector3 axis = EngulfEnd - EngulfStart;
            Vector3 up = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.up;
            Vector3 bottom = EngulfStart - up * EngulfRadius;
            Vector3 top = EngulfEnd + up * EngulfRadius;
            float key = worm.Phase / (2f * Mathf.PI);
            float height = Mathf.Lerp(WrapMinHeight, 1f, Mathf.Repeat(key * 7.13f, 1f));
            float direction = Mathf.Repeat(key * 3.7f, 1f) < 0.5f ? -1f : 1f;
            float angle = worm.Phase + time * WrapSpeed * direction;
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < 0.99f ? Vector3.up : Vector3.forward).normalized;
            Vector3 forward = Vector3.Cross(side, up);
            Vector3 radial = side * Mathf.Cos(angle) + forward * Mathf.Sin(angle);
            return Vector3.Lerp(bottom, top, height) + radial * (EngulfRadius + WrapClearance);
        }

        public static bool TryLeapVelocity(Vector3 from, Vector3 to, Vector3 gravity, float damping, float arcHeight, float maxSpeed,
            out Vector3 velocity, out float flightTime)
        {
            Vector3 offset = to - from;
            float g = gravity.magnitude;
            flightTime = g > 1e-3f ? Mathf.Sqrt(8f * Mathf.Max(0.01f, arcHeight) / g) : LeapMinFlightTime;
            flightTime = Mathf.Clamp(flightTime, LeapMinFlightTime, LeapMaxFlightTime);
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float decay = damping * flightTime;
                float correction = decay > 1e-4f ? decay / (1f - Mathf.Exp(-decay)) : 1f;
                velocity = (offset / flightTime - gravity * (0.5f * flightTime)) * correction;
                if (velocity.magnitude <= maxSpeed)
                    return true;

                flightTime *= 1.15f;
            }

            velocity = Vector3.zero;
            return false;
        }

        private void UpdateTargetVelocity(bool hasTarget, Vector3 position, float deltaTime)
        {
            if (!hasTarget || deltaTime <= 0f)
            {
                hasLastTarget = false;
                targetVelocity = Vector3.zero;
                return;
            }

            if (hasLastTarget)
            {
                Vector3 velocity = (position - lastTargetPosition) / deltaTime;
                targetVelocity = Vector3.Lerp(targetVelocity, velocity, 1f - Mathf.Exp(-TargetVelocitySmoothing * deltaTime));
            }

            lastTargetPosition = position;
            hasLastTarget = true;
        }

        private void UpdateLeaps(WormSimulation simulation, bool hasTarget, Vector3 targetPosition, float deltaTime)
        {
            WormData[] worms = simulation.Worms;
            for (int w = 0; w < simulation.WormCount; w++)
            {
                if (worms[w].LeapCooldown > 0f)
                    worms[w].LeapCooldown -= deltaTime;
            }

            if (!settings.enableLeap || !hasTarget || State is not (SwarmState.Chasing or SwarmState.Attacking))
                return;

            leapBudget = Mathf.Min(leapBudget + settings.leapsPerSecond * deltaTime, Mathf.Max(1f, settings.leapsPerSecond));
            if (leapBudget < 1f)
                return;

            int start = random.Next(simulation.WormCount);
            for (int n = 0; n < simulation.WormCount && leapBudget >= 1f; n++)
            {
                int w = (start + n) % simulation.WormCount;
                if (!TryLeap(simulation, w, targetPosition))
                    continue;

                worms[w].LeapCooldown = settings.leapCooldown * Mathf.Lerp(0.7f, 1.3f, (float)random.NextDouble());
                leapBudget -= 1f;
                Leaps++;
            }
        }

        private bool TryLeap(WormSimulation simulation, int w, Vector3 targetPosition)
        {
            WormData worm = simulation.Worms[w];
            if (!worm.Alive || worm.LeapTimer > 0f || worm.LeapCooldown > 0f || simulation.Grounded[worm.FirstPoint] == 0)
                return false;

            Vector3 up = simulation.Up;
            Vector3 head = simulation.HeadPosition(w);
            Vector3 aim = LeapAim(targetPosition, up);
            float distanceSquared = (aim - head).sqrMagnitude;
            if (distanceSquared < settings.leapMinDistance * settings.leapMinDistance ||
                distanceSquared > settings.leapMaxDistance * settings.leapMaxDistance)
                return false;

            Vector3 center = simulation.BodyCenter(w);
            if (!TryLeapVelocity(center, aim, out _, out float flightTime))
                return false;

            Vector3 lead = targetVelocity - up * Vector3.Dot(targetVelocity, up);
            Vector3 predictedAim = aim + lead * ((flightTime + settings.leapWindup) * settings.leapLead);
            if (!TryLeapVelocity(center, predictedAim, out Vector3 velocity, out flightTime))
                return false;

            if (IsLeapBlocked(head + up * LeapLaunchOffset, predictedAim))
                return false;

            simulation.Launch(w, velocity, flightTime, settings.leapWindup);
            return true;
        }

        private bool TryLeapVelocity(Vector3 from, Vector3 to, out Vector3 velocity, out float flightTime)
        {
            return TryLeapVelocity(from, to, settings.gravity, settings.damping, settings.leapArcHeight,
                settings.maxPointSpeed * LeapSpeedMargin, out velocity, out flightTime);
        }

        private Vector3 LeapAim(Vector3 targetPosition, Vector3 up)
        {
            if (!HasEngulfTarget)
                return targetPosition + up * FallbackLeapHeight;

            Vector3 axis = EngulfEnd - EngulfStart;
            Vector3 axisUp = axis.sqrMagnitude > 1e-6f ? axis.normalized : up;
            Vector3 bottom = EngulfStart - axisUp * EngulfRadius;
            Vector3 top = EngulfEnd + axisUp * EngulfRadius;
            return Vector3.Lerp(bottom, top, Mathf.Lerp(LeapMinHeight, LeapMaxHeight, (float)random.NextDouble()));
        }

        private bool IsLeapBlocked(Vector3 from, Vector3 to)
        {
            Vector3 offset = to - from;
            float distance = offset.magnitude - (HasEngulfTarget ? EngulfRadius : 0f) - LeapClearance;
            return distance > 0f && UnityEngine.Physics.Raycast(from, offset.normalized, distance, settings.environmentMask,
                QueryTriggerInteraction.Ignore);
        }

        private float DirectAttackRangeSquared
        {
            get
            {
                float range = settings.attackRange * DirectAttackScale;
                return range * range;
            }
        }

        private void UpdateStuck(WormSimulation simulation, float deltaTime)
        {
            WormData[] worms = simulation.Worms;
            Vector3 up = simulation.Up;
            bool moving = State is SwarmState.Chasing or SwarmState.Searching or SwarmState.Regrouping;

            for (int w = 0; w < simulation.WormCount; w++)
            {
                ref WormData worm = ref worms[w];
                if (!worm.Alive)
                    continue;

                if (worm.UnstickTimer > 0f)
                    worm.UnstickTimer -= deltaTime;

                Vector3 head = simulation.Positions[worm.FirstPoint];
                worm.StuckTimer += deltaTime;
                if (worm.StuckTimer < settings.stuckTime)
                    continue;

                bool stuck = moving && (head - worm.ProgressAnchor).sqrMagnitude < StuckDistance * StuckDistance
                             && (worm.Target - head).sqrMagnitude > settings.waypointReachDistance * settings.waypointReachDistance;
                worm.StuckTimer = 0f;
                worm.ProgressAnchor = head;

                if (!stuck)
                    continue;

                Vector3 desired = worm.Target - head;
                desired -= up * Vector3.Dot(desired, up);
                Vector3 side = Vector3.Cross(up, desired.sqrMagnitude > 1e-4f ? desired.normalized : Vector3.forward);
                worm.UnstickDirection = (side * (random.NextDouble() < 0.5 ? -1f : 1f) + desired.normalized * 0.3f).normalized;
                worm.UnstickTimer = UnstickDuration;
            }
        }

        private static float ClosestHead(WormSimulation simulation, Vector3 position)
        {
            float closest = float.MaxValue;
            WormData[] worms = simulation.Worms;
            for (int w = 0; w < simulation.WormCount; w++)
            {
                if (!worms[w].Alive)
                    continue;

                float distance = (simulation.Positions[worms[w].FirstPoint] - position).sqrMagnitude;
                if (distance < closest)
                    closest = distance;
            }

            return Mathf.Sqrt(closest);
        }

        private static void ClearTargets(WormSimulation simulation)
        {
            for (int w = 0; w < simulation.WormCount; w++)
                simulation.Worms[w].HasTarget = false;
        }

        private void SetState(SwarmState state)
        {
            if (State == state)
                return;

            State = state;
            StateTime = 0f;
        }
    }
}
