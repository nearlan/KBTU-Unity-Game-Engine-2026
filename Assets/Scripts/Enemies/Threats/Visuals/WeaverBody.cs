using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DefaultExecutionOrder(-200)]
    public sealed class WeaverBody : MonsterBody
    {
        private static readonly Color Shell = new(.068f, .063f, .076f);
        private static readonly Color UnderShell = new(.22f, .083f, .071f);
        private static readonly Color Chitin = new(.19f, .165f, .168f);
        private static readonly Color Tip = new(.472f, .399f, .324f);
        private static readonly Color Silk = new(.31f, .47f, .429f);
        private static readonly Color Eye = new(.755f, .134f, .065f);

        public override Bounds BodyBounds => new(new Vector3(0f, .51f, -.095f), new Vector3(.96f, .92f, 1.55f));

        internal override void BuildRagdoll(MonsterRagdoll rig)
        {
            var torso = rig.Bone("Torso", null, 6, new(0, 0, -.14f), new(0, 0, .14f), .26f);
            rig.Bone("Abdomen", torso, 8, new(0, 0, -.1f), new(0, 0, .1f), .36f, 32);
            rig.Bone("Head", torso, 2, new(-.06f, 0, 0), new(.06f, 0, 0), .17f, 35);
            foreach (var side in new[] { "L", "R" })
            for (int i = 0; i < 4; i++)
            {
                string id = side + i;
                var thigh = rig.Limb("Leg" + id, "Knee" + id, torso, .85f, .068f, 64);
                rig.Limb("Knee" + id, "Foot" + id, thigh, .45f, .048f, 82);
            }
        }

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
            for (int i = 0; i < 4; i++)
            {
                float width = i == 0 || i == 3 ? .31f : .396f;
                Plate("ShellBand" + i, abdomen, new(0, width - .09f, .277f - .19f * i),
                    new(width, .204f, .079f), boneMaterial, Color.Lerp(Chitin, Shell, i * .25f),
                    new(-73 - i * 12, 0, 0));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "L" : "R";
                Spur("Palp" + suffix, head, new(side * .183f, -.045f, .088f),
                    new(side * .37f, -.197f, .23f), new(side * .17f, -.169f, .339f), .05f, Tip);
                Plate("EyeRidge" + suffix, head, new(side * .107f, .114f, .108f),
                    new(.131f, .076f, .056f), boneMaterial, Chitin, new(-28, side * 24, side * -12));
                Oval("PrimaryEye" + suffix, head, new Vector3(side * .091f, .051f, .177f),
                    new Vector3(.024f, .019f, .024f), glowMaterial, Eye);
                Oval("SecondaryEye" + suffix, head, new Vector3(side * .171f, .065f, .124f),
                    new Vector3(.016f, .014f, .014f), glowMaterial, Eye);
                for (int j = 0; j < 3; j++)
                {
                    float x = side * (.032f + .035f * j);
                    Oval("Ocellus" + suffix + j, head, new(x, .007f - j * .013f, .209f - .007f * j),
                        new(.012f, .013f, .012f), glowMaterial, Eye);
                    Spur("MouthHook" + suffix + j, head, new(x, -.058f, .17f),
                        new(x * 1.72f, -.127f, .304f), new(x * .53f, -.162f - j * .039f, .291f - j * .033f), .022f, Tip);
                }
                Transform fang = Joint("Fang" + suffix, head, new Vector3(side * .123f, -.048f, .122f));
                Segment("Mandible" + suffix, fang, Vector3.zero, new Vector3(side * .049f, -.095f, .127f),
                    .062f, boneMaterial, Chitin);
                Segment("FangTip" + suffix, fang, new Vector3(side * .049f, -.095f, .127f),
                    new Vector3(side * -.038f, -.198f, .168f), .035f, boneMaterial, Tip, true);
                for (int i = 0; i < 3; i++)
                {
                    float z = .21f - i * .21f;
                    float x = i == 1 ? .404f : .352f;
                    Plate("GlandSocket" + suffix + i, abdomen, new(side * (x - .021f), .122f, z),
                        new(.123f, .185f, .057f), boneMaterial, Shell, new(-18, side * 90, 0));
                    Oval("LuminousPore" + suffix + i, abdomen, new Vector3(side * x, .148f, z),
                        new Vector3(.028f, .076f, .045f), glowMaterial, Silk,
                        new Vector3(0f, 0f, side * -28f));
                }
                Spur("Spinneret" + suffix, abdomen, new(side * .098f, -.072f, -.389f),
                    new(side * .21f, -.16f, -.59f), new(side * .081f, -.094f, -.682f), .078f, Chitin, true);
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
            Vector3 bend = new(side * reach, .383f - .053f * index, spread * .188f);
            Segment("Femur" + id, leg, Vector3.zero, bend, .082f, boneMaterial, Chitin);
            Transform knee = Joint("Knee" + id, leg, bend);
            Oval("KneeCap" + id, knee, Vector3.zero, new Vector3(.074f, .073f, .073f), fleshMaterial, UnderShell);
            Spur("Barb" + id, knee, new(0, -.035f, 0),
                new(side * .072f, .138f, spread * .032f), new(side * .045f, .174f, -.105f), .059f, Tip);
            Oval("JointRing" + id, leg, bend * .77f, new(.08f, .042f, .075f),
                boneMaterial, Shell, new(0, -spread * 15, side * -64));
            Vector3 ankle = new(side * .189f, -.224f - bend.y, spread * .159f);
            Segment("Tibia" + id, knee, Vector3.zero, ankle, .058f, fleshMaterial, Shell);
            for (int i = 1; i <= 3; i++)
            {
                Vector3 root = ankle * (.185f * i);
                Segment("Serration" + id + i, knee, root, root + new Vector3(-side * .132f, .108f, .048f),
                    .026f, boneMaterial, Chitin, true);
            }
            Transform foot = Joint("Foot" + id, knee, ankle);
            float ground = -(.435f - .026f + bend.y + ankle.y);
            Segment("Tarsus" + id, foot, Vector3.zero, new Vector3(side * -.052f, ground + .003f, spread * .027f),
                .034f, boneMaterial, Tip, true);
        }
    }
}
