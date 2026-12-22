using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DefaultExecutionOrder(-200)]
    public sealed class WeaverBody : MonsterBody
    {
        private static readonly Color Shell = new(.145f, .105f, .205f);
        private static readonly Color UnderShell = new(.275f, .168f, .305f);
        private static readonly Color Chitin = new(.36f, .31f, .405f);
        private static readonly Color Tip = new(.705f, .59f, .505f);
        private static readonly Color Silk = new(.19f, .93f, .73f);
        private static readonly Color Eye = new(.62f, 1f, .41f);

        public override Bounds BodyBounds => new(new Vector3(0f, .51f, -.095f), new Vector3(.96f, .92f, 1.55f));

        protected override void Build()
        {
            Transform torso = Joint("Torso", VisualRoot, new Vector3(0f, .435f, .09f));
            Oval("Thorax", torso, Vector3.zero, new Vector3(.38f, .267f, .41f), fleshMaterial, Shell);
            Plate("Carapace", torso, new Vector3(0f, .192f, .037f),
                new Vector3(.32f, .35f, .112f), boneMaterial, Chitin, new Vector3(-78f, 0f, 0f));
            Transform abdomen = Joint("Abdomen", torso, new Vector3(0f, .145f, -.494f));
            Oval("SilkSac", abdomen, Vector3.zero, new Vector3(.45f, .385f, .49f), fleshMaterial, UnderShell);
            Oval("Belly", abdomen, new Vector3(0f, -.109f, -.023f),
                new Vector3(.426f, .275f, .464f), fleshMaterial, Shell);
            Oval("DorsalGland", abdomen, new Vector3(0f, .325f, -.028f),
                new Vector3(.117f, .072f, .252f), glowMaterial, Silk);
            Transform head = Joint("Head", torso, new Vector3(0f, -.01f, .323f));
            Oval("Mask", head, Vector3.zero, new Vector3(.245f, .181f, .21f), fleshMaterial, Shell);

            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "L" : "R";
                Oval("PrimaryEye" + suffix, head, new Vector3(side * .091f, .051f, .177f),
                    new Vector3(.055f, .055f, .044f), glowMaterial, Eye);
                Oval("SecondaryEye" + suffix, head, new Vector3(side * .171f, .065f, .124f),
                    new Vector3(.029f, .031f, .029f), glowMaterial, Eye);
                Transform fang = Joint("Fang" + suffix, head, new Vector3(side * .123f, -.048f, .122f));
                Segment("Mandible" + suffix, fang, Vector3.zero, new Vector3(side * .049f, -.095f, .127f),
                    .062f, boneMaterial, Chitin);
                Segment("FangTip" + suffix, fang, new Vector3(side * .049f, -.095f, .127f),
                    new Vector3(side * -.038f, -.198f, .168f), .035f, boneMaterial, Tip, true);
                for (int i = 0; i < 3; i++)
                {
                    float z = .21f - i * .21f;
                    float x = i == 1 ? .404f : .352f;
                    Oval("LuminousPore" + suffix + i, abdomen, new Vector3(side * x, .148f, z),
                        new Vector3(.049f, .083f, .069f), glowMaterial, Silk,
                        new Vector3(0f, 0f, side * -28f));
                }
                Segment("Spinneret" + suffix, abdomen, new Vector3(side * .098f, -.072f, -.389f),
                    new Vector3(side * .156f, -.16f, -.563f), .067f, boneMaterial, Chitin, true);
                for (int i = 0; i < 4; i++) BuildLeg(torso, side, suffix, i);
            }
        }

        private void BuildLeg(Transform torso, int side, string suffix, int index)
        {
            string id = suffix + index;
            float spread = 1.5f - index;
            float rootZ = .21f - index * .147f;
            float reach = .54f - Mathf.Abs(spread) * .055f;
            Transform leg = Joint("Leg" + id, torso, new Vector3(side * .234f, -.026f, rootZ));
            Vector3 bend = new(side * reach, .265f - .028f * Mathf.Abs(spread), spread * .188f);
            Segment("Femur" + id, leg, Vector3.zero, bend, .082f, boneMaterial, Chitin);
            Transform knee = Joint("Knee" + id, leg, bend);
            Oval("KneeCap" + id, knee, Vector3.zero, new Vector3(.074f, .073f, .073f), fleshMaterial, UnderShell);
            Vector3 ankle = new(side * .189f, -.475f, spread * .117f);
            Segment("Tibia" + id, knee, Vector3.zero, ankle, .058f, fleshMaterial, Shell);
            Transform foot = Joint("Foot" + id, knee, ankle);
            float ground = -(.435f - .026f + bend.y + ankle.y);
            Segment("Tarsus" + id, foot, Vector3.zero, new Vector3(side * -.052f, ground + .003f, spread * .027f),
                .034f, boneMaterial, Tip, true);
        }
    }
}
