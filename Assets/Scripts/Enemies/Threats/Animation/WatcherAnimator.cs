using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [RequireComponent(typeof(WatcherBody))]
    [DefaultExecutionOrder(-100)]
    public sealed class WatcherAnimator : MonsterAnimator
    {
        private Joint pelvis;
        private Joint torso;
        private Joint chest;
        private Joint neck;
        private Joint head;
        private Joint upperJaw;
        private Joint lowerJaw;
        private Joint armLeft;
        private Joint armRight;
        private Joint elbowLeft;
        private Joint elbowRight;
        private Joint handLeft;
        private Joint handRight;
        private Leg leftLeg;
        private Leg rightLeg;

        protected override float Cadence => Mathf.Clamp(0.79f + Speed * 0.29f, 0.79f, 2.65f);

        protected override void BindParts()
        {
            pelvis = Bind("Pelvis");
            torso = Bind("Torso");
            chest = Bind("Chest");
            neck = Bind("Neck");
            head = Bind("Head");
            upperJaw = Bind("UpperJaw");
            lowerJaw = Bind("LowerJaw");
            armLeft = Bind("ArmL");
            armRight = Bind("ArmR");
            elbowLeft = Bind("ElbowL");
            elbowRight = Bind("ElbowR");
            handLeft = Bind("HandL");
            handRight = Bind("HandR");
            leftLeg = BindLeg(pelvis, "", "L");
            rightLeg = BindLeg(pelvis, "", "R");
        }

        protected override void Animate()
        {
            float move = Phase == ThreatPhase.Move ? Mathf.Clamp01(Speed / 1.8f) : 0f;
            float breath = Mathf.Sin(Clock * 2.1f);
            float stride = Mathf.Cos(Tau * Cycle) * move;
            float swing = Mathf.Cos(Tau * (Cycle - 0.065f)) * move;
            float wind = Phase == ThreatPhase.Windup ? Ease(0f, 0.82f, Progress) : 0f;
            float attack = Phase == ThreatPhase.Attack ? 1f - 0.35f * Ease(0.3f, 1f, Progress) : 0f;
            float recover = Phase == ThreatPhase.Recover ? 1f - Ease(0.05f, 0.95f, Progress) : 0f;
            float jaw = Phase == ThreatPhase.Windup ? Ease(0.025f, 0.86f, Progress) : 0f;
            if (Phase == ThreatPhase.Attack)
                jaw = 1f - Ease(0f, 0.32f, Progress);
            float drop = 0.118f * move + 0.104f * wind + 0.155f * attack + 0.065f * recover;
            pelvis.Pose(0f, 5f * stride, 2f * swing,
                new Vector3(0.035f * swing, -0.006f + 0.006f * breath - drop + 0.023f * move * Mathf.Cos(2f * Tau * Cycle),
                    -0.055f * wind + 0.14f * attack));
            torso.Pose(10f + 9f * move - 10f * wind + 26f * attack + 11f * recover - 8f * Hit,
                -8f * stride, -2f * swing);
            chest.Pose(2f * breath + 4f * wind + 8f * attack, -4f * stride, 2f * Hit);
            neck.Pose(11f + 4f * move - 7f * wind + 9f * attack, 3f * swing);
            head.Pose(-18f - 5f * move + 9f * wind - 9f * attack - 11f * Hit,
                2f * stride, -16f + 14f * wind + 1.25f * breath);
            upperJaw.Pose(-22f * jaw);
            lowerJaw.Pose(49f * jaw);
            Glow = 0.52f + 2.1f * wind + 0.6f * attack;

            float reach = -25f * wind - 91f * attack - 21f * recover;
            float spread = 6f + 25f * wind + 8f * attack;
            armLeft.Pose(reach - 14f + 15f * swing, -4f * wind, -spread);
            armRight.Pose(reach + 8f - 11f * swing, 4f * wind, spread);
            elbowLeft.Pose(-8f - 13f * move - 13f * swing - 28f * wind + 9f * attack, 0f, 5f * wind);
            elbowRight.Pose(-8f - 13f * move + 13f * swing - 28f * wind + 9f * attack, 0f, -5f * wind);
            handLeft.Pose(7f * swing + 18f * wind - 23f * attack, -9f * wind);
            handRight.Pose(-7f * swing + 18f * wind - 23f * attack, 9f * wind);
            float stance = Mathf.Lerp(0.5f, 0.37f, Mathf.Clamp01(Speed / 5.2f));
            float travel = Mathf.Min(0.86f, Speed * stance / Cadence) * move;
            Vector3 left = Step(Cycle, travel, 0.205f * move, stance);
            Vector3 right = Step(Cycle + 0.5f, travel, 0.205f * move, stance);
            left.z += 0.18f * attack;
            right.z -= 0.08f * wind;
            leftLeg.Place(left, -38f * left.y);
            rightLeg.Place(right, -38f * right.y);
        }

        protected override void AnimateDeath(float progress)
        {
            float fall = Ease(0.08f, 0.82f, progress * progress * 0.65f + progress * 0.35f);
            float angle = fall * Mathf.PI * 0.5f;
            float settle = Ease(0.55f, 1f, progress);
            float bounce = Mathf.Sin(Mathf.PI * Ease(0.86f, 1f, progress));
            float height = 1.16f * Mathf.Cos(angle) + 0.225f * Mathf.Sin(angle) + 0.024f * bounce;
            pelvis.Pose(-90f * fall, 0f, 0f,
                new Vector3(0f, height - 1.16f, -1.105f * Mathf.Sin(angle)));
            torso.Pose(4f * Mathf.Sin(angle * 2f));
            chest.Pose(-2f * settle);
            neck.Pose(-19f * settle);
            head.Pose(-5f * settle, 28f * settle, 4f * settle);
            upperJaw.Pose(-3f * settle);
            lowerJaw.Pose(8f * settle);
            armLeft.Pose(-5f * fall, 0f, -29f * fall);
            armRight.Pose(-6f * fall, 0f, 36f * fall);
            elbowLeft.Pose(23f * settle);
            elbowRight.Pose(21f * settle);
            handLeft.Pose(9f * settle, -16f * settle);
            handRight.Pose(7f * settle, 18f * settle);
        }

        protected override float WarningSample(float seconds, float progress, float noise)
        {
            float phase = Tau * (376f * seconds + 430f * seconds * seconds)
                + 0.85f * Mathf.Sin(Tau * 21f * seconds);
            float trill = 0.74f + 0.26f * Mathf.Sin(Tau * 15f * seconds);
            return trill * (0.46f * Mathf.Sin(phase) + 0.24f * Mathf.Sin(phase * 1.51f)
                + 0.13f * Mathf.Sin(phase * 2.03f)) + 0.24f * noise;
        }
    }
}
