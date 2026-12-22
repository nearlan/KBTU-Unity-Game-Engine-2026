using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DefaultExecutionOrder(-200)]
    public sealed class WatcherBody : MonsterBody
    {
        private static readonly Color Skin = new(.246f, .236f, .22f);
        private static readonly Color Tendon = new(.094f, .07f, .073f);
        private static readonly Color Shadow = new(.071f, .065f, .086f);
        private static readonly Color Ivory = new(.55f, .495f, .41f);
        private static readonly Color Mouth = new(.37f, .065f, .091f);
        private static readonly Color Gaze = new(.74f, .69f, .55f);

        public override Bounds BodyBounds => new(new Vector3(0f, 1.3f, .045f), new Vector3(.76f, 2.6f, .72f));

        internal override void BuildRagdoll(MonsterRagdoll rig)
        {
            var hips = rig.Bone("Pelvis", null, 9, new(-.08f, 0, 0), new(.08f, 0, 0), .15f);
            var trunk = rig.Bone("Torso", hips, 13, new(0, .09f, 0), new(0, .64f, .04f), .19f, 36);
            rig.Bone("Head", trunk, 4, new(0, -.06f, .03f), new(0, .06f, .03f), .17f, 48);
            foreach (var side in new[] { "L", "R" })
            {
                var arm = rig.Limb("Arm" + side, "Elbow" + side, trunk, 3, .088f, 85);
                var forearm = rig.Limb("Elbow" + side, "Hand" + side, arm, 2, .07f, 80);
                rig.Bone("Hand" + side, forearm, .8f, new(0, -.03f, 0), new(0, -.21f, .09f), .065f, 45);
                var thigh = rig.Limb("Leg" + side, "Knee" + side, hips, 6, .12f, 63);
                rig.Limb("Knee" + side, "Foot" + side, thigh, 3, .09f, 80);
            }
        }

        protected override void Build()
        {
            Transform pelvis = Joint("Pelvis", VisualRoot, new Vector3(0f, 1.16f, -.055f));
            Oval("HipGirdle", pelvis, Vector3.zero, new Vector3(.235f, .18f, .17f), fleshMaterial, Tendon);
            Transform torso = Joint("Torso", pelvis, new Vector3(0f, .12f, 0f));
            Segment("Spine", torso, Vector3.zero, new Vector3(0f, .63f, .045f), .151f, fleshMaterial, Skin);
            Transform chest = Joint("Chest", torso, new Vector3(0f, .56f, .025f));
            Oval("RibCage", chest, Vector3.zero, new Vector3(.307f, .34f, .196f), fleshMaterial, Tendon,
                new Vector3(9f, 0f, 0f));
            Plate("Sternum", chest, new Vector3(0f, -.024f, .166f), new Vector3(.102f, .29f, .06f), boneMaterial, Ivory);
            Transform neck = Joint("Neck", chest, new Vector3(0f, .23f, .02f));
            Segment("Throat", neck, Vector3.zero, new Vector3(0f, .275f, .125f), .114f, fleshMaterial, Skin);
            Transform head = Joint("Head", neck, new Vector3(0f, .27f, .126f));
            // A single deep-set eye sits over a long, split face.
            Oval("Cranium", head, new(0, .044f, -.036f), new(.152f, .24f, .167f), fleshMaterial, Tendon);
            Oval("FaceHollow", head, new(0, .01f, .103f), new(.124f, .235f, .104f), fleshMaterial, Shadow);
            Oval("CrownSocket", head, new(0, .097f, .176f), new(.076f, .099f, .047f), fleshMaterial, Mouth);
            Oval("CrownEye", head, new(0, .097f, .204f), new(.043f, .068f, .026f), glowMaterial, Gaze);
            Oval("Pupil", head, new(0, .097f, .228f), new(.015f, .055f, .009f), fleshMaterial, Shadow);
            Oval("Heart", chest, new(.03f, -.04f, .17f), new(.111f, .152f, .053f), fleshMaterial, Mouth);
            Transform upperJaw = Joint("UpperJaw", head, new(0, .012f, -.021f));
            Transform lowerJaw = Joint("LowerJaw", head, new(0, -.186f, -.042f));
            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "L" : "R";
                Plate("SplitMask" + suffix, head, new(side * .096f, .043f, .13f),
                    new(.072f, .245f, .072f), boneMaterial, Ivory, new(-8, side * 24, -side * 8));
                Spur("Crown" + suffix, head, new(side * .095f, .17f, .067f),
                    new(side * .174f, .385f, -.126f), new(side * .073f, side < 0 ? .408f : .514f, -.205f), .055f, Skin);
                Spur("Mandible" + suffix, lowerJaw, new(side * .021f, -.016f, .192f),
                    new(side * .128f, .032f, .17f), new(side * .116f, .24f, .033f), .034f, Ivory);
                for (int j = 0; j < 4; j++)
                {
                    float x = side * (.105f + j * .012f);
                    Spur("Veil" + suffix + j, head, new(x, .087f, .009f - .047f * j),
                        new(x * 1.85f, -.19f, -.158f), new(x * 1.6f, -.51f - .092f * j, -.19f - j * .076f),
                        .028f, j == 2 ? Mouth : Tendon);
                }
                Spur("Scapula" + suffix, chest, new(side * .15f, .085f, -.04f),
                    new(side * .46f, .43f, -.22f), new(side * .25f, .59f, -.292f), .092f, Ivory);
                for (int i = 0; i < 3; i++)
                {
                    float x = side * (.013f + .024f * i);
                    float z = .231f - .008f * i;
                    Segment("UpperFang" + suffix + i, upperJaw, new Vector3(x, -.009f, z),
                        new Vector3(x * .94f, -.064f - .024f * i, z + .009f), .014f, boneMaterial, Ivory, true);
                    Segment("LowerFang" + suffix + i, lowerJaw, new Vector3(x, -.011f, z - .022f),
                        new Vector3(x * .95f, .062f + i * .014f, z - .016f), .012f, boneMaterial, Ivory, true);
                    float y = .115f - .115f * i;
                    Spur("Rib" + suffix + i, chest, new(side * .21f, y + .09f, -.09f),
                        new(side * (.43f - i * .04f), y, .22f), new(side * .033f, y - .06f, .22f),
                        .046f, Ivory);
                    Spur("Flank" + suffix + i, torso, new(side * .08f, .37f - i * .086f, -.035f),
                        new(side * (.28f - i * .033f), .33f - i * .08f, .09f),
                        new(side * .105f, .23f - i * .078f, .16f), .031f, Skin);
                }
                BuildArm(chest, side, suffix);
                BuildLeg(pelvis, side, suffix);
            }
        }

        private void BuildArm(Transform chest, int side, string suffix)
        {
            Transform arm = Joint("Arm" + suffix, chest, new Vector3(side * .294f, .145f, -.012f));
            Oval("Shoulder" + suffix, arm, Vector3.zero, new Vector3(.111f, .125f, .12f), fleshMaterial, Skin);
            Vector3 bend = new(side * .192f, -.677f, -.159f);
            Segment("UpperArm" + suffix, arm, Vector3.zero, bend, .095f, fleshMaterial, Skin);
            Oval("Biceps" + suffix, arm, bend * .4f + new Vector3(0, 0, .039f),
                new(.072f, .198f, .069f), fleshMaterial, Tendon, new(13, 0, side * 16));
            Transform elbow = Joint("Elbow" + suffix, arm, bend);
            Oval("ElbowCap" + suffix, elbow, Vector3.zero, new Vector3(.086f, .092f, .085f), boneMaterial, Ivory);
            Vector3 wrist = new(side * .057f, -.68f, .355f);
            Segment("Forearm" + suffix, elbow, Vector3.zero, wrist, .074f, fleshMaterial, Tendon);
            Spur("Ulna" + suffix, elbow, new(side * .03f, -.028f, .019f),
                new(side * .21f, -.26f, .138f), wrist, .062f, Ivory);
            Spur("ElbowHook" + suffix, elbow, new(side * .05f, -.086f, .05f),
                new(side * .187f, -.045f, -.08f), new(side * .19f, .17f, -.18f), .059f, Ivory);
            Transform hand = Joint("Hand" + suffix, elbow, wrist);
            Oval("Palm" + suffix, hand, new Vector3(0f, -.052f, .025f), new Vector3(.082f, .115f, .069f), fleshMaterial, Skin);
            for (int i = -1; i <= 1; i++)
            {
                Vector3 start = new(i * .048f, -.116f, .05f);
                Vector3 end = new(i * .069f, -.378f + Mathf.Abs(i) * .067f, .137f);
                Spur("Digit" + suffix + i, hand, start, end + new Vector3(0, -.04f, -.08f),
                    end + new Vector3(-side * .038f, -.02f, .1f), .029f, Ivory);
            }
        }

        private void BuildLeg(Transform pelvis, int side, string suffix)
        {
            Transform leg = Joint("Leg" + suffix, pelvis, new Vector3(side * .139f, -.035f, 0f));
            Vector3 bend = new(side * .079f, -.53f, .152f);
            Segment("Thigh" + suffix, leg, Vector3.zero, bend, .131f, fleshMaterial, Skin);
            Spur("HipCrest" + suffix, pelvis, new(side * .109f, -.023f, .08f),
                new(side * .308f, .049f, .124f), new(side * .271f, .254f, -.082f), .088f, Ivory);
            Oval("Quadriceps" + suffix, leg, bend * .42f + new Vector3(side * .04f, 0, .047f),
                new(.093f, .218f, .087f), fleshMaterial, Tendon, new(-16, 0, side * 9));
            Transform knee = Joint("Knee" + suffix, leg, bend);
            Oval("Patella" + suffix, knee, Vector3.zero, new Vector3(.101f, .106f, .096f), boneMaterial, Ivory);
            Vector3 ankle = new(side * -.025f, -.51f, -.115f);
            Segment("Shin" + suffix, knee, Vector3.zero, ankle, .093f, fleshMaterial, Tendon);
            Spur("Tibia" + suffix, knee, new(0, -.035f, .05f),
                new(side * .023f, -.226f, .056f), ankle + Vector3.forward * .051f, .053f, Ivory);
            Transform foot = Joint("Foot" + suffix, knee, ankle);
            Oval("Sole" + suffix, foot, new Vector3(0f, -.017f, .062f), new Vector3(.103f, .068f, .175f), fleshMaterial, Shadow);
            for (int i = -1; i <= 1; i++)
                Spur("Toe" + suffix + i, foot, new(i * .052f, -.02f, .143f),
                    new(i * .085f, .032f, .25f), new(i * .092f, -.076f, .33f - Mathf.Abs(i) * .045f), .039f, Ivory);
        }
    }
}
