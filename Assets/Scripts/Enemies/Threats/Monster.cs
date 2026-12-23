using RUSH.Core.Combat;
using UnityEngine;
using UnityEngine.AI;

namespace RUSH.Enemies.Threats
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent))]
    public abstract class Monster : Entity, IThreat
    {
        private const float EyeHeightRatio = 0.7f;
        private const float DefaultTargetRadius = 0.3f;
        private const float SpeedSmoothing = 14f;

        private static readonly RaycastHit[] SightHits = new RaycastHit[32];

        [Header("Senses")]
        [SerializeField] private string targetTag = "Player";
        [SerializeField, Min(1f)] private float detectionRadius = 28f;
        [SerializeField, Min(1f)] private float loseRadius = 38f;
        [SerializeField, Min(0f)] private float alertDuration = 8f;
        [SerializeField] private LayerMask sightMask = Physics.DefaultRaycastLayers;

        [Header("Steering")]
        [SerializeField, Min(1f)] private float turnSpeed = 300f;
        [SerializeField, Min(0.05f)] private float repathInterval = 0.2f;

        [Header("Death")]
        [SerializeField, Min(0.1f)] private float deathDuration = 0.75f;
        [SerializeField, Min(0.1f)] private float corpseLifetime = 6f;

        private MonsterAnimator monsterAnimator;
        private Entity targetEntity;
        private Collider targetCollider;
        private Vector3 previousPosition;
        private float measuredSpeed;
        private Vector3 movementVelocity;
        private float nextRepathTime;
        private float alertedUntil = float.NegativeInfinity;
        private bool aware;

        public abstract ThreatKind Kind { get; }
        public ThreatPhase Phase { get; private set; }
        public Transform Target { get; private set; }
        public int HitsLanded { get; private set; }

        protected abstract float MoveSpeed { get; }
        protected NavMeshAgent Agent { get; private set; }
        protected MonsterBody Body { get; private set; }
        protected float PhaseAge { get; private set; }
        protected float PhaseDuration { get; private set; }
        protected bool PhaseFinished => PhaseAge >= PhaseDuration;
        protected bool HasLivingTarget => Target != null && targetEntity != null && !targetEntity.IsDead;
        protected Vector3 Position => Agent.isOnNavMesh ? Agent.nextPosition : transform.position;
        protected Vector3 Eye => transform.position + Vector3.up * (Body.BodyBounds.max.y * EyeHeightRatio);
        protected float TargetDistance => Flatten(Target.position - Position).magnitude;

        protected Vector3 TargetCenter => targetCollider != null && targetCollider.enabled
            ? targetCollider.bounds.center
            : Target.position + Vector3.up;

        protected float TargetRadius => targetCollider is CharacterController controller
            ? controller.radius
            : DefaultTargetRadius;

        protected override void Awake()
        {
            base.Awake();
            Agent = GetComponent<NavMeshAgent>();
            Body = GetComponent<MonsterBody>();
            monsterAnimator = GetComponent<MonsterAnimator>();
            previousPosition = transform.position;

            if (Body == null || monsterAnimator == null)
            {
                Debug.LogError($"{name}: a MonsterBody and a MonsterAnimator are required.", this);
                enabled = false;
                return;
            }

            Agent.speed = MoveSpeed;
        }

        protected virtual void Start()
        {
            if (Target != null)
                return;

            GameObject found = GameObject.FindGameObjectWithTag(targetTag);
            if (found != null)
                SetTarget(found.transform);
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (IsDead || deltaTime <= 0f)
                return;

            PhaseAge += deltaTime;

            if (Agent.isOnNavMesh && HasLivingTarget)
                Tick(deltaTime);
            else
                Rest();

            ReportSpeed(deltaTime);
        }

        public void SetTarget(Transform target)
        {
            Target = target;
            targetEntity = target != null ? target.GetComponent<Entity>() : null;
            targetCollider = target != null ? target.GetComponent<Collider>() : null;
            aware = false;
        }

        internal void Place(Vector3 position, float yaw)
        {
            Agent.Warp(position);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            previousPosition = transform.position;
        }

        public void Damage(float amount)
        {
            TakeDamage(new DamageInfo(amount, transform.position + Vector3.up, -transform.forward, null));
        }

        protected abstract void Tick(float deltaTime);

        protected override void OnDamaged(DamageInfo damage)
        {
            alertedUntil = Time.time + alertDuration;

            if (monsterAnimator != null)
                monsterAnimator.Flash();
        }

        protected override void Die(DamageInfo killingBlow)
        {
            Halt();
            Agent.enabled = false;

            if (monsterAnimator != null)
                Enter(ThreatPhase.Dead, deathDuration);
            else
                Phase = ThreatPhase.Dead;

            foreach (Collider part in GetComponentsInChildren<Collider>(true))
                part.enabled = false;

            if (Body && Body.IsBuilt)
            {
                if (monsterAnimator)
                    monsterAnimator.enabled = false;
                Body.SetGlow(0f);
                var rig = new MonsterRagdoll(Body);
                Body.BuildRagdoll(rig);
                Body.FollowRagdoll();
                rig.Release(killingBlow, movementVelocity, Target);
            }

            Destroy(gameObject, Mathf.Max(corpseLifetime, deathDuration));
        }

        protected void Enter(ThreatPhase phase, float duration = 0f)
        {
            Phase = phase;
            PhaseAge = 0f;
            PhaseDuration = duration;
            monsterAnimator.SetPhase(phase, duration);
        }

        protected void EnsurePhase(ThreatPhase phase)
        {
            if (Phase != phase)
                Enter(phase);
        }

        protected void Rest()
        {
            Halt();
            EnsurePhase(ThreatPhase.Idle);
        }

        protected bool UpdateAwareness()
        {
            float limit = aware ? Mathf.Max(detectionRadius, loseRadius) : detectionRadius;
            aware = TargetDistance <= limit || Time.time < alertedUntil;
            return aware;
        }

        protected void Halt()
        {
            if (!Agent.isOnNavMesh)
                return;

            Agent.updateRotation = false;
            Agent.isStopped = true;
            Agent.velocity = Vector3.zero;
            nextRepathTime = 0f;
        }

        protected void Pursue()
        {
            EnsurePhase(ThreatPhase.Move);
            Agent.updateRotation = true;
            Agent.isStopped = false;

            if (Time.time < nextRepathTime)
                return;

            nextRepathTime = Time.time + repathInterval;
            Agent.SetDestination(Target.position);
        }

        protected void Face(Vector3 direction, float deltaTime)
        {
            Vector3 flat = Flatten(direction);
            if (flat.sqrMagnitude < 0.0001f)
                return;

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(flat), turnSpeed * deltaTime);
        }

        protected bool CanSeeTarget()
        {
            return HasLineOfSight(Eye, TargetCenter);
        }

        protected bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            return IsSightClear(from, to, false);
        }

        protected bool HasClearView(Vector3 from, Vector3 to)
        {
            return IsSightClear(from, to, true);
        }

        private bool IsSightClear(Vector3 from, Vector3 to, bool entitiesBlock)
        {
            Vector3 offset = to - from;
            float distance = offset.magnitude;
            if (distance < 0.001f)
                return true;

            int count = Physics.RaycastNonAlloc(from, offset / distance, SightHits, distance, sightMask,
                QueryTriggerInteraction.Ignore);
            if (count == SightHits.Length)
                return false;

            for (int i = 0; i < count; i++)
            {
                Collider candidate = SightHits[i].collider;
                if (IsSelfOrTarget(candidate.transform))
                    continue;

                if (entitiesBlock || candidate.GetComponentInParent<Entity>() == null)
                    return false;
            }

            return true;
        }

        protected bool IsSelfOrTarget(Transform candidate)
        {
            return candidate.IsChildOf(transform) || (Target != null && candidate.IsChildOf(Target));
        }

        protected bool Strike(float amount)
        {
            if (IsDead || !HasLivingTarget)
                return false;

            Vector3 direction = Flatten(Target.position - Position);
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : transform.forward;
            HitsLanded++;
            targetEntity.TakeDamage(new DamageInfo(amount, TargetCenter, direction, gameObject));
            return true;
        }

        protected static Vector3 Flatten(Vector3 vector)
        {
            vector.y = 0f;
            return vector;
        }

        private void ReportSpeed(float deltaTime)
        {
            Vector3 position = transform.position;
            movementVelocity = Vector3.ClampMagnitude(Flatten(position - previousPosition) / deltaTime, 12f);
            float current = movementVelocity.magnitude;
            previousPosition = position;
            measuredSpeed = Mathf.Lerp(measuredSpeed, current, 1f - Mathf.Exp(-SpeedSmoothing * deltaTime));
            monsterAnimator.SetSpeed(measuredSpeed);
        }
    }
}
