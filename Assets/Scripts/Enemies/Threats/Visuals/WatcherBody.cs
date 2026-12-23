using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DefaultExecutionOrder(-200)]
    public sealed class WatcherBody : MonsterBody
    {
        private static readonly Color Skin = new(0.246f, 0.236f, 0.22f);
        private static readonly Color Tendon = new(0.094f, 0.07f, 0.073f);
        private static readonly Color Shadow = new(0.071f, 0.065f, 0.086f);
        private static readonly Color Ivory = new(0.55f, 0.495f, 0.41f);
        private static readonly Color Mouth = new(0.37f, 0.065f, 0.091f);
        private static readonly Color Gaze = new(0.74f, 0.69f, 0.55f);

        public override Bounds BodyBounds => new(new Vector3(0f, 1.3f, 0.045f), new Vector3(0.76f, 2.6f, 0.72f));

        internal override void BuildRagdoll(MonsterRagdoll rig)
        {
            Rigidbody hips = rig.Bone("Pelvis", null, 9, new(-0.08f, 0, 0), new(0.08f, 0, 0), 0.15f);
            Rigidbody trunk = rig.Bone("Torso", hips, 13, new(0, 0.09f, 0), new(0, 0.64f, 0.04f), 0.19f, 36);
            rig.Bone("Head", trunk, 4, new(0, -0.06f, 0.03f), new(0, 0.06f, 0.03f), 0.17f, 48);
            foreach (string side in new[] { "L", "R" })
            {
                Rigidbody arm = rig.Limb("Arm" + side, "Elbow" + side, trunk, 3, 0.088f, 85);
                Rigidbody forearm = rig.Limb("Elbow" + side, "Hand" + side, arm, 2, 0.07f, 80);
                rig.Bone("Hand" + side, forearm, 0.8f, new(0, -0.03f, 0), new(0, -0.21f, 0.09f), 0.065f, 45);
                Rigidbody thigh = rig.Limb("Leg" + side, "Knee" + side, hips, 6, 0.12f, 63);
                rig.Limb("Knee" + side, "Foot" + side, thigh, 3, 0.09f, 80);
            }
        }

        protected override void Build()
        {
            Transform pelvis = Joint("Pelvis", VisualRoot, new Vector3(0f, 1.16f, -0.055f));
            Oval(pelvis, Vector3.zero, new Vector3(0.235f, 0.18f, 0.17f), fleshMaterial, Tendon);
            Transform torso = Joint("Torso", pelvis, new Vector3(0f, 0.12f, 0f));
            Segment(torso, Vector3.zero, new Vector3(0f, 0.63f, 0.045f), 0.151f, fleshMaterial, Skin);
            Transform chest = Joint("Chest", torso, new Vector3(0f, 0.56f, 0.025f));
            Oval(chest, Vector3.zero, new Vector3(0.307f, 0.34f, 0.196f), fleshMaterial, Tendon,
                new Vector3(9f, 0f, 0f));
            Plate(chest, new Vector3(0f, -0.024f, 0.166f), new Vector3(0.102f, 0.29f, 0.06f), boneMaterial, Ivory);
            Transform neck = Joint("Neck", chest, new Vector3(0f, 0.23f, 0.02f));
            Segment(neck, Vector3.zero, new Vector3(0f, 0.275f, 0.125f), 0.114f, fleshMaterial, Skin);
            Transform head = Joint("Head", neck, new Vector3(0f, 0.27f, 0.126f));
            Oval(head, new(0, 0.044f, -0.036f), new(0.152f, 0.24f, 0.167f), fleshMaterial, Tendon);
            Oval(head, new(0, 0.01f, 0.103f), new(0.124f, 0.235f, 0.104f), fleshMaterial, Shadow);
            Oval(head, new(0, 0.097f, 0.176f), new(0.076f, 0.099f, 0.047f), fleshMaterial, Mouth);
            Oval(head, new(0, 0.097f, 0.204f), new(0.043f, 0.068f, 0.026f), glowMaterial, Gaze);
            Oval(head, new(0, 0.097f, 0.228f), new(0.015f, 0.055f, 0.009f), fleshMaterial, Shadow);
            Oval(chest, new(0.03f, -0.04f, 0.17f), new(0.111f, 0.152f, 0.053f), fleshMaterial, Mouth);
            Transform upperJaw = Joint("UpperJaw", head, new(0, 0.012f, -0.021f));
            Transform lowerJaw = Joint("LowerJaw", head, new(0, -0.186f, -0.042f));
            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "L" : "R";
                Plate(head, new(side * 0.096f, 0.043f, 0.13f),
                    new(0.072f, 0.245f, 0.072f), boneMaterial, Ivory, new(-8, side * 24, -side * 8));
                Spur(head, new(side * 0.095f, 0.17f, 0.067f),
                    new(side * 0.174f, 0.385f, -0.126f), new(side * 0.073f, side < 0 ? 0.408f : 0.514f, -0.205f), 0.055f, Skin);
                Spur(lowerJaw, new(side * 0.021f, -0.016f, 0.192f),
                    new(side * 0.128f, 0.032f, 0.17f), new(side * 0.116f, 0.24f, 0.033f), 0.034f, Ivory);
                for (int j = 0; j < 4; j++)
                {
                    float x = side * (0.105f + j * 0.012f);
                    Spur(head, new(x, 0.087f, 0.009f - 0.047f * j),
                        new(x * 1.85f, -0.19f, -0.158f), new(x * 1.6f, -0.51f - 0.092f * j, -0.19f - j * 0.076f),
                        0.028f, j == 2 ? Mouth : Tendon);
                }

                Spur(chest, new(side * 0.15f, 0.085f, -0.04f),
                    new(side * 0.46f, 0.43f, -0.22f), new(side * 0.25f, 0.59f, -0.292f), 0.092f, Ivory);
                for (int i = 0; i < 3; i++)
                {
                    float x = side * (0.013f + 0.024f * i);
                    float z = 0.231f - 0.008f * i;
                    Segment(upperJaw, new Vector3(x, -0.009f, z),
                        new Vector3(x * 0.94f, -0.064f - 0.024f * i, z + 0.009f), 0.014f, boneMaterial, Ivory, true);
                    Segment(lowerJaw, new Vector3(x, -0.011f, z - 0.022f),
                        new Vector3(x * 0.95f, 0.062f + i * 0.014f, z - 0.016f), 0.012f, boneMaterial, Ivory, true);
                    float y = 0.115f - 0.115f * i;
                    Spur(chest, new(side * 0.21f, y + 0.09f, -0.09f),
                        new(side * (0.43f - i * 0.04f), y, 0.22f), new(side * 0.033f, y - 0.06f, 0.22f),
                        0.046f, Ivory);
                    Spur(torso, new(side * 0.08f, 0.37f - i * 0.086f, -0.035f),
                        new(side * (0.28f - i * 0.033f), 0.33f - i * 0.08f, 0.09f),
                        new(side * 0.105f, 0.23f - i * 0.078f, 0.16f), 0.031f, Skin);
                }

                BuildArm(chest, side, suffix);
                BuildLeg(pelvis, side, suffix);
            }
        }

        private void BuildArm(Transform chest, int side, string suffix)
        {
            Transform arm = Joint("Arm" + suffix, chest, new Vector3(side * 0.294f, 0.145f, -0.012f));
            Oval(arm, Vector3.zero, new Vector3(0.111f, 0.125f, 0.12f), fleshMaterial, Skin);
            Vector3 bend = new(side * 0.192f, -0.677f, -0.159f);
            Segment(arm, Vector3.zero, bend, 0.095f, fleshMaterial, Skin);
            Oval(arm, bend * 0.4f + new Vector3(0, 0, 0.039f),
                new(0.072f, 0.198f, 0.069f), fleshMaterial, Tendon, new(13, 0, side * 16));
            Transform elbow = Joint("Elbow" + suffix, arm, bend);
            Oval(elbow, Vector3.zero, new Vector3(0.086f, 0.092f, 0.085f), boneMaterial, Ivory);
            Vector3 wrist = new(side * 0.057f, -0.68f, 0.355f);
            Segment(elbow, Vector3.zero, wrist, 0.074f, fleshMaterial, Tendon);
            Spur(elbow, new(side * 0.03f, -0.028f, 0.019f),
                new(side * 0.21f, -0.26f, 0.138f), wrist, 0.062f, Ivory);
            Spur(elbow, new(side * 0.05f, -0.086f, 0.05f),
                new(side * 0.187f, -0.045f, -0.08f), new(side * 0.19f, 0.17f, -0.18f), 0.059f, Ivory);
            Transform hand = Joint("Hand" + suffix, elbow, wrist);
            Oval(hand, new Vector3(0f, -0.052f, 0.025f), new Vector3(0.082f, 0.115f, 0.069f), fleshMaterial, Skin);
            for (int i = -1; i <= 1; i++)
            {
                Vector3 start = new(i * 0.048f, -0.116f, 0.05f);
                Vector3 end = new(i * 0.069f, -0.378f + Mathf.Abs(i) * 0.067f, 0.137f);
                Spur(hand, start, end + new Vector3(0, -0.04f, -0.08f),
                    end + new Vector3(-side * 0.038f, -0.02f, 0.1f), 0.029f, Ivory);
            }
        }

        private void BuildLeg(Transform pelvis, int side, string suffix)
        {
            Transform leg = Joint("Leg" + suffix, pelvis, new Vector3(side * 0.139f, -0.035f, 0f));
            Vector3 bend = new(side * 0.079f, -0.53f, 0.152f);
            Segment(leg, Vector3.zero, bend, 0.131f, fleshMaterial, Skin);
            Spur(pelvis, new(side * 0.109f, -0.023f, 0.08f),
                new(side * 0.308f, 0.049f, 0.124f), new(side * 0.271f, 0.254f, -0.082f), 0.088f, Ivory);
            Oval(leg, bend * 0.42f + new Vector3(side * 0.04f, 0, 0.047f),
                new(0.093f, 0.218f, 0.087f), fleshMaterial, Tendon, new(-16, 0, side * 9));
            Transform knee = Joint("Knee" + suffix, leg, bend);
            Oval(knee, Vector3.zero, new Vector3(0.101f, 0.106f, 0.096f), boneMaterial, Ivory);
            Vector3 ankle = new(side * -0.025f, -0.51f, -0.115f);
            Segment(knee, Vector3.zero, ankle, 0.093f, fleshMaterial, Tendon);
            Spur(knee, new(0, -0.035f, 0.05f),
                new(side * 0.023f, -0.226f, 0.056f), ankle + Vector3.forward * 0.051f, 0.053f, Ivory);
            Transform foot = Joint("Foot" + suffix, knee, ankle);
            Oval(foot, new Vector3(0f, -0.017f, 0.062f), new Vector3(0.103f, 0.068f, 0.175f), fleshMaterial, Shadow);
            for (int i = -1; i <= 1; i++)
                Spur(foot, new(i * 0.052f, -0.02f, 0.143f),
                    new(i * 0.085f, 0.032f, 0.25f), new(i * 0.092f, -0.076f, 0.33f - Mathf.Abs(i) * 0.045f), 0.039f, Ivory);
        }
    }
}
