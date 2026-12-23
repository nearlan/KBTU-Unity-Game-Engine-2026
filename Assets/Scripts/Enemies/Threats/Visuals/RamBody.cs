using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DefaultExecutionOrder(-200)]
    public sealed class RamBody : MonsterBody
    {
        private static readonly Color Hide = new(0.144f, 0.09f, 0.081f);
        private static readonly Color Muscle = new(0.46f, 0.215f, 0.145f);
        private static readonly Color Dark = new(0.105f, 0.062f, 0.055f);
        private static readonly Color Ivory = new(0.557f, 0.497f, 0.413f);
        private static readonly Color Horn = new(0.272f, 0.215f, 0.196f);
        private static readonly Color Ember = new(1f, 0.235f, 0.035f);

        public override Bounds BodyBounds => new(new Vector3(0f, 0.9f, 0.04f), new Vector3(1.8f, 1.8f, 2.04f));

        internal override void BuildRagdoll(MonsterRagdoll rig)
        {
            Rigidbody torso = rig.Bone("Torso", null, 44, new(0, 0, -0.36f), new(0, 0.08f, 0.29f), 0.57f);
            rig.Bone("Head", torso, 19, new(-0.28f, 0, 0.18f), new(0.28f, 0, 0.18f), 0.41f, 28, 16);
            foreach (string id in new[] { "Front", "Rear" })
            {
                foreach (string side in new[] { "L", "R" })
                {
                    Rigidbody thigh = rig.Limb(id + "Leg" + side, id + "Knee" + side, torso, 9, 0.19f, 58);
                    rig.Limb(id + "Knee" + side, id + "Foot" + side, thigh, 5, 0.14f, 72);
                }
            }
        }

        protected override void Build()
        {
            Transform torso = Joint("Torso", VisualRoot, new Vector3(0f, 1.02f, -0.08f));
            Oval(torso, Vector3.zero, new Vector3(0.69f, 0.59f, 0.86f), fleshMaterial, Hide);
            Oval(torso, new Vector3(0f, 0.19f, 0.24f), new Vector3(0.73f, 0.55f, 0.57f), fleshMaterial, Muscle);
            Oval(torso, new Vector3(0f, -0.06f, -0.43f), new Vector3(0.62f, 0.47f, 0.45f), fleshMaterial, Hide);
            Transform head = Joint("Head", torso, new Vector3(0f, 0.04f, 0.56f));
            Oval(head, Vector3.zero, new Vector3(0.54f, 0.48f, 0.38f), fleshMaterial, Dark);
            Transform shield = Joint("Shield", head, new Vector3(0f, 0.015f, 0.19f));
            Plate(shield, Vector3.zero, new Vector3(0.668f, 0.607f, 0.225f), boneMaterial, Ivory);
            Plate(shield, new Vector3(0f, 0.015f, 0.14f), new Vector3(0.174f, 0.685f, 0.177f), boneMaterial, Horn);
            Oval(shield, new(0, -0.348f, 0.168f), new(0.284f, 0.263f, 0.155f), fleshMaterial, Dark);
            Plate(shield, new(0, -0.224f, 0.265f), new(0.184f, 0.251f, 0.116f), boneMaterial, Horn);

            for (int i = 0; i < 3; i++)
            {
                float size = 1f - i * 0.13f;
                Plate(torso, new Vector3(0f, 0.585f - 0.086f * i, 0.12f - 0.29f * i),
                    new Vector3(0.38f * size, 0.24f, 0.125f), boneMaterial, Horn, new Vector3(-77f, 0f, 0f));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "L" : "R";
                Oval(torso, new Vector3(side * 0.54f, -0.015f, 0.25f),
                    new Vector3(0.34f, 0.46f, 0.39f), fleshMaterial, Hide);
                Plate(shield, new Vector3(side * 0.47f, -0.04f, 0.07f),
                    new Vector3(0.34f, 0.46f, 0.16f), boneMaterial, Horn, new Vector3(0f, side * 24f, side * -9f));
                Oval(shield, new Vector3(side * 0.32f, 0.115f, 0.204f),
                    new Vector3(0.147f, 0.091f, 0.059f), fleshMaterial, Dark, new Vector3(0f, 0f, side * 16f));
                Oval(shield, new Vector3(side * 0.32f, 0.11f, 0.248f),
                    new Vector3(0.063f, 0.014f, 0.019f), glowMaterial, Ember, new Vector3(0f, 0f, side * 16f));
                Spur(shield, new(side * 0.43f, 0.25f, -0.04f),
                    new(side * 1.17f, 0.48f, -0.32f), new(side * 0.872f, side < 0 ? 0.675f : 0.89f, 0.61f), 0.195f, Ivory, true);
                Spur(shield, new(side * 0.22f, -0.36f, 0.1f),
                    new(side * 0.41f, -0.44f, 0.37f), new(side * 0.33f, -0.14f, 0.41f), 0.084f, Ivory);
                Oval(shield, new(side * 0.049f, -0.289f, 0.356f),
                    new(0.031f, 0.098f, 0.026f), fleshMaterial, Dark, new(-18, 0, -side * 9));
                Spur(shield, new(side * 0.176f, 0.214f, 0.192f),
                    new(side * 0.392f, 0.114f, 0.323f), new(side * 0.672f, 0.38f, 0.215f), 0.067f, Horn);
                for (int i = 0; i < 5; i++)
                {
                    float x = side * (0.073f + i * 0.038f);
                    float height = -0.323f + 0.035f * i;
                    Spur(shield, new(x, height, 0.308f - 0.017f * i),
                        new(x, height - 0.155f, 0.419f), new(x * 0.81f, height - 0.262f + 0.043f * (i % 2), 0.31f),
                        0.031f, Ivory);
                    Spur(torso, new(side * 0.29f, 0.50f, 0.33f - 0.16f * i),
                        new(side * 0.34f, 0.985f - i * 0.066f, 0.178f - 0.166f * i),
                        new(side * 0.48f, 1.015f - 0.111f * i, -0.209f - 0.172f * i), 0.104f, i % 2 == 0 ? Dark : Hide);
                }

                for (int i = 0; i < 3; i++)
                {
                    Plate(torso, new(side * (0.635f - 0.054f * i), 0.22f, 0.23f - i * 0.28f),
                        new(0.285f, 0.37f - 0.035f * i, 0.12f), boneMaterial, Color.Lerp(Ivory, Horn, i * 0.45f),
                        new(-22, side * 77, side * 16));
                }

                Spur(torso, new(side * 0.48f, 0.46f, 0.18f),
                    new(side * 0.61f, 0.77f, 0.11f), new(side * 0.75f, 0.84f, -0.24f), 0.124f, Horn);
                BuildLeg(torso, side, suffix, true);
                BuildLeg(torso, side, suffix, false);
            }
        }

        private void BuildLeg(Transform torso, int side, string suffix, bool front)
        {
            string prefix = front ? "Front" : "Rear";
            Transform leg = Joint(prefix + "Leg" + suffix, torso,
                new Vector3(side * (front ? 0.49f : 0.44f), -0.12f, front ? 0.405f : -0.45f));
            Vector3 bend = new(side * 0.045f, -0.41f, front ? -0.08f : 0.095f);
            Segment(leg, Vector3.zero, bend, front ? 0.245f : 0.22f, fleshMaterial, Muscle);
            Transform knee = Joint(prefix + "Knee" + suffix, leg, bend);
            Oval(knee, Vector3.zero, new Vector3(0.172f, 0.16f, 0.175f), fleshMaterial, Hide);
            Vector3 ankle = new(0f, -0.355f, front ? 0.12f : -0.105f);
            Segment(knee, Vector3.zero, ankle, 0.151f, boneMaterial, Horn);
            Transform foot = Joint(prefix + "Foot" + suffix, knee, ankle);
            Oval(foot, new Vector3(0f, -0.025f, 0.055f),
                new Vector3(0.18f, 0.11f, 0.225f), fleshMaterial, Dark);
            for (int toe = -1; toe <= 1; toe += 2)
                Oval(foot, new(toe * 0.079f, -0.052f, 0.167f),
                    new(0.074f, 0.077f, 0.154f), boneMaterial, Horn, new(9, toe * 7, 0));
        }
    }
}
