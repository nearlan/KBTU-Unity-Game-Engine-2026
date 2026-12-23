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
            foreach (Rigidbody proxy in bodies)
                proxy.isKinematic = true;
        }

        public void Activate(Vector3 impulse, Vector3 point, Vector3 velocity = default, Transform player = null)
        {
            if (IsActive)
                return;

            IsActive = true;

            foreach (Rigidbody proxy in bodies)
                proxy.gameObject.SetActive(false);

            var bones = new Dictionary<string, Transform>();
            foreach (Transform bone in GetComponent<SkinnedMeshRenderer>().bones)
                bones.Add(bone.name, bone);

            var rig = new MonsterRagdoll(transform, name => bones[name]);
            Rigidbody hips = rig.Bone("Hips", null, 12, new(-0.105f, 0, 0), new(0.105f, 0, 0), 0.135f);
            Rigidbody waist = rig.Limb("Waist", "chest", hips, 9, 0.15f, 26);
            Rigidbody chest = rig.Bone("chest", waist, 15, new(-0.16f, 0.09f, 0.025f), new(0.16f, 0.09f, 0.025f), 0.17f, 30);
            rig.Bone("head", chest, 5, new(0, 0.005f, 0.06f), new(0, 0.15f, 0.04f), 0.13f, 46, 35);
            foreach (string side in new[] { "left", "right" })
            {
                Rigidbody arm = rig.Limb(side + "Arm", side + "Elbow", chest, 3, 0.089f, 88);
                Rigidbody forearm = rig.Limb(side + "Elbow", side + "Hand", arm, 2, 0.072f, 76);
                rig.Bone(side + "Hand", forearm, 0.65f, new(0, -0.02f, 0.028f), new(0, -0.056f, 0.148f), 0.047f, 45);
                Rigidbody thigh = rig.Limb(side + "Thigh", side + "Knee", hips, 7, 0.108f, 65);
                Rigidbody calf = rig.Limb(side + "Knee", side + "Foot", thigh, 4, 0.086f, 70);
                rig.Bone(side + "Foot", calf, 1.4f, new(0, -0.071f, -0.01f), new(0, -0.086f, 0.187f), 0.079f, 28, 14);
            }

            rig.Release(point, impulse, impulse.magnitude, velocity, player);
        }
    }
}
