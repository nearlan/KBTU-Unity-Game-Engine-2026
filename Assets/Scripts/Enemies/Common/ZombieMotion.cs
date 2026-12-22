using UnityEngine;
using UnityEngine.AI;

namespace RUSH.Enemies.Common
{
    [RequireComponent(typeof(EnemyAttack), typeof(Ragdoll), typeof(NavMeshAgent))]
    public sealed class ZombieMotion : MonoBehaviour
    {
        [SerializeField] private Transform hips, waist, chest, head;
        [SerializeField] private Transform leftArm, rightArm, leftElbow, rightElbow;
        [SerializeField] private Transform leftThigh, rightThigh, leftKnee, rightKnee, leftFoot, rightFoot;

        private EnemyAttack attack;
        private Ragdoll ragdoll;
        private NavMeshAgent agent;
        private Vector3 restHips, previous;
        private float phase, stride, clock, strike, flinch, ground;
        private Leg left, right;

        private void Awake()
        {
            attack = GetComponent<EnemyAttack>();
            ragdoll = GetComponent<Ragdoll>();
            agent = GetComponent<NavMeshAgent>();
            restHips = hips.localPosition;
            previous = transform.position;
            clock = (GetEntityId().GetHashCode() % 101) * .13f;
            left = new Leg(leftThigh, leftKnee, leftFoot, transform);
            right = new Leg(rightThigh, rightKnee, rightFoot, transform);
        }

        private void OnEnable() => attack.Attacked += Swing;
        private void OnDisable() => attack.Attacked -= Swing;
        private void Swing() => strike = 1f;

        private void LateUpdate()
        {
            if (ragdoll.IsActive || Time.deltaTime <= 0f) return;
            float dt = Time.deltaTime;
            clock += dt;
            Vector3 delta = transform.position - previous;
            previous = transform.position;
            float speed = agent.isOnNavMesh ? agent.velocity.magnitude : 0f;
            stride = Mathf.MoveTowards(stride, Mathf.Clamp01(speed / 1.2f), dt * 6f);

            // Advance by distance. A held foot travels backwards as fast as the root moves.
            const float cycleLength = 1.68f;
            phase = Mathf.Repeat(phase + Vector3.Dot(delta, transform.forward) / cycleLength, 1f);
            float step = Mathf.Sin(phase * 2f * Mathf.PI) * stride;
            float weight = Mathf.Cos(phase * 2f * Mathf.PI) * stride;
            float breath = Mathf.Sin(clock * 1.54f + .4f * Mathf.Sin(clock * .81f));
            float rush = Mathf.InverseLerp(1.2f, 3.5f, speed);
            float reach = Mathf.SmoothStep(0f, 1f, strike);
            float rake = Mathf.Sin(strike * Mathf.PI);
            strike = Mathf.Max(0, strike - dt * 2.25f);
            // Brief, irregular head catches interrupt long intervals of stillness.
            float catchPose = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.77f, .98f,
                Mathf.Sin(clock * 2.13f) * Mathf.Cos(clock * .78f)));
            flinch = Mathf.MoveTowards(flinch, catchPose, dt * (catchPose > flinch ? 16f : 3f));

            // A baked NavMesh can sit above the visible floor. Move only the skin.
            float floor = 0;
            if (Physics.Raycast(transform.position + Vector3.up * .32f, Vector3.down, out var hit,
                    .58f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(transform) && hit.normal.y > .6f)
                floor = Mathf.Clamp(hit.point.y - transform.position.y, -.22f, .18f);
            ground = Mathf.MoveTowards(ground, floor, dt * 2.2f);
            hips.localPosition = restHips + new Vector3(-.031f * step,
                ground - .04f - stride * (.064f + .035f * weight * weight) - .027f * reach, 0);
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

            left.Place(phase, cycleLength, stride, .44f, .125f, ground);
            right.Place(Mathf.Repeat(phase + .48f, 1f), cycleLength, stride, .38f, .046f, ground);
        }

        private sealed class Leg
        {
            private readonly Transform thigh, knee, foot, root;
            private readonly Vector3 rest, upper, lower;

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
                float travel = distance * (stance * .5f - cycle + Mathf.SmoothStep(0, 1, swing));
                Vector3 target = rest + Vector3.up * ground + new Vector3(0, lift * arc, travel) * blend;
                Vector3 offset = thigh.parent.InverseTransformPoint(root.TransformPoint(target)) - thigh.localPosition;
                float a = upper.magnitude, b = lower.magnitude;
                float d = Mathf.Clamp(offset.magnitude, Mathf.Abs(a - b) + .001f, a + b - .001f);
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
