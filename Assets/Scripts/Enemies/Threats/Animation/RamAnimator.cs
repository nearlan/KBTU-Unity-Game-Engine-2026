using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [RequireComponent(typeof(RamBody))]
    [DefaultExecutionOrder(-100)]
    public sealed class RamAnimator : MonsterAnimator
    {
        private Joint torso;
        private Joint head;
        private Joint shield;
        private Leg frontLeft;
        private Leg frontRight;
        private Leg rearLeft;
        private Leg rearRight;

        private float GaitSpeed => Phase == ThreatPhase.Attack ? Mathf.Max(Speed, 8f) : Speed;
        protected override float Cadence => Mathf.Clamp(0.85f + GaitSpeed * 0.25f, 0.85f, 3.8f);

        protected override void BindParts()
        {
            torso = Bind("Torso");
            head = Bind("Head");
            shield = Bind("Shield");
            frontLeft = BindLeg(torso, "Front", "L");
            frontRight = BindLeg(torso, "Front", "R");
            rearLeft = BindLeg(torso, "Rear", "L");
            rearRight = BindLeg(torso, "Rear", "R");
        }

        protected override void Animate()
        {
            float breath = Mathf.Sin(Clock * 2.65f);
            float move = Phase == ThreatPhase.Move ? Mathf.Clamp01(Speed / 1.7f) : 0f;
            float charge = Phase == ThreatPhase.Attack ? 1f : 0f;
            float run = Mathf.Max(move, charge);
            float wind = Phase == ThreatPhase.Windup ? Ease(0f, 0.81f, Progress) : 0f;
            float recover = Phase == ThreatPhase.Recover ? 1f - Ease(0.08f, 1f, Progress) : 0f;
            float stun = Phase == ThreatPhase.Stunned ? 1f - 0.55f * Progress : 0f;
            float sway = Mathf.Sin(Age * 6.7f) * stun;
            float impact = Phase == ThreatPhase.Stunned ? 1f - Ease(0f, 0.24f, Age) : 0f;
            float bob = Mathf.Cos(Cycle * Tau * 2f) * run;
            float drop = 0.075f * move + 0.14f * charge + 0.115f * wind + 0.13f * stun + 0.07f * recover;
            float pitch = 3f * move + 5f * charge + 5f * wind + 5f * stun - 6f * impact;
            torso.Pose(pitch - 4f * Hit, 4f * sway, 7f * sway,
                new Vector3(0.058f * sway, 0.009f * breath + 0.024f * bob - drop,
                    -0.075f * wind + 0.065f * charge - 0.068f * impact - 0.025f * Hit));
            head.Pose(7f + 1.3f * breath + 9f * wind + 6f * charge + 11f * stun + 5f * recover - 7f * Hit,
                -9f * sway, -5f * sway - 5f * (1f - charge));
            shield.Pose(5f * wind + 16f * charge + 3f * recover + 7f * stun,
                2f * sway, 4f * sway);
            Glow = 0.66f + 1.65f * wind + 0.8f * charge - 0.55f * stun;

            float stance = Mathf.Lerp(0.49f, 0.23f, charge);
            float travel = Mathf.Min(0.64f, GaitSpeed / Cadence * stance) * run;
            float height = (0.125f + 0.075f * charge) * run;
            Vector3 fl = Step(Cycle, travel, height, stance);
            Vector3 fr = Step(Cycle + 0.5f, travel, height, stance);
            Vector3 rl = Step(Cycle + 0.5f + 0.12f * charge, travel, height, stance);
            Vector3 rr = Step(Cycle + 0.12f * charge, travel, height, stance);
            if (Phase == ThreatPhase.Windup)
            {
                float t = Mathf.Clamp01((Progress - 0.035f) / 0.865f);
                float weight = Ease(0f, 0.085f, t) * (1f - Ease(0.91f, 1f, t));
                fr = Step(0.5f + t * 2f, 0.39f, 0.195f, 0.5f) * weight;
                fr.x = 0.035f * weight;
            }

            frontLeft.Place(fl, -28f * fl.y);
            frontRight.Place(fr, -43f * fr.y);
            rearLeft.Place(rl, -22f * rl.y);
            rearRight.Place(rr, -22f * rr.y);
        }

        protected override void AnimateDeath(float progress)
        {
            float fall = Ease(0.04f, 0.72f, progress);
            float rebound = Mathf.Sin(Mathf.PI * Ease(0.72f, 1f, progress));
            float fold = Ease(0.03f, 0.8f, progress);
            torso.Pose(2f * fall, -4f * fall, -3f * fall,
                new Vector3(0.035f * fall, -0.397f * fall + 0.025f * rebound, -0.075f * fall));
            head.Pose(4f * fall - 3f * rebound, 13f * fall, 5f * fall);
            shield.Pose(-6f * fall, 0f, -2f * fall);
            frontLeft.Place(new Vector3(-0.16f, 0.012f, 0.25f) * fold, 0f, -8f * fold);
            frontRight.Place(new Vector3(0.19f, 0.012f, 0.19f) * fold, 0f, 8f * fold);
            rearLeft.Place(new Vector3(-0.14f, 0.012f, -0.24f) * fold, 0f, -10f * fold);
            rearRight.Place(new Vector3(0.18f, 0.012f, -0.19f) * fold, 0f, 10f * fold);
        }

        protected override float WarningSample(float seconds, float progress, float noise)
        {
            float phase = Tau * (118f * seconds - 43f * seconds * seconds);
            float rasp = 0.56f + 0.44f * Mathf.Sin(Tau * 7.5f * seconds);
            return 0.4f * Mathf.Sin(phase) + 0.22f * Mathf.Sin(phase * 2.015f) + 0.56f * rasp * noise;
        }
    }
}
