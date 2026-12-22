using RUSH.Core.Combat;
using RUSH.Items;
using UnityEngine;
using UnityEngine.AI;

namespace RUSH.Enemies.Threats
{
    [RequireComponent(typeof(RamAnimator))]
    public sealed class RamMonster : Monster
    {
        private const float ProbeBottom = 0.05f;
        private const float ProbeSplit = 0.55f;
        private const float ProbeTop = 1.75f;
        private const float ProbeHalfDepth = 0.05f;
        private const float FloorNormal = 0.7f;
        private const float GrazingDot = 0.15f;
        private const float HitHeight = 1.8f;
        private const float DistanceTolerance = 0.01f;

        private static readonly RaycastHit[] ObstacleHits = new RaycastHit[32];

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 3.2f;
        [SerializeField, Min(0.1f)] private float backOffSpeed = 2.6f;
        [SerializeField, Min(0f)] private float backOffLimit = 1.5f;

        [Header("Charge")]
        [SerializeField, Min(0f)] private float minChargeDistance = 4f;
        [SerializeField, Min(1f)] private float maxChargeDistance = 13f;
        [SerializeField, Min(0.1f)] private float windupDuration = 1.2f;
        [SerializeField, Min(0f)] private float lockLead = 0.6f;
        [SerializeField, Min(0.1f)] private float chargeSpeed = 11f;
        [SerializeField, Min(1f)] private float chargeDistance = 14f;
        [SerializeField, Min(0f)] private float chargeCooldown = 3.5f;
        [SerializeField, Min(0f)] private float abortCooldown = 1f;
        [SerializeField, Min(0f)] private float damage = 25f;

        [Header("Aftermath")]
        [SerializeField, Min(0.1f)] private float stunDuration = 2.5f;
        [SerializeField, Min(0.1f)] private float recoverDuration = 1f;

        [Header("Collision")]
        [SerializeField, Min(0.1f)] private float bodyRadius = 0.8f;
        [SerializeField, Min(0.1f)] private float frontReach = 1.05f;
        [SerializeField, Min(0f)] private float navMeshEdgeGap = 0.75f;
        [SerializeField, Min(0f)] private float targetEdgeTolerance = 1.5f;
        [SerializeField, Range(0f, 90f)] private float maxTerrainSlope = 45f;
        [SerializeField] private LayerMask obstacleMask = Physics.DefaultRaycastLayers;

        private Vector3 chargeDirection;
        private float travelled;
        private float nextChargeTime;
        private float crampedTime;
        private bool directionLocked;
        private bool chargeLanded;

        public override ThreatKind Kind => ThreatKind.Ram;
        protected override float MoveSpeed => moveSpeed;

        protected override void Tick(float deltaTime)
        {
            switch (Phase)
            {
                case ThreatPhase.Windup:
                    TickWindup(deltaTime);
                    break;
                case ThreatPhase.Attack:
                    TickCharge(deltaTime);
                    break;
                case ThreatPhase.Recover:
                case ThreatPhase.Stunned:
                    Halt();
                    if (PhaseFinished)
                        Enter(ThreatPhase.Idle);
                    break;
                default:
                    TickPursuit(deltaTime);
                    break;
            }
        }

        private void TickPursuit(float deltaTime)
        {
            if (!UpdateAwareness())
            {
                crampedTime = 0f;
                Rest();
                return;
            }

            float distance = TargetDistance;
            if (distance > maxChargeDistance || !HasClearLane(distance))
            {
                crampedTime = 0f;
                Pursue();
                return;
            }

            bool ready = Time.time >= nextChargeTime;
            bool cramped = distance < minChargeDistance;
            if (!cramped)
                crampedTime = 0f;
            else if (ready)
                crampedTime += deltaTime;

            if (ready && (!cramped || crampedTime >= backOffLimit))
            {
                BeginWindup();
                return;
            }

            if (cramped)
                BackOff(deltaTime);
            else
                Rest();

            Face(Target.position - Position, deltaTime);
        }

        private void BackOff(float deltaTime)
        {
            Halt();
            EnsurePhase(ThreatPhase.Move);
            Vector3 away = Flatten(Position - Target.position);
            away = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;
            Agent.Move(away * (backOffSpeed * deltaTime));
        }

        private void BeginWindup()
        {
            Halt();
            crampedTime = 0f;
            directionLocked = false;
            Enter(ThreatPhase.Windup, windupDuration);
        }

        private void TickWindup(float deltaTime)
        {
            Halt();

            if (!directionLocked)
            {
                Vector3 toTarget = Flatten(Target.position - Position);
                Face(toTarget, deltaTime);
                if (PhaseAge < windupDuration - lockLead)
                    return;

                if (!HasClearLane(toTarget.magnitude))
                {
                    nextChargeTime = Time.time + abortCooldown;
                    Enter(ThreatPhase.Idle);
                    return;
                }

                chargeDirection = toTarget.sqrMagnitude > 0.0001f ? toTarget.normalized : transform.forward;
                directionLocked = true;
            }

            Face(chargeDirection, deltaTime);
            if (PhaseFinished)
                BeginCharge();
        }

        private void BeginCharge()
        {
            travelled = 0f;
            chargeLanded = false;
            transform.rotation = Quaternion.LookRotation(chargeDirection);
            Enter(ThreatPhase.Attack, chargeDistance / chargeSpeed);
        }

        private void TickCharge(float deltaTime)
        {
            float step = Mathf.Min(chargeSpeed * deltaTime, chargeDistance - travelled);
            bool crashed = FindObstacle(chargeDirection, step + frontReach, out float obstacle);
            float travel = crashed ? Mathf.Clamp(obstacle - frontReach, 0f, step) : step;
            bool reachedEdge = LimitToNavMesh(ref travel);

            if (reachedEdge && !crashed)
                crashed = FindObstacle(chargeDirection, travel + frontReach + navMeshEdgeGap, out _);

            if (!chargeLanded && TouchesTarget(travel))
                chargeLanded = Strike(damage);

            Agent.Move(chargeDirection * travel);
            travelled += travel;

            if (crashed)
                FinishCharge(ThreatPhase.Stunned, stunDuration);
            else if (reachedEdge || chargeLanded || travelled >= chargeDistance - DistanceTolerance)
                FinishCharge(ThreatPhase.Recover, recoverDuration);
        }

        private void FinishCharge(ThreatPhase phase, float duration)
        {
            Halt();
            nextChargeTime = Time.time + chargeCooldown;
            Enter(phase, duration);
        }

        private bool LimitToNavMesh(ref float travel)
        {
            if (travel <= 0f)
                return false;

            Vector3 origin = Position;
            if (!Agent.Raycast(origin + chargeDirection * travel, out NavMeshHit edge))
                return false;

            travel = Mathf.Min(travel, Flatten(edge.position - origin).magnitude);
            return true;
        }

        private bool TouchesTarget(float travel)
        {
            Vector3 offset = Target.position - Position;
            if (Mathf.Abs(offset.y) > HitHeight)
                return false;

            offset = Flatten(offset);
            float shieldOffset = Mathf.Max(0f, frontReach - bodyRadius);
            float along = Mathf.Clamp(Vector3.Dot(offset, chargeDirection), 0f, travel + shieldOffset);
            float reach = bodyRadius + TargetRadius;
            return (offset - chargeDirection * along).sqrMagnitude <= reach * reach && CanSeeTarget();
        }

        private bool HasClearLane(float distance)
        {
            Vector3 toTarget = Target.position - Position;
            if (distance > TargetRadius &&
                FindObstacle(toTarget.normalized, distance - TargetRadius, out _))
                return false;

            if (Agent.Raycast(Target.position, out NavMeshHit edge) &&
                Flatten(edge.position - Position).magnitude < distance - targetEdgeTolerance)
                return false;

            return CanSeeTarget();
        }

        private bool FindObstacle(Vector3 direction, float distance, out float nearest)
        {
            float low = SweepObstacles(direction, distance, ProbeBottom, ProbeSplit);
            float high = Mathf.Min(
                SweepObstacles(direction, distance, ProbeSplit, ProbeTop),
                SweepTerrain(direction, distance));
            nearest = Mathf.Min(low, high);
            return nearest < float.MaxValue;
        }

        private float SweepObstacles(Vector3 direction, float distance, float bottom, float top)
        {
            float nearest = float.MaxValue;
            int count = Sweep(direction, distance, bottom, top);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = ObstacleHits[i];
                if (hit.distance < nearest && IsObstacle(hit, direction))
                    nearest = hit.distance;
            }

            return nearest;
        }

        private float SweepTerrain(Vector3 direction, float distance)
        {
            float nearest = float.MaxValue;
            int count = Sweep(direction, distance, ProbeSplit, ProbeTop);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = ObstacleHits[i];
                if (hit.distance > 0f && hit.distance < nearest &&
                    hit.collider is TerrainCollider terrain && IsSteep(terrain, hit.point))
                    nearest = hit.distance;
            }

            return nearest;
        }

        private int Sweep(Vector3 direction, float distance, float bottom, float top)
        {
            Vector3 center = Position + Vector3.up * ((bottom + top) * 0.5f);
            Vector3 halfSize = new(bodyRadius, (top - bottom) * 0.5f, ProbeHalfDepth);
            return Physics.BoxCastNonAlloc(center, halfSize, direction, ObstacleHits,
                Quaternion.LookRotation(direction), distance, obstacleMask, QueryTriggerInteraction.Ignore);
        }

        private bool IsObstacle(RaycastHit hit, Vector3 direction)
        {
            if (hit.distance <= 0f || hit.collider is TerrainCollider || IsSelfOrTarget(hit.collider.transform))
                return false;

            if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                return false;

            if (hit.collider.GetComponentInParent<Entity>() != null ||
                hit.collider.GetComponentInParent<ItemPickup>() != null ||
                hit.collider.GetComponentInParent<LargeItem>() != null)
                return false;

            return hit.normal.y < FloorNormal && Vector3.Dot(direction, -hit.normal) > GrazingDot;
        }

        private bool IsSteep(TerrainCollider terrain, Vector3 point)
        {
            TerrainData terrainData = terrain.terrainData;
            if (terrainData == null)
                return false;

            Vector3 local = point - terrain.transform.position;
            Vector3 size = terrainData.size;
            return terrainData.GetSteepness(Mathf.Clamp01(local.x / size.x), Mathf.Clamp01(local.z / size.z))
                > maxTerrainSlope;
        }
    }
}
