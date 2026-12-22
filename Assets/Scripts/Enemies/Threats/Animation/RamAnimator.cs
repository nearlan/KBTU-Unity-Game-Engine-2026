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
        protected override float Cadence => Mathf.Clamp(.85f + GaitSpeed * .25f, .85f, 3.8f);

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
            float wind = Phase == ThreatPhase.Windup ? Ease(0f, .81f, Progress) : 0f;
            float recover = Phase == ThreatPhase.Recover ? 1f - Ease(.08f, 1f, Progress) : 0f;
            float stun = Phase == ThreatPhase.Stunned ? 1f - .55f * Progress : 0f;
            float sway = Mathf.Sin(Age * 6.7f) * stun;
            float impact = Phase == ThreatPhase.Stunned ? 1f - Ease(0f, .24f, Age) : 0f;
            float bob = Mathf.Cos(Cycle * Tau * 2f) * run;
            float drop = .075f * move + .14f * charge + .115f * wind + .13f * stun + .07f * recover;
            float pitch = 3f * move + 5f * charge + 5f * wind + 5f * stun - 6f * impact;
            torso.Pose(pitch - 4f * Hit, 4f * sway, 7f * sway,
                new Vector3(.058f * sway, .009f * breath + .024f * bob - drop,
                    -.075f * wind + .065f * charge - .068f * impact - .025f * Hit));
            head.Pose(7f + 1.3f * breath + 9f * wind + 6f * charge + 11f * stun + 5f * recover - 7f * Hit,
                -9f * sway, -5f * sway - 5f * (1f - charge));
            shield.Pose(5f * wind + 16f * charge + 3f * recover + 7f * stun,
                2f * sway, 4f * sway);
            Glow = .66f + 1.65f * wind + .8f * charge - .55f * stun;

            float stance = Mathf.Lerp(.49f, .23f, charge);
            float travel = Mathf.Min(.64f, GaitSpeed / Cadence * stance) * run;
            float height = (.125f + .075f * charge) * run;
            Vector3 fl = Step(Cycle, travel, height, stance);
            Vector3 fr = Step(Cycle + .5f, travel, height, stance);
            Vector3 rl = Step(Cycle + .5f + .12f * charge, travel, height, stance);
            Vector3 rr = Step(Cycle + .12f * charge, travel, height, stance);
            if (Phase == ThreatPhase.Windup)
            {
                float t = Mathf.Clamp01((Progress - .035f) / .865f);
                float weight = Ease(0f, .085f, t) * (1f - Ease(.91f, 1f, t));
                fr = Step(.5f + t * 2f, .39f, .195f, .5f) * weight;
                fr.x = .035f * weight;
            }

            frontLeft.Place(fl, -28f * fl.y);
            frontRight.Place(fr, -43f * fr.y);
            rearLeft.Place(rl, -22f * rl.y);
            rearRight.Place(rr, -22f * rr.y);
        }

        protected override void AnimateDeath(float progress)
        {
            float fall = Ease(.04f, .72f, progress);
            float rebound = Mathf.Sin(Mathf.PI * Ease(.72f, 1f, progress));
            float fold = Ease(.03f, .8f, progress);
            torso.Pose(2f * fall, -4f * fall, -3f * fall,
                new Vector3(.035f * fall, -.397f * fall + .025f * rebound, -.075f * fall));
            head.Pose(4f * fall - 3f * rebound, 13f * fall, 5f * fall);
            shield.Pose(-6f * fall, 0f, -2f * fall);
            frontLeft.Place(new Vector3(-.16f, .012f, .25f) * fold, 0f, -8f * fold);
            frontRight.Place(new Vector3(.19f, .012f, .19f) * fold, 0f, 8f * fold);
            rearLeft.Place(new Vector3(-.14f, .012f, -.24f) * fold, 0f, -10f * fold);
            rearRight.Place(new Vector3(.18f, .012f, -.19f) * fold, 0f, 10f * fold);
        }

        protected override float WarningSample(float seconds, float progress, float noise)
        {
            float phase = Tau * (118f * seconds - 43f * seconds * seconds);
            float rasp = .56f + .44f * Mathf.Sin(Tau * 7.5f * seconds);
            return .4f * Mathf.Sin(phase) + .22f * Mathf.Sin(phase * 2.015f) + .56f * rasp * noise;
        }
    }
}
