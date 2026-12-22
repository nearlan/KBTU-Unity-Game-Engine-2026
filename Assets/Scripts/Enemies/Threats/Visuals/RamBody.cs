using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DefaultExecutionOrder(-200)]
    public sealed class RamBody : MonsterBody
    {
        private static readonly Color Hide = new(.31f, .145f, .105f);
        private static readonly Color Muscle = new(.46f, .215f, .145f);
        private static readonly Color Dark = new(.105f, .062f, .055f);
        private static readonly Color Ivory = new(.79f, .695f, .49f);
        private static readonly Color Horn = new(.52f, .41f, .275f);
        private static readonly Color Ember = new(1f, .235f, .035f);

        public override Bounds BodyBounds => new(new Vector3(0f, .9f, .04f), new Vector3(1.8f, 1.8f, 2.04f));

        protected override void Build()
        {
            Transform torso = Joint("Torso", VisualRoot, new Vector3(0f, 1.02f, -.08f));
            Oval("Barrel", torso, Vector3.zero, new Vector3(.69f, .59f, .86f), fleshMaterial, Hide);
            Oval("Withers", torso, new Vector3(0f, .19f, .24f), new Vector3(.73f, .55f, .57f), fleshMaterial, Muscle);
            Oval("Haunches", torso, new Vector3(0f, -.06f, -.43f), new Vector3(.62f, .47f, .45f), fleshMaterial, Hide);
            Transform head = Joint("Head", torso, new Vector3(0f, .04f, .56f));
            Oval("Skull", head, Vector3.zero, new Vector3(.54f, .48f, .38f), fleshMaterial, Dark);
            Transform shield = Joint("Shield", head, new Vector3(0f, .015f, .19f));
            Plate("FrontalBuckler", shield, Vector3.zero, new Vector3(.76f, .65f, .25f), boneMaterial, Ivory);
            Plate("CentralKeel", shield, new Vector3(0f, .015f, .14f), new Vector3(.245f, .63f, .21f), boneMaterial, Horn);
            Oval("Muzzle", shield, new Vector3(0f, -.31f, .205f), new Vector3(.28f, .16f, .17f), fleshMaterial, Dark);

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
                    new Vector3(.093f, .038f, .031f), glowMaterial, Ember, new Vector3(0f, 0f, side * 16f));
                Vector3 hornBase = new(side * .51f, .29f, -.055f);
                Vector3 hornBend = new(side * .785f, .455f, .045f);
                Segment("HornBase" + suffix, shield, hornBase, hornBend, .15f, boneMaterial, Horn);
                Segment("HornTip" + suffix, shield, hornBend, new Vector3(side * .84f, .64f, .29f),
                    .088f, boneMaterial, Ivory, true);
                Segment("Tusk" + suffix, shield, new Vector3(side * .22f, -.36f, .1f),
                    new Vector3(side * .35f, -.21f, .39f), .077f, boneMaterial, Ivory, true);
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
            Segment(prefix + "Toe" + suffix, foot, new Vector3(0f, .005f, .135f),
                new Vector3(0f, -.088f, .295f), .078f, boneMaterial, Ivory, true);
        }
    }
}
