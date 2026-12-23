using RUSH.Core.Combat;
using RUSH.Core.Interfaces;
using RUSH.Core.Utilities;
using UnityEngine;

namespace RUSH.Items.Definitions
{
    [CreateAssetMenu(menuName = "RUSH/Items/Melee Weapon")]
    public sealed class MeleeWeaponDefinition : ItemDefinition
    {
        private const int SweepRays = 8;

        [SerializeField, Min(0f)] private float range = 1.75f;
        [SerializeField, Min(0f)] private float damage = 40f;
        [SerializeField, Min(0f)] private float sweepRadius = 0.35f;

        public void Strike(Ray ray, GameObject owner)
        {
            if (TryFindTarget(ray, owner.transform, out Contact closest))
            {
                closest.Apply(damage, ray.direction, owner);
                return;
            }

            Quaternion view = Quaternion.LookRotation(ray.direction);
            bool found = false;
            for (int i = 0; i < SweepRays; i++)
            {
                float angle = i * 2f * Mathf.PI / SweepRays;
                Vector3 offset = new(Mathf.Cos(angle) * sweepRadius, Mathf.Sin(angle) * sweepRadius, range);
                if (!TryFindTarget(new Ray(ray.origin, view * offset), owner.transform, out Contact contact) ||
                    (found && contact.Distance >= closest.Distance))
                    continue;

                closest = contact;
                found = true;
            }

            if (found)
                closest.Apply(damage, ray.direction, owner);
        }

        private bool TryFindTarget(Ray ray, Transform owner, out Contact contact)
        {
            contact = default;
            bool blocked = PhysicsQuery.Raycast(ray, range, Physics.DefaultRaycastLayers, owner, out RaycastHit hit);
            if (ShootableRegistry.Raycast(ray, blocked ? hit.distance : range, out ShootableHit shot))
            {
                contact = new Contact { Shot = shot, Point = shot.Point, Distance = shot.Distance };
                return true;
            }

            if (!blocked)
                return false;

            contact = new Contact
            {
                Target = hit.collider.GetComponentInParent<IDamageable>(),
                Point = hit.point,
                Distance = hit.distance
            };
            return contact.Target != null && contact.Target is not Entity { IsDead: true };
        }

        private struct Contact
        {
            public IDamageable Target;
            public ShootableHit Shot;
            public Vector3 Point;
            public float Distance;

            public void Apply(float damage, Vector3 direction, GameObject owner)
            {
                var info = new DamageInfo(damage, Point, direction, owner);
                if (Target != null)
                    Target.TakeDamage(info);
                else
                    Shot.Target.ApplyHit(Shot, info);
            }
        }
    }
}
