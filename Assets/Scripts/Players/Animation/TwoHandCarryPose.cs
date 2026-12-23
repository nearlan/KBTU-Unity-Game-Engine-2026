using RUSH.Items;
using UnityEngine;

namespace RUSH.Players.Animation
{
    [System.Serializable]
    public sealed class TwoHandCarryPose
    {
        [SerializeField] private RuntimeAnimatorController controller;
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform rightHand;
        [SerializeField, Min(0.01f)] private float liftDuration = 0.34f;
        [SerializeField, Min(0.01f)] private float lowerDuration = 0.22f;

        private float lift;
        private float stride;
        private float movement;
        private float elapsed;
        private float pullback;
        private bool lowering;

        public bool IsConfigured => controller != null && leftHand != null && rightHand != null;
        public bool IsLowering => lowering;

        public void Begin(Animator animator)
        {
            lift = stride = movement = elapsed = pullback = 0f;
            lowering = false;
            animator.runtimeAnimatorController = controller;
            animator.Rebind();
        }

        public void Lower() => lowering = true;

        public void UpdateMovement(float amount, bool running)
        {
            movement = Mathf.MoveTowards(movement, amount, Time.deltaTime * 6f);
            stride += Time.deltaTime * (running ? 11f : 7.5f) * movement;
        }

        public bool Animate(LargeItem item, Transform view, Transform player)
        {
            elapsed += Time.deltaTime;
            lift = Mathf.MoveTowards(lift, lowering ? 0f : 1f, Time.deltaTime / (lowering ? lowerDuration : liftDuration));
            float down = Mathf.SmoothStep(1f, 0f, lift);
            float sway = Mathf.Sin(stride) * movement;
            float bob = Mathf.Sin(elapsed * 2.6f) * 0.004f + Mathf.Cos(stride * 2f) * 0.009f * movement;
            Vector3 offset = item.CarryOffset + new Vector3(sway * 0.014f, bob - down * 0.29f, -down * 0.13f);
            Quaternion rotation = view.rotation * Quaternion.Euler(6f + down * 12f, sway * 1.4f, sway * 1.8f);
            float clearance = item.Clearance(view.position, rotation, view.TransformDirection(offset.normalized),
                offset.magnitude, player);
            float obstruction = Mathf.Clamp(offset.magnitude - clearance, 0f, 0.12f);
            pullback = Mathf.MoveTowards(pullback, obstruction, Time.deltaTime * 1.2f);
            offset.z -= pullback;
            offset.y -= pullback * 0.3f;
            item.transform.SetPositionAndRotation(view.TransformPoint(offset), rotation);
            Reach(leftHand, item.LeftGrip, view, -1f);
            Reach(rightHand, item.RightGrip, view, 1f);
            return lowering && lift <= 0f;
        }

        private static void Reach(Transform hand, Transform grip, Transform view, float side)
        {
            Transform elbow = hand.parent;
            Transform shoulder = elbow.parent;
            float upperLength = Vector3.Distance(shoulder.position, elbow.position);
            float lowerLength = Vector3.Distance(elbow.position, hand.position);
            Vector3 target = grip.position - shoulder.position;
            float distance = Mathf.Clamp(target.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.001f,
                upperLength + lowerLength - 0.001f);
            Vector3 direction = target.normalized;
            Vector3 pole = Vector3.ProjectOnPlane(view.right * (side * 0.8f) - view.up, direction).normalized;
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float bend = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 upper = direction * along + pole * bend;
            Vector3 lower = direction * distance - upper;
            shoulder.rotation = ArmRotation(upper, view.right, side);
            elbow.rotation = ArmRotation(lower, view.right, side);
            hand.rotation = ArmRotation(grip.forward, grip.right, side);
        }

        private static Quaternion ArmRotation(Vector3 direction, Vector3 right, float side)
        {
            Vector3 forward = Vector3.Cross(direction, right) * side;
            return Quaternion.LookRotation(forward, Vector3.Cross(forward, direction * side));
        }
    }
}
