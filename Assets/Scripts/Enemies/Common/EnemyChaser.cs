using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace RUSH.Enemies.Common
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class EnemyChaser : MonoBehaviour
    {
        private static readonly List<EnemyChaser> Active = new();
        private static readonly RaycastHit[] SightHits = new RaycastHit[16];

        [Header("Movement")]
        [SerializeField, Min(0.05f)] private float repathInterval = 0.2f;
        [SerializeField, Min(0.1f)] private float wanderSpeed = 1.2f;
        [SerializeField, Min(0.1f)] private float chaseSpeed = 3.5f;

        [Header("Wander")]
        [SerializeField, Min(1f)] private float wanderRadius = 15f;
        [SerializeField] private Vector2 wanderPause = new(1.5f, 5f);

        [Header("Senses")]
        [SerializeField, Min(1f)] private float sightRange = 22f;
        [SerializeField, Range(10f, 360f)] private float sightAngle = 120f;
        [SerializeField, Min(0f)] private float hearingRange = 4f;
        [SerializeField, Min(0f)] private float eyeHeight = 1.6f;
        [SerializeField, Min(0f)] private float memory = 6f;
        [SerializeField, Min(0f)] private float alertRadius = 10f;

        [Header("Knockback")]
        [SerializeField, Min(0f)] private float knockbackDamping = 10f;
        [SerializeField, Min(0f)] private float maxKnockbackSpeed = 12f;

        private NavMeshAgent agent;
        private Transform target;
        private Collider targetCollider;
        private Vector3 knockbackVelocity;
        private Vector3 wanderCenter;
        private Vector3 lastKnownPosition;
        private float lastSeenTime;
        private float nextThinkTime;
        private float resumeWanderTime;
        private bool waiting;

        public bool IsChasing { get; private set; }

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.speed = wanderSpeed;
            wanderCenter = transform.position;
            Pause();
        }

        private void OnEnable() => Active.Add(this);

        private void OnDisable() => Active.Remove(this);

        private void Update()
        {
            if (knockbackVelocity.sqrMagnitude > 0.001f)
            {
                if (agent.isOnNavMesh)
                    agent.Move(knockbackVelocity * Time.deltaTime);

                knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero, 1f - Mathf.Exp(-knockbackDamping * Time.deltaTime));
            }

            if (!agent.isOnNavMesh || Time.time < nextThinkTime)
                return;

            nextThinkTime = Time.time + repathInterval;

            if (CanSeeTarget())
                Spot();

            if (IsChasing)
                Chase();
            else
                Wander();
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            targetCollider = newTarget != null ? newTarget.GetComponent<Collider>() : null;
        }

        internal void Place(Vector3 position, float yaw)
        {
            agent.Warp(position);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            wanderCenter = position;
        }

        public void Alert()
        {
            if (target != null)
                Spot();
        }

        public void ApplyKnockback(Vector3 impulse)
        {
            Vector3 planarImpulse = new(impulse.x, 0f, impulse.z);
            knockbackVelocity = Vector3.ClampMagnitude(knockbackVelocity + planarImpulse, maxKnockbackSpeed);
        }

        public void Stop()
        {
            knockbackVelocity = Vector3.zero;

            if (agent.isOnNavMesh)
                agent.isStopped = true;

            agent.enabled = false;
            enabled = false;
        }

        private void Spot()
        {
            lastSeenTime = Time.time;
            lastKnownPosition = target.position;

            if (IsChasing)
                return;

            StartChase();

            foreach (EnemyChaser other in Active)
            {
                if (other != this && !other.IsChasing && other.target == target
                    && (other.transform.position - transform.position).sqrMagnitude < alertRadius * alertRadius)
                {
                    other.lastSeenTime = Time.time;
                    other.lastKnownPosition = lastKnownPosition;
                    other.StartChase();
                }
            }
        }

        private void StartChase()
        {
            IsChasing = true;
            waiting = false;
            agent.speed = chaseSpeed;
        }

        private void Chase()
        {
            if (target == null || Time.time - lastSeenTime > memory)
            {
                IsChasing = false;
                agent.speed = wanderSpeed;
                wanderCenter = lastKnownPosition;
                agent.SetDestination(lastKnownPosition);
                return;
            }

            agent.SetDestination(target.position);
        }

        private void Wander()
        {
            if (agent.pathPending || agent.remainingDistance > agent.stoppingDistance + 0.2f)
                return;

            if (!waiting)
            {
                Pause();
                return;
            }

            if (Time.time < resumeWanderTime)
                return;

            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            Vector3 point = wanderCenter + new Vector3(offset.x, 0f, offset.y);

            if (NavMesh.SamplePosition(point, out NavMeshHit hit, 3f, NavMesh.AllAreas) && agent.SetDestination(hit.position))
                waiting = false;
        }

        private void Pause()
        {
            waiting = true;
            resumeWanderTime = Time.time + Random.Range(wanderPause.x, wanderPause.y);
        }

        private bool CanSeeTarget()
        {
            if (target == null)
                return false;

            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 aim = targetCollider != null ? targetCollider.bounds.center : target.position + Vector3.up;
            Vector3 toTarget = aim - eye;
            float distance = toTarget.magnitude;

            if (distance > sightRange)
                return false;

            if (distance <= hearingRange)
                return true;

            Vector3 flat = new(toTarget.x, 0f, toTarget.z);
            if (!IsChasing && Vector3.Angle(transform.forward, flat) > sightAngle * 0.5f)
                return false;

            return HasLineOfSight(eye, toTarget / distance, distance);
        }

        private bool HasLineOfSight(Vector3 eye, Vector3 direction, float distance)
        {
            int count = Physics.RaycastNonAlloc(eye, direction, SightHits, distance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            Transform blocker = null;

            for (int i = 0; i < count; i++)
            {
                Transform hit = SightHits[i].transform;
                if (SightHits[i].distance >= nearest || hit.IsChildOf(transform) || hit.GetComponentInParent<EnemyChaser>() != null)
                    continue;

                nearest = SightHits[i].distance;
                blocker = hit;
            }

            return blocker == null || blocker.IsChildOf(target);
        }
    }
}
