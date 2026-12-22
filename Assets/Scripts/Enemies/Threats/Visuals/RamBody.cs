using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DefaultExecutionOrder(-200)]
    public sealed class RamBody : MonsterBody
    {
        private static readonly Color Hide = new(.144f, .09f, .081f);
        private static readonly Color Muscle = new(.46f, .215f, .145f);
        private static readonly Color Dark = new(.105f, .062f, .055f);
        private static readonly Color Ivory = new(.557f, .497f, .413f);
        private static readonly Color Horn = new(.272f, .215f, .196f);
        private static readonly Color Ember = new(1f, .235f, .035f);

        public override Bounds BodyBounds => new(new Vector3(0f, .9f, .04f), new Vector3(1.8f, 1.8f, 2.04f));

        internal override void BuildRagdoll(MonsterRagdoll rig)
        {
            var torso = rig.Bone("Torso", null, 44, new(0, 0, -.36f), new(0, .08f, .29f), .57f);
            rig.Bone("Head", torso, 19, new(-.28f, 0, .18f), new(.28f, 0, .18f), .41f, 28, 16);
            foreach (var id in new[] { "Front", "Rear" })
            foreach (var side in new[] { "L", "R" })
            {
                var thigh = rig.Limb(id + "Leg" + side, id + "Knee" + side, torso, 9, .19f, 58);
                rig.Limb(id + "Knee" + side, id + "Foot" + side, thigh, 5, .14f, 72);
            }
        }

        protected override void Build()
        {
            Transform torso = Joint("Torso", VisualRoot, new Vector3(0f, 1.02f, -.08f));
            Oval("Barrel", torso, Vector3.zero, new Vector3(.69f, .59f, .86f), fleshMaterial, Hide);
            Oval("Withers", torso, new Vector3(0f, .19f, .24f), new Vector3(.73f, .55f, .57f), fleshMaterial, Muscle);
            Oval("Haunches", torso, new Vector3(0f, -.06f, -.43f), new Vector3(.62f, .47f, .45f), fleshMaterial, Hide);
            Transform head = Joint("Head", torso, new Vector3(0f, .04f, .56f));
            Oval("Skull", head, Vector3.zero, new Vector3(.54f, .48f, .38f), fleshMaterial, Dark);
            Transform shield = Joint("Shield", head, new Vector3(0f, .015f, .19f));
            Plate("FrontalBuckler", shield, Vector3.zero, new Vector3(.668f, .607f, .225f), boneMaterial, Ivory);
            Plate("CentralKeel", shield, new Vector3(0f, .015f, .14f), new Vector3(.174f, .685f, .177f), boneMaterial, Horn);
            Oval("SplitJaw", shield, new(0, -.348f, .168f), new(.284f, .263f, .155f), fleshMaterial, Dark);
            Plate("Snout", shield, new(0, -.224f, .265f), new(.184f, .251f, .116f), boneMaterial, Horn);

            for (int i = 0; i < 3; i++)
            {
                float size = 1f - i * .13f;
                Plate("Dorsal" + i, torso, new Vector3(0f, .585f - .086f * i, .12f - .29f * i),
                    new Vector3(.38f * size, .24f, .125f), boneMaterial, Horn, new Vector3(-77f, 0f, 0f));
            }

            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "L" : "R";
                Oval("Shoulder" + suffix, torso, new Vector3(side * .54f, -.015f, .25f),
                    new Vector3(.34f, .46f, .39f), fleshMaterial, Hide);
                Plate("Cheek" + suffix, shield, new Vector3(side * .47f, -.04f, .07f),
                    new Vector3(.34f, .46f, .16f), boneMaterial, Horn, new Vector3(0f, side * 24f, side * -9f));
                Oval("Socket" + suffix, shield, new Vector3(side * .32f, .115f, .204f),
                    new Vector3(.147f, .091f, .059f), fleshMaterial, Dark, new Vector3(0f, 0f, side * 16f));
                Oval("Eye" + suffix, shield, new Vector3(side * .32f, .11f, .248f),
                    new Vector3(.063f, .014f, .019f), glowMaterial, Ember, new Vector3(0f, 0f, side * 16f));
                Spur("Horn" + suffix, shield, new(side * .43f, .25f, -.04f),
                    new(side * 1.17f, .48f, -.32f), new(side * .872f, side < 0 ? .675f : .89f, .61f), .195f, Ivory, true);
                Spur("Tusk" + suffix, shield, new(side * .22f, -.36f, .1f),
                    new(side * .41f, -.44f, .37f), new(side * .33f, -.14f, .41f), .084f, Ivory);
                Oval("NoseCavity" + suffix, shield, new(side * .049f, -.289f, .356f),
                    new(.031f, .098f, .026f), fleshMaterial, Dark, new(-18, 0, -side * 9));
                Spur("Brow" + suffix, shield, new(side * .176f, .214f, .192f),
                    new(side * .392f, .114f, .323f), new(side * .672f, .38f, .215f), .067f, Horn);
                for (int i = 0; i < 5; i++)
                {
                    float x = side * (.073f + i * .038f);
                    float height = -.323f + .035f * i;
                    Spur("Fang" + suffix + i, shield, new(x, height, .308f - .017f * i),
                        new(x, height - .155f, .419f), new(x * .81f, height - .262f + .043f * (i % 2), .31f),
                        .031f, Ivory);
                    Spur("Hackle" + suffix + i, torso, new(side * .29f, .50f, .33f - .16f * i),
                        new(side * .34f, .985f - i * .066f, .178f - .166f * i),
                        new(side * .48f, 1.015f - .111f * i, -.209f - .172f * i), .104f, i % 2 == 0 ? Dark : Hide);
                }
                for (int i = 0; i < 3; i++)
                {
                    Plate("Mantle" + suffix + i, torso, new(side * (.635f - .054f * i), .22f, .23f - i * .28f),
                        new(.285f, .37f - .035f * i, .12f), boneMaterial, Color.Lerp(Ivory, Horn, i * .45f),
                        new(-22, side * 77, side * 16));
                }
                Spur("ShoulderSpine" + suffix, torso, new(side * .48f, .46f, .18f),
                    new(side * .61f, .77f, .11f), new(side * .75f, .84f, -.24f), .124f, Horn);
                BuildLeg(torso, side, suffix, true);
                BuildLeg(torso, side, suffix, false);
            }
        }

        private void BuildLeg(Transform torso, int side, string suffix, bool front)
        {
            string prefix = front ? "Front" : "Rear";
            Transform leg = Joint(prefix + "Leg" + suffix, torso,
                new Vector3(side * (front ? .49f : .44f), -.12f, front ? .405f : -.45f));
            Vector3 bend = new(side * .045f, -.41f, front ? -.08f : .095f);
            Segment(prefix + "Upper" + suffix, leg, Vector3.zero, bend, front ? .245f : .22f, fleshMaterial, Muscle);
            Transform knee = Joint(prefix + "Knee" + suffix, leg, bend);
            Oval(prefix + "Joint" + suffix, knee, Vector3.zero, new Vector3(.172f, .16f, .175f), fleshMaterial, Hide);
            Vector3 ankle = new(0f, -.355f, front ? .12f : -.105f);
            Segment(prefix + "Shin" + suffix, knee, Vector3.zero, ankle, .151f, boneMaterial, Horn);
            Transform foot = Joint(prefix + "Foot" + suffix, knee, ankle);
            Oval(prefix + "Hoof" + suffix, foot, new Vector3(0f, -.025f, .055f),
                new Vector3(.18f, .11f, .225f), fleshMaterial, Dark);
            for (int toe = -1; toe <= 1; toe += 2)
                Oval(prefix + "ClovenToe" + suffix + toe, foot, new(toe * .079f, -.052f, .167f),
                    new(.074f, .077f, .154f), boneMaterial, Horn, new(9, toe * 7, 0));
        }
    }
}
