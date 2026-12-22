using System.Collections.Generic;
using RUSH.Enemies.Threats;
using UnityEngine;

namespace RUSH.Enemies.Common
{
    [RequireComponent(typeof(SkinnedMeshRenderer))]
    public class Ragdoll : MonoBehaviour
    {
        [SerializeField] private Rigidbody[] bodies;

        public bool IsActive { get; private set; }

        private void Awake()
        {
            foreach (var proxy in bodies)
                proxy.isKinematic = true;
        }

        public void Activate(Vector3 impulse, Vector3 point, Vector3 velocity = default, Transform player = null)
        {
            if (IsActive) return;
            IsActive = true;

            // Retire the three live hitboxes before giving the skin its own physical bones.
            foreach (var proxy in bodies)
                proxy.gameObject.SetActive(false);

            var bones = new Dictionary<string, Transform>();
            foreach (var bone in GetComponent<SkinnedMeshRenderer>().bones)
                bones.Add(bone.name, bone);

            var rig = new MonsterRagdoll(transform, name => bones[name]);
            var hips = rig.Bone("Hips", null, 12, new(-.105f, 0, 0), new(.105f, 0, 0), .135f);
            var waist = rig.Limb("Waist", "chest", hips, 9, .15f, 26);
            var chest = rig.Bone("chest", waist, 15, new(-.16f, .09f, .025f), new(.16f, .09f, .025f), .17f, 30);
            rig.Bone("head", chest, 5, new(0, .005f, .06f), new(0, .15f, .04f), .13f, 46, 35);
            foreach (string side in new[] { "left", "right" })
            {
                var arm = rig.Limb(side + "Arm", side + "Elbow", chest, 3, .089f, 88);
                var forearm = rig.Limb(side + "Elbow", side + "Hand", arm, 2, .072f, 76);
                rig.Bone(side + "Hand", forearm, .65f, new(0, -.02f, .028f), new(0, -.056f, .148f), .047f, 45);
                var thigh = rig.Limb(side + "Thigh", side + "Knee", hips, 7, .108f, 65);
                var calf = rig.Limb(side + "Knee", side + "Foot", thigh, 4, .086f, 70);
                rig.Bone(side + "Foot", calf, 1.4f, new(0, -.071f, -.01f), new(0, -.086f, .187f), .079f, 28, 14);
            }
            rig.Release(point, impulse, impulse.magnitude, velocity, player);
        }
    }
}
