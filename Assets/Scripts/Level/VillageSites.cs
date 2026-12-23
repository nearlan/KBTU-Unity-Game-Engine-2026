using UnityEngine;
using Random = System.Random;
using Site = RUSH.Level.WorldLayout.Site;

namespace RUSH.Level
{
    internal sealed class VillageSites
    {
        private readonly WorldProfile profile;
        private readonly Random random;
        private Transform group;

        public VillageSites(WorldProfile settings, int seed)
        {
            profile = settings;
            random = new Random(seed ^ 98267);
        }

        private GameObject Place(GameObject prefab, float x, float z, float yaw = 0, float scale = 1, bool woodland = true)
        {
            GameObject item = Object.Instantiate(prefab, group, false);
            item.name = prefab.name;
            item.transform.localPosition = new Vector3(x, -0.025f, z);
            item.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            item.transform.localScale *= scale;
            if (woodland)
            {
                item.GetComponent<MeshRenderer>().sharedMaterial = profile.woodlandMaterial;
                Bounds bounds = item.GetComponent<MeshFilter>().sharedMesh.bounds;
                var box = item.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = Vector3.Scale(bounds.size, new Vector3(0.89f, 1, 0.89f));
            }

            return item;
        }

        private void Lamp(float x, float z, float yaw)
        {
            GameObject post = Place(profile.lamp, x, z, yaw);
            var light = new GameObject("Lantern glow").AddComponent<Light>();
            light.transform.SetParent(post.transform, false);
            light.transform.localPosition = new Vector3(0, 2.12f, 0.48f);
            light.type = LightType.Point;
            light.range = 10;
            light.color = new Color(1, 0.46f, 0.18f);
            light.intensity = 4;
            light.shadows = LightShadows.None;
        }

        private void Campfire(float x, float z)
        {
            GameObject fire = Place(profile.campfire, x, z);
            if (!profile.campfireLoop || !Application.isPlaying)
                return;

            var sound = fire.AddComponent<AudioSource>();
            sound.clip = profile.campfireLoop;
            sound.volume = profile.campfireVolume;
            sound.loop = true;
            sound.spatialBlend = 1;
            sound.dopplerLevel = 0;
            sound.rolloffMode = AudioRolloffMode.Linear;
            sound.minDistance = 1.5f;
            sound.maxDistance = 22;
            sound.Play();
        }

        private void Yard(int x, int z, bool workshop)
        {
            float facing = -90 * x;
            Place(workshop ? profile.shed : profile.cottage, x * 13, z * 10, facing, workshop ? 1.65f : 1.55f);
            Place(profile.logs, x * 13, z * 15, facing, 1.3f);
            Place(profile.barrel, x * 7.7f, z * 11, random.Next(360));
            Place(profile.crate, x * 7.5f, z * 13, random.Next(-12, 12));
            Place(random.Next(2) == 0 ? profile.cart : profile.bench, x * 17, z * 5, facing + random.Next(-15, 15));
            for (int i = 0; i < 6; i++)
            {
                if (random.Next(5) != 0)
                    Place(profile.fence, x * (7 + 2.3f * i), z * 18, random.Next(-4, 4));
            }

            Lamp(x * 5, z * 6, facing);
        }

        public StageObjective StartArea(Transform root, CharacterController player)
        {
            StageSupplies supplies = profile.supplies;
            GameObject car = Object.Instantiate(supplies.vehicle, root, false);
            car.name = supplies.vehicle.name;
            car.transform.localPosition = new Vector3(3.35f, 0.015f, 3.25f);
            car.transform.localRotation = Quaternion.Euler(0, -15, 0);
            var body = car.AddComponent<BoxCollider>();
            body.center = new Vector3(0, 0.89f, 0);
            body.size = new Vector3(2.16f, 1.78f, 4.35f);

            Items.Crafting.CraftingTable table = Object.Instantiate(supplies.workbench, root, false);
            table.transform.localPosition = new Vector3(-2.85f, 0, 2.65f);
            table.transform.localRotation = Quaternion.Euler(0, -48, 0);
            var stage = car.AddComponent<StageObjective>();
            stage.Initialize(supplies, table, player);
            return stage;
        }

        public void Dress(Site site, Transform root)
        {
            group = root;
            switch (site)
            {
                case Site.Trailhead:
                    Place(profile.sign, -4.5f, 5.4f, 35);
                    Lamp(3.8f, 6.6f, -90);
                    Place(profile.cart, -5, -1, 16);
                    Place(profile.crate, -3.8f, -2, -13);
                    break;
                case Site.Camp:
                    Campfire(-6, 5);
                    Place(profile.bench, -6, 7, 180);
                    Place(profile.logs, -8, 4, 84);
                    Place(profile.sign, 4, -4, -30);
                    Lamp(5, 6, -90);
                    break;
                case Site.Village:
                    int shed = random.Next(4);
                    for (int i = 0; i < 4; i++)
                        Yard(i % 2 == 0 ? -1 : 1, i < 2 ? -1 : 1, i == shed);
                    Place(profile.sign, -4, -18, 20);
                    Place(profile.cart, 6, 20, -21);
                    break;
                case Site.Cemetery:
                    for (int i = 0; i < 5; i++)
                    {
                        Place(profile.coffin, 4 + i * 1.45f, 5, random.Next(-6, 7), 1, false);
                        Place(profile.fence, 1 + i * 2.3f, 8);
                    }

                    Place(profile.coffin, -5, -5, 34, 1, false);
                    Lamp(-4, 4, 90);
                    break;
                case Site.Lodge:
                    Place(profile.cottage, -8, 7, 90, 1.45f);
                    Place(profile.logs, -7, 11, 90, 1.5f);
                    Place(profile.shed, 8, -7, -90, 1.2f);
                    Place(profile.cart, 5, 5, 20);
                    Lamp(4, -4, -90);
                    break;
                case Site.Clearing:
                    Place(profile.television, -4, 6, 180, 1, false);
                    Place(profile.chair, -4, 3.6f, 0, 1, false);
                    break;
                case Site.Infirmary:
                    Place(profile.cottage, 8, 8, -90, 1.5f);
                    Place(profile.wheelchair, 4, 6, -62, 1, false);
                    Place(profile.bench, 6, -5, 165);
                    Lamp(-4, -4, 90);
                    break;
            }
        }
    }
}
