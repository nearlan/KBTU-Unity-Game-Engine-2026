using RUSH.Core.Combat;
using RUSH.Core.Interfaces;
using RUSH.Core.Utilities;
using UnityEngine;

namespace RUSH.Weapons.Attachments
{
    [DisallowMultipleComponent]
    public sealed class LaserSight : MonoBehaviour
    {
        private const float SurfaceOffset = 0.006f;

        [SerializeField] private Transform dotPrefab;
        [SerializeField, Min(1f)] private float range = 80f;
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField, Min(0f)] private float angularSize = 0.014f;
        [SerializeField] private Vector2 sizeLimits = new(0.03f, 0.35f);

        private Weapon weapon;
        private Transform dot;

        private void Awake()
        {
            weapon = GetComponentInParent<Weapon>();
            dot = Instantiate(dotPrefab);
            dot.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (dot != null)
                dot.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (dot != null)
                Destroy(dot.gameObject);
        }

        private void LateUpdate()
        {
            Transform ignored = weapon != null && weapon.Owner != null ? weapon.Owner.transform : transform;
            var ray = new Ray(transform.position, transform.forward);
            bool found = PhysicsQuery.Raycast(ray, range, hitMask, ignored, out RaycastHit hit);
            Vector3 point = hit.point;
            Vector3 normal = hit.normal;
            float distance = found ? hit.distance : range;

            if (ShootableRegistry.Raycast(ray, distance, out ShootableHit shot))
            {
                found = true;
                point = shot.Point;
                normal = shot.Normal;
                distance = shot.Distance;
            }

            dot.gameObject.SetActive(found);
            if (!found)
                return;

            dot.SetPositionAndRotation(point + normal * SurfaceOffset, Quaternion.LookRotation(-normal));
            dot.localScale = Vector3.one * Mathf.Clamp(distance * angularSize, sizeLimits.x, sizeLimits.y);
        }
    }
}
