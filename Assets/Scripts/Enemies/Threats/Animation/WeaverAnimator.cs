using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [RequireComponent(typeof(WeaverBody))]
    [DefaultExecutionOrder(-100)]
    public sealed class WeaverAnimator : MonsterAnimator
    {
        private readonly Leg[] legs = new Leg[8];
        private Joint torso;
        private Joint abdomen;
        private Joint head;
        private Joint fangLeft;
        private Joint fangRight;

        protected override float Cadence => Mathf.Clamp(1.2f + Speed * .52f, 1.2f, 4.2f);

        protected override void BindParts()
        {
            torso = Bind("Torso");
            abdomen = Bind("Abdomen");
            head = Bind("Head");
            fangLeft = Bind("FangL");
            fangRight = Bind("FangR");
            for (int i = 0; i < 4; i++)
            {
                legs[i] = BindLeg(torso, "", "L" + i);
                legs[i + 4] = BindLeg(torso, "", "R" + i);
            }
        }

        protected override void Animate()
        {
            float move = Phase == ThreatPhase.Move ? Mathf.Clamp01(Speed / 1.35f) : 0f;
            float wind = Phase == ThreatPhase.Windup ? Ease(0f, .9f, Progress) : 0f;
            float attack = Phase == ThreatPhase.Attack ? 1f - .55f * Ease(.25f, 1f, Progress) : 0f;
            float recover = Phase == ThreatPhase.Recover ? 1f - Ease(0f, 1f, Progress) : 0f;
            float pulse = .5f + .5f * Mathf.Sin(Clock * 4.8f);
            if (Phase == ThreatPhase.Windup)
                pulse = .5f + .5f * Mathf.Sin(Tau * (1.55f * Progress + 2.2f * Progress * Progress));
            float expansion = .026f * pulse + wind * (.075f + .09f * pulse) - .155f * attack - .04f * recover;
            float bob = Mathf.Sin(Cycle * Tau * 2f) * move;
            torso.Pose(2.5f * move + 4f * wind - 8f * attack + 3f * recover - 4f * Hit,
                1.4f * move * Mathf.Sin(Cycle * Tau), 1.8f * move * Mathf.Cos(Cycle * Tau),
                new Vector3(0f, .012f * bob - .026f * move - .032f * wind - .05f * attack,
                    -.042f * wind + .07f * attack - .025f * Hit));
            abdomen.Pose(-3f * pulse - 13f * wind + 17f * attack + 4f * recover,
                0f, 2f * move * Mathf.Sin(Cycle * Tau),
                new Vector3(0f, .012f * pulse + .025f * wind - .041f * attack, -.032f * wind));
            abdomen.Scale = Vector3.Scale(abdomen.Rest.Scale,
                new Vector3(1f + expansion * .8f, 1f + expansion, 1f + expansion * .62f));
            float twitch = Ease(.83f, .97f, Mathf.Sin(Clock * 4.7f) * Mathf.Cos(Clock * 1.65f)) * (1f - wind);
            head.Pose(2f * pulse - 7f * wind + 9f * attack - 6f * Hit, -14f * twitch, 8f * twitch);
            fangLeft.Pose(-13f * wind + 9f * attack, -17f * wind + 5f * attack, -6f * wind);
            fangRight.Pose(-13f * wind + 9f * attack, 17f * wind - 5f * attack, 6f * wind);
            Glow = .27f + .19f * pulse + wind * (1.55f + 2.4f * pulse) + .7f * attack;

            float travel = Mathf.Min(.47f, Speed * .46f / Cadence) * move;
            for (int i = 0; i < legs.Length; i++)
            {
                int pair = i % 4;
                float side = i < 4 ? -1f : 1f;
                float phase = Cycle + pair * .47f + (i >= 4 ? .5f : 0f);
                Vector3 step = Step(phase, travel, .115f * move, .46f);
                step.x = side * (.32f * step.y + .045f * wind);
                step.z += (1.5f - pair) * .032f * wind;
                if (pair == 0)
                {
                    step.y += .075f * wind;
                    step.z += .105f * attack;
                }
                legs[i].Place(step, -28f * step.y, side * 9f * wind);
            }
        }

        protected override void AnimateDeath(float progress)
        {
            float fall = Ease(.025f, .68f, progress);
            float fold = Ease(.1f, .91f, progress);
            float rebound = Mathf.Sin(Mathf.PI * Ease(.68f, 1f, progress));
            torso.Pose(2f * fall, -6f * fall, 3f * fall,
                new Vector3(0f, -.153f * fall + .019f * rebound, -.026f * fall));
            abdomen.Pose(7f * fold, 0f, -5f * fold,
                new Vector3(0f, -.047f * fall, -.038f * fall));
            abdomen.Scale = Vector3.Scale(abdomen.Rest.Scale,
                new Vector3(1f + .08f * fold, 1f - .19f * fold, 1f + .025f * fold));
            head.Pose(11f * fold);
            fangLeft.Pose(-16f * fold, 11f * fold);
            fangRight.Pose(-16f * fold, -11f * fold);
            for (int i = 0; i < legs.Length; i++)
            {
                int pair = i % 4;
                float side = i < 4 ? -1f : 1f;
                float curl = Ease(.07f + pair * .045f, .83f + pair * .045f, progress);
                float twitch = Mathf.Sin(progress * Tau * 3f + pair) * Mathf.Sin(Mathf.PI * progress) * .028f;
                Vector3 offset = new(-side * .31f * curl, .125f * curl + twitch,
                    -(1.5f - pair) * .13f * curl);
                legs[i].Place(offset, 14f * curl, -side * 48f * curl);
            }
        }

        protected override float WarningSample(float seconds, float progress, float noise)
        {
            float phase = Tau * (220f * seconds + 125f * seconds * seconds);
            float pulse = .5f + .5f * Mathf.Sin(Tau * (8f * seconds + 8f * seconds * seconds));
            float clicks = pulse * pulse * pulse;
            return (.24f + .19f * pulse) * Mathf.Sin(phase)
                + .17f * Mathf.Sin(phase * 2.73f) + .65f * noise * clicks;
        }
    }
}
