using UnityEngine;
using UnityEngine.AI;

namespace RUSH.Enemies.Common
{
    [RequireComponent(typeof(EnemyAttack), typeof(Ragdoll), typeof(NavMeshAgent))]
    public sealed class ZombieMotion : MonoBehaviour
    {
        [SerializeField] private Transform hips;
        [SerializeField] private Transform waist;
        [SerializeField] private Transform chest;
        [SerializeField] private Transform head;
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform rightArm;
        [SerializeField] private Transform leftElbow;
        [SerializeField] private Transform rightElbow;
        [SerializeField] private Transform leftThigh;
        [SerializeField] private Transform rightThigh;
        [SerializeField] private Transform leftKnee;
        [SerializeField] private Transform rightKnee;
        [SerializeField] private Transform leftFoot;
        [SerializeField] private Transform rightFoot;

        private EnemyAttack attack;
        private Ragdoll ragdoll;
        private NavMeshAgent agent;
        private Vector3 restHips;
        private Vector3 previous;
        private float phase;
        private float stride;
        private float clock;
        private float strike;
        private float flinch;
        private float ground;
        private Leg left;
        private Leg right;

        private void Awake()
        {
            attack = GetComponent<EnemyAttack>();
            ragdoll = GetComponent<Ragdoll>();
            agent = GetComponent<NavMeshAgent>();
            restHips = hips.localPosition;
            previous = transform.position;
            clock = (GetEntityId().GetHashCode() % 101) * 0.13f;
            left = new Leg(leftThigh, leftKnee, leftFoot, transform);
            right = new Leg(rightThigh, rightKnee, rightFoot, transform);
        }

        private void OnEnable() => attack.Attacked += Swing;
        private void OnDisable() => attack.Attacked -= Swing;
        private void Swing() => strike = 1f;

        private void LateUpdate()
        {
            if (ragdoll.IsActive || Time.deltaTime <= 0f)
                return;

            float dt = Time.deltaTime;
            clock += dt;
            Vector3 delta = transform.position - previous;
            previous = transform.position;
            float speed = agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
            stride = Mathf.MoveTowards(stride, Mathf.Clamp01(speed / 1.2f), dt * 6f);

            const float cycleLength = 1.68f;
            phase = Mathf.Repeat(phase + Vector3.Dot(delta, transform.forward) / cycleLength, 1f);
            float step = Mathf.Sin(phase * 2f * Mathf.PI) * stride;
            float weight = Mathf.Cos(phase * 2f * Mathf.PI) * stride;
            float breath = Mathf.Sin(clock * 1.54f + 0.4f * Mathf.Sin(clock * 0.81f));
            float rush = Mathf.InverseLerp(1.2f, 3.5f, speed);
            float reach = Mathf.SmoothStep(0f, 1f, strike);
            float rake = Mathf.Sin(strike * Mathf.PI);
            strike = Mathf.Max(0, strike - dt * 2.25f);
            float catchPose = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.77f, 0.98f,
                Mathf.Sin(clock * 2.13f) * Mathf.Cos(clock * 0.78f)));
            flinch = Mathf.MoveTowards(flinch, catchPose, dt * (catchPose > flinch ? 16f : 3f));

            ground = Mathf.MoveTowards(ground, FloorOffset(), dt * 2.2f);
            hips.localPosition = restHips + new Vector3(-0.031f * step,
                ground - 0.04f - stride * (0.064f + 0.035f * weight * weight) - 0.027f * reach, 0);
            hips.localRotation = Quaternion.Euler(0, -5 * weight, -2 * step);
            waist.localRotation = Quaternion.Euler(8 + 6 * rush + 9 * reach, 4 * weight, -4 + 3 * step);
            chest.localRotation = Quaternion.Euler(9 + 2 * breath + 8 * reach, -8 + 6 * weight - 17 * reach, 7);
            head.localRotation = Quaternion.Euler(-13 - 6 * rush - 16 * reach - 9 * flinch,
                9 - 5 * weight + 13 * reach + 10 * flinch, -15 + 13 * flinch + breath);
            leftArm.localRotation = Quaternion.Euler(31 + 8 * step - 22 * rush + 16 * reach, -9, -8);
            rightArm.localRotation = Quaternion.Euler(36 - 11 * step - 17 * rush - 92 * reach,
                7 * reach - 37 * rake, 8 + 16 * reach);
            leftElbow.localRotation = Quaternion.Euler(7 - 5 * step, 8, 0);
            rightElbow.localRotation = Quaternion.Euler(-15 - 8 * step + 21 * reach, -4, 0);

            left.Place(phase, cycleLength, stride, 0.44f, 0.125f, ground);
            right.Place(Mathf.Repeat(phase + 0.48f, 1f), cycleLength, stride, 0.38f, 0.046f, ground);
        }

        private float FloorOffset()
        {
            Vector3 position = transform.position;
            if (!Physics.Raycast(position + Vector3.up * 0.32f, Vector3.down, out RaycastHit hit, 0.58f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return 0f;

            if (hit.transform.IsChildOf(transform) || hit.normal.y <= 0.6f)
                return 0f;

            return Mathf.Clamp(hit.point.y - position.y, -0.22f, 0.18f);
        }

        private sealed class Leg
        {
            private readonly Transform thigh;
            private readonly Transform knee;
            private readonly Transform foot;
            private readonly Transform root;
            private readonly Vector3 rest;
            private readonly Vector3 upper;
            private readonly Vector3 lower;

            public Leg(Transform thigh, Transform knee, Transform foot, Transform root)
            {
                this.thigh = thigh;
                this.knee = knee;
                this.foot = foot;
                this.root = root;
                rest = root.InverseTransformPoint(foot.position);
                upper = knee.localPosition;
                lower = foot.localPosition;
            }

            public void Place(float cycle, float distance, float blend, float stance, float lift, float ground)
            {
                float swing = Mathf.InverseLerp(stance, 1, cycle);
                float arc = Mathf.Sin(swing * Mathf.PI);
                float travel = distance * (stance * 0.5f - cycle + Mathf.SmoothStep(0, 1, swing));
                Vector3 target = rest + Vector3.up * ground + new Vector3(0, lift * arc, travel) * blend;
                Vector3 offset = thigh.parent.InverseTransformPoint(root.TransformPoint(target)) - thigh.localPosition;
                float a = upper.magnitude;
                float b = lower.magnitude;
                float d = Mathf.Clamp(offset.magnitude, Mathf.Abs(a - b) + 0.001f, a + b - 0.001f);
                Vector3 axis = offset.normalized;
                Vector3 forward = Vector3.ProjectOnPlane(Vector3.forward, axis).normalized;
                float along = (a * a - b * b + d * d) / (2 * d);
                Vector3 bend = along * axis + Mathf.Sqrt(Mathf.Max(0, a * a - along * along)) * forward;
                thigh.localRotation = Quaternion.FromToRotation(upper, bend);
                knee.localRotation = Quaternion.Inverse(thigh.localRotation) * Quaternion.FromToRotation(lower, axis * d - bend);
                foot.rotation = root.rotation * Quaternion.Euler(arc * blend * lift * 136, 0, 0);
            }
        }
    }
}
