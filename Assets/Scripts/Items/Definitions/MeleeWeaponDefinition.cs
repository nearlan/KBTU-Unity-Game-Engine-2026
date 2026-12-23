using RUSH.Core.Combat;
using RUSH.Core.Interfaces;
using RUSH.Core.Utilities;
using UnityEngine;

namespace RUSH.Items.Definitions
{
    [CreateAssetMenu(menuName = "RUSH/Items/Melee Weapon")]
    public sealed class MeleeWeaponDefinition : ItemDefinition
    {
        [SerializeField, Min(0f)] private float range = 1.75f;
        [SerializeField, Min(0f)] private float damage = 40f;

        public void Strike(Ray ray, GameObject owner)
        {
            bool blocked = PhysicsQuery.Raycast(ray, range, Physics.DefaultRaycastLayers, owner.transform, out var hit);
            if (ShootableRegistry.Raycast(ray, blocked ? hit.distance : range, out var shot))
                shot.Target.ApplyHit(shot, new DamageInfo(damage, shot.Point, ray.direction, owner));
            else if (blocked)
                hit.collider.GetComponentInParent<IDamageable>()?.TakeDamage(
                    new DamageInfo(damage, hit.point, ray.direction, owner));
        }
    }
}
