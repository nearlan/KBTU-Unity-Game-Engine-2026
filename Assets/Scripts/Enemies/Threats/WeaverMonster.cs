using RUSH.Core.Combat;
using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [RequireComponent(typeof(WeaverAnimator))]
    public sealed class WeaverMonster : Monster
    {
        private const int SpotAttempts = 9;
        private const float GoldenAngle = 2.39996f;
        private const float SpotProbeHeight = 1.2f;
        private const float SpotProbeDistance = 4f;
        private const float SpotSightHeight = 0.4f;

        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 3.4f;
        [SerializeField, Min(0.1f)] private float retreatSpeed = 3f;
        [SerializeField, Min(0f)] private float minRange = 5f;
        [SerializeField, Min(0f)] private float comfortableRange = 9f;
        [SerializeField, Min(1f)] private float maxRange = 14f;

        [Header("Trap")]
        [SerializeField] private WebTrap trapPrefab;
        [SerializeField, Min(0.1f)] private float windupDuration = 0.7f;
        [SerializeField, Min(0.05f)] private float attackDuration = 0.35f;
        [SerializeField, Min(0.1f)] private float recoverDuration = 0.8f;
        [SerializeField, Min(0f)] private float trapCooldown = 4f;
        [SerializeField, Min(0.1f)] private float retryDelay = 1f;
        [SerializeField, Min(0)] private int maxOwnTraps = 3;
        [SerializeField, Min(0)] private int maxTrapsOnMap = 6;
        [SerializeField, Min(0f)] private float trapSpread = 1.6f;
        [SerializeField, Min(0f)] private float trapSpacing = 1.2f;

        private float nextTrapTime;
        private bool approaching;
        private bool retreating;

        public override ThreatKind Kind => ThreatKind.Weaver;
        protected override float MoveSpeed => moveSpeed;

        private bool HasTrapCapacity => trapPrefab != null &&
                                        WebTrap.ActiveCount < maxTrapsOnMap &&
                                        WebTrap.CountOwnedBy(this) < maxOwnTraps;

        protected override void Awake()
        {
            base.Awake();
            if (trapPrefab == null)
                Debug.LogError($"{name}: assign trapPrefab.", this);
        }

        public bool LandTrapHit(Transform victim, float amount)
        {
            return victim == Target && Strike(amount);
        }

        protected override void Tick(float deltaTime)
        {
            switch (Phase)
            {
                case ThreatPhase.Windup:
                    TickWindup(deltaTime);
                    break;
                case ThreatPhase.Attack:
                    Halt();
                    if (PhaseFinished)
                        Enter(ThreatPhase.Recover, recoverDuration);
                    break;
                case ThreatPhase.Recover:
                    Halt();
                    if (PhaseFinished)
                        Enter(ThreatPhase.Idle);
                    break;
                default:
                    TickHunt(deltaTime);
                    break;
            }
        }

        protected override void Die(DamageInfo killingBlow)
        {
            WebTrap.DismissOwnedBy(this);
            base.Die(killingBlow);
        }

        private void TickHunt(float deltaTime)
        {
            if (!UpdateAwareness())
            {
                approaching = false;
                retreating = false;
                Rest();
                return;
            }

            float distance = TargetDistance;
            bool seesTarget = CanSeeTarget();
            if (seesTarget && distance <= maxRange && TryBeginWindup())
                return;

            approaching = distance > (approaching ? comfortableRange : maxRange);
            retreating = distance < (retreating ? comfortableRange : minRange);

            if (!seesTarget || approaching)
            {
                Pursue();
                return;
            }

            if (retreating)
                Retreat(deltaTime);
            else
                Rest();

            Face(Target.position - Position, deltaTime);
        }

        private bool TryBeginWindup()
        {
            if (Time.time < nextTrapTime || !HasTrapCapacity)
                return false;

            if (!TryFindSpot(out _))
            {
                nextTrapTime = Time.time + retryDelay;
                return false;
            }

            Halt();
            nextTrapTime = Time.time + trapCooldown;
            Enter(ThreatPhase.Windup, windupDuration);
            return true;
        }

        private void TickWindup(float deltaTime)
        {
            Halt();
            Face(Target.position - Position, deltaTime);
            if (!PhaseFinished)
                return;

            if (!HasTrapCapacity || !CanSeeTarget() || !TryFindSpot(out Vector3 spot))
            {
                nextTrapTime = Time.time + retryDelay;
                Enter(ThreatPhase.Idle);
                return;
            }

            Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            WebTrap trap = Instantiate(trapPrefab, spot, rotation, transform.parent);
            trap.Deploy(this);
            Enter(ThreatPhase.Attack, attackDuration);
        }

        private void Retreat(float deltaTime)
        {
            Halt();
            EnsurePhase(ThreatPhase.Move);
            Vector3 away = Flatten(Position - Target.position);
            away = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;
            Agent.Move(away * (retreatSpeed * deltaTime));
        }

        private bool TryFindSpot(out Vector3 spot)
        {
            float startAngle = Random.Range(0f, Mathf.PI * 2f);
            for (int i = 0; i < SpotAttempts; i++)
            {
                float angle = startAngle + i * GoldenAngle;
                float distance = trapSpread * i / (SpotAttempts - 1);
                Vector3 offset = new(Mathf.Cos(angle) * distance, SpotProbeHeight, Mathf.Sin(angle) * distance);

                if (WebTrap.TryFindGround(Target.position + offset, SpotProbeDistance, out spot) &&
                    !WebTrap.AnyWithin(spot, trapSpacing) &&
                    HasLineOfSight(TargetCenter, spot + Vector3.up * SpotSightHeight))
                    return true;
            }

            spot = default;
            return false;
        }
    }
}
