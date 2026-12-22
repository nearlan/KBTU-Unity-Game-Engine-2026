using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DefaultExecutionOrder(-200)]
    public sealed class WatcherBody : MonsterBody
    {
        private static readonly Color Skin = new(.395f, .425f, .385f);
        private static readonly Color Tendon = new(.235f, .265f, .24f);
        private static readonly Color Shadow = new(.071f, .065f, .086f);
        private static readonly Color Ivory = new(.785f, .79f, .655f);
        private static readonly Color Mouth = new(.37f, .065f, .091f);
        private static readonly Color Gaze = new(.98f, .79f, .19f);

        public override Bounds BodyBounds => new(new Vector3(0f, 1.3f, .045f), new Vector3(.76f, 2.6f, .72f));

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
            Oval("Cranium", head, new Vector3(0f, .055f, -.014f), new Vector3(.188f, .205f, .176f), fleshMaterial, Skin);
            Oval("FaceHollow", head, new Vector3(0f, .015f, .128f), new Vector3(.151f, .162f, .074f), fleshMaterial, Shadow);
            Oval("InnerMouth", head, new Vector3(0f, -.086f, .14f), new Vector3(.114f, .085f, .067f), fleshMaterial, Mouth);
            Transform upperJaw = Joint("UpperJaw", head, new Vector3(0f, -.041f, .047f));
            Transform lowerJaw = Joint("LowerJaw", head, new Vector3(0f, -.112f, .041f));
            Oval("Maxilla", upperJaw, new Vector3(0f, .005f, .124f), new Vector3(.149f, .05f, .122f), boneMaterial, Ivory);
            Oval("Mandible", lowerJaw, new Vector3(0f, -.027f, .12f), new Vector3(.13f, .042f, .117f), boneMaterial, Ivory);

            for (int side = -1; side <= 1; side += 2)
            {
                string suffix = side < 0 ? "L" : "R";
                Oval("Eye" + suffix, head, new Vector3(side * .078f, .068f, .188f),
                    new Vector3(.043f, .053f, .027f), glowMaterial, Gaze);
                Oval("Pupil" + suffix, head, new Vector3(side * .078f, .068f, .211f),
                    new Vector3(.009f, .035f, .009f), fleshMaterial, Shadow);
                Segment("Brow" + suffix, head, new Vector3(side * .025f, .128f, .151f),
                    new Vector3(side * .18f, .18f, .09f), .036f, boneMaterial, Ivory, true);
                for (int i = 0; i < 3; i++)
                {
                    float x = side * (.025f + .038f * i);
                    float z = .227f - .017f * i;
                    Segment("UpperFang" + suffix + i, upperJaw, new Vector3(x, -.009f, z),
                        new Vector3(x * .94f, -.071f - .008f * i, z + .009f), .014f, boneMaterial, Ivory, true);
                    Segment("LowerFang" + suffix + i, lowerJaw, new Vector3(x, -.011f, z - .022f),
                        new Vector3(x * .95f, .041f, z - .016f), .012f, boneMaterial, Ivory, true);
                    float y = .115f - .115f * i;
                    Segment("Rib" + suffix + i, chest, new Vector3(side * .041f, y, .182f),
                        new Vector3(side * (.278f - .026f * i), y + .069f, .053f), .032f, boneMaterial, Ivory);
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
            Transform elbow = Joint("Elbow" + suffix, arm, bend);
            Oval("ElbowCap" + suffix, elbow, Vector3.zero, new Vector3(.086f, .092f, .085f), boneMaterial, Ivory);
            Vector3 wrist = new(side * .057f, -.68f, .355f);
            Segment("Forearm" + suffix, elbow, Vector3.zero, wrist, .074f, fleshMaterial, Tendon);
            Transform hand = Joint("Hand" + suffix, elbow, wrist);
            Oval("Palm" + suffix, hand, new Vector3(0f, -.052f, .025f), new Vector3(.082f, .115f, .069f), fleshMaterial, Skin);
            for (int i = -1; i <= 1; i++)
            {
                Vector3 start = new(i * .048f, -.116f, .05f);
                Vector3 end = new(i * .069f, -.285f + Mathf.Abs(i) * .034f, .137f);
                Segment("Digit" + suffix + i, hand, start, end, .024f, boneMaterial, Ivory, true);
            }
        }

        private void BuildLeg(Transform pelvis, int side, string suffix)
        {
            Transform leg = Joint("Leg" + suffix, pelvis, new Vector3(side * .139f, -.035f, 0f));
            Vector3 bend = new(side * .079f, -.53f, .152f);
            Segment("Thigh" + suffix, leg, Vector3.zero, bend, .131f, fleshMaterial, Skin);
            Transform knee = Joint("Knee" + suffix, leg, bend);
            Oval("Patella" + suffix, knee, Vector3.zero, new Vector3(.101f, .106f, .096f), boneMaterial, Ivory);
            Vector3 ankle = new(side * -.025f, -.51f, -.115f);
            Segment("Shin" + suffix, knee, Vector3.zero, ankle, .093f, fleshMaterial, Tendon);
            Transform foot = Joint("Foot" + suffix, knee, ankle);
            Oval("Sole" + suffix, foot, new Vector3(0f, -.017f, .062f), new Vector3(.103f, .068f, .175f), fleshMaterial, Shadow);
            Segment("Toe" + suffix, foot, new Vector3(0f, -.018f, .15f),
                new Vector3(side * .022f, -.065f, .286f), .051f, boneMaterial, Ivory, true);
        }
    }
}
