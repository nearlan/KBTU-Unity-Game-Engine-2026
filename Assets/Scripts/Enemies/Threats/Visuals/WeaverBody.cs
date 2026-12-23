using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DefaultExecutionOrder(-200)]
    public sealed class WeaverBody : MonsterBody
    {
        private static readonly Color Shell = new(0.068f, 0.063f, 0.076f);
        private static readonly Color UnderShell = new(0.22f, 0.083f, 0.071f);
        private static readonly Color Chitin = new(0.19f, 0.165f, 0.168f);
        private static readonly Color Tip = new(0.472f, 0.399f, 0.324f);
        private static readonly Color Silk = new(0.31f, 0.47f, 0.429f);
        private static readonly Color Eye = new(0.755f, 0.134f, 0.065f);

        public override Bounds BodyBounds => new(new Vector3(0f, 0.51f, -0.095f), new Vector3(0.96f, 0.92f, 1.55f));

        internal override void BuildRagdoll(MonsterRagdoll rig)
        {
            Rigidbody torso = rig.Bone("Torso", null, 6, new(0, 0, -0.14f), new(0, 0, 0.14f), 0.26f);
            rig.Bone("Abdomen", torso, 8, new(0, 0, -0.1f), new(0, 0, 0.1f), 0.36f, 32);
            rig.Bone("Head", torso, 2, new(-0.06f, 0, 0), new(0.06f, 0, 0), 0.17f, 35);
            foreach (string side in new[] { "L", "R" })
            {
                for (int i = 0; i < 4; i++)
                {
                    string id = side + i;
                    Rigidbody thigh = rig.Limb("Leg" + id, "Knee" + id, torso, 0.85f, 0.068f, 64);
                    rig.Limb("Knee" + id, "Foot" + id, thigh, 0.45f, 0.048f, 82);
                }
            }
        }

        protected override void Build()
        {
            Transform torso = Joint("Torso", VisualRoot, new Vector3(0f, 0.435f, 0.09f));
            Oval(torso, Vector3.zero, new Vector3(0.38f, 0.267f, 0.41f), fleshMaterial, Shell);
            Plate(torso, new Vector3(0f, 0.192f, 0.037f),
                new Vector3(0.32f, 0.35f, 0.112f), boneMaterial, Chitin, new Vector3(-78f, 0f, 0f));
            Transform abdomen = Joint("Abdomen", torso, new Vector3(0f, 0.145f, -0.494f));
            Oval(abdomen, Vector3.zero, new Vector3(0.45f, 0.385f, 0.49f), fleshMaterial, UnderShell);
            Oval(abdomen, new Vector3(0f, -0.109f, -0.023f),
                new Vector3(0.426f, 0.275f, 0.464f), fleshMaterial, Shell);
            Oval(abdomen, new Vector3(0f, 0.325f, -0.028f),
                new Vector3(0.117f, 0.072f, 0.252f), glowMaterial, Silk);
            Transform head = Joint("Head", torso, new Vector3(0f, -0.01f, 0.323f));
            Oval(head, Vector3.zero, new Vector3(0.245f, 0.181f, 0.21f), fleshMaterial, Shell);
            for (int i = 0; i < 4; i++)
            {
                float width = i == 0 || i == 3 ? 0.31f : 0.396f;
                Plate(abdomen, new(0, width - 0.09f, 0.277f - 0.19f * i),
                    new(width, 0.204f, 0.079f), boneMaterial, Color.Lerp(Chitin, Shell, i * 0.25f),
                    new(-73 - i * 12, 0, 0));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "L" : "R";
                Spur(head, new(side * 0.183f, -0.045f, 0.088f),
                    new(side * 0.37f, -0.197f, 0.23f), new(side * 0.17f, -0.169f, 0.339f), 0.05f, Tip);
                Plate(head, new(side * 0.107f, 0.114f, 0.108f),
                    new(0.131f, 0.076f, 0.056f), boneMaterial, Chitin, new(-28, side * 24, side * -12));
                Oval(head, new Vector3(side * 0.091f, 0.051f, 0.177f),
                    new Vector3(0.024f, 0.019f, 0.024f), glowMaterial, Eye);
                Oval(head, new Vector3(side * 0.171f, 0.065f, 0.124f),
                    new Vector3(0.016f, 0.014f, 0.014f), glowMaterial, Eye);
                for (int j = 0; j < 3; j++)
                {
                    float x = side * (0.032f + 0.035f * j);
                    Oval(head, new(x, 0.007f - j * 0.013f, 0.209f - 0.007f * j),
                        new(0.012f, 0.013f, 0.012f), glowMaterial, Eye);
                    Spur(head, new(x, -0.058f, 0.17f),
                        new(x * 1.72f, -0.127f, 0.304f), new(x * 0.53f, -0.162f - j * 0.039f, 0.291f - j * 0.033f), 0.022f, Tip);
                }

                Transform fang = Joint("Fang" + suffix, head, new Vector3(side * 0.123f, -0.048f, 0.122f));
                Segment(fang, Vector3.zero, new Vector3(side * 0.049f, -0.095f, 0.127f),
                    0.062f, boneMaterial, Chitin);
                Segment(fang, new Vector3(side * 0.049f, -0.095f, 0.127f),
                    new Vector3(side * -0.038f, -0.198f, 0.168f), 0.035f, boneMaterial, Tip, true);
                for (int i = 0; i < 3; i++)
                {
                    float z = 0.21f - i * 0.21f;
                    float x = i == 1 ? 0.404f : 0.352f;
                    Plate(abdomen, new(side * (x - 0.021f), 0.122f, z),
                        new(0.123f, 0.185f, 0.057f), boneMaterial, Shell, new(-18, side * 90, 0));
                    Oval(abdomen, new Vector3(side * x, 0.148f, z),
                        new Vector3(0.028f, 0.076f, 0.045f), glowMaterial, Silk,
                        new Vector3(0f, 0f, side * -28f));
                }

                Spur(abdomen, new(side * 0.098f, -0.072f, -0.389f),
                    new(side * 0.21f, -0.16f, -0.59f), new(side * 0.081f, -0.094f, -0.682f), 0.078f, Chitin, true);
                for (int i = 0; i < 4; i++)
                    BuildLeg(torso, side, suffix, i);
            }
        }

        private void BuildLeg(Transform torso, int side, string suffix, int index)
        {
            string id = suffix + index;
            float spread = 1.5f - index;
            float rootZ = 0.21f - index * 0.147f;
            float reach = 0.54f - Mathf.Abs(spread) * 0.055f;
            Transform leg = Joint("Leg" + id, torso, new Vector3(side * 0.234f, -0.026f, rootZ));
            Vector3 bend = new(side * reach, 0.383f - 0.053f * index, spread * 0.188f);
            Segment(leg, Vector3.zero, bend, 0.082f, boneMaterial, Chitin);
            Transform knee = Joint("Knee" + id, leg, bend);
            Oval(knee, Vector3.zero, new Vector3(0.074f, 0.073f, 0.073f), fleshMaterial, UnderShell);
            Spur(knee, new(0, -0.035f, 0),
                new(side * 0.072f, 0.138f, spread * 0.032f), new(side * 0.045f, 0.174f, -0.105f), 0.059f, Tip);
            Oval(leg, bend * 0.77f, new(0.08f, 0.042f, 0.075f),
                boneMaterial, Shell, new(0, -spread * 15, side * -64));
            Vector3 ankle = new(side * 0.189f, -0.224f - bend.y, spread * 0.159f);
            Segment(knee, Vector3.zero, ankle, 0.058f, fleshMaterial, Shell);
            for (int i = 1; i <= 3; i++)
            {
                Vector3 root = ankle * (0.185f * i);
                Segment(knee, root, root + new Vector3(-side * 0.132f, 0.108f, 0.048f),
                    0.026f, boneMaterial, Chitin, true);
            }

            Transform foot = Joint("Foot" + id, knee, ankle);
            float ground = -(0.435f - 0.026f + bend.y + ankle.y);
            Segment(foot, Vector3.zero, new Vector3(side * -0.052f, ground + 0.003f, spread * 0.027f),
                0.034f, boneMaterial, Tip, true);
        }
    }
}
