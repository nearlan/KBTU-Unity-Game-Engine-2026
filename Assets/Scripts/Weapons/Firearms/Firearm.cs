using RUSH.Core.Combat;
using RUSH.Core.Interfaces;
using RUSH.Core.Utilities;
using RUSH.Effects;
using RUSH.Items.Definitions;
using RUSH.Weapons.Common;
using RUSH.Weapons.Effects;
using UnityEngine;

namespace RUSH.Weapons.Firearms
{
    public class Firearm : Weapon
    {
        private static readonly int FireState = Animator.StringToHash("Fire");
        private static readonly int ReloadState = Animator.StringToHash("Reload");
        private static readonly int ReloadEmptyState = Animator.StringToHash("Reload Empty");
        private static readonly int ReloadInsertState = Animator.StringToHash("Reload Insert");
        private static readonly int ReloadCloseState = Animator.StringToHash("Reload Close");

        [Header("Firing")]
        [SerializeField] private bool automatic;
        [SerializeField, Min(1f)] private float roundsPerMinute = 600f;
        [SerializeField, Min(0f)] private float damage = 20f;
        [SerializeField, Min(1f)] private float range = 200f;
        [SerializeField, Min(0f)] private float impactForce = 15f;
        [SerializeField] private LayerMask hitMask = ~0;
        [SerializeField, Min(1)] private int pelletsPerShot = 1;
        [SerializeField, Range(0f, 30f)] private float spreadAngle;

        [Header("Ammunition")]
        [SerializeField, Min(1)] private int magazineSize = 30;
        [SerializeField] private AmmoDefinition ammoType;
        [SerializeField] private bool reloadPerRound;

        [Header("Effects")]
        [SerializeField] private MuzzleFlash muzzleFlash;
        [SerializeField] private Transform ejectionSocket;
        [SerializeField] private Casing casingPrefab;
        [SerializeField] private ImpactEffect impactPrefab;
        [SerializeField] private BulletHole bulletHolePrefab;
        [SerializeField] private Vector2 casingSideSpeed = new(1.5f, 2.5f);
        [SerializeField] private Vector2 casingUpSpeed = new(1f, 2f);

        private float lastShotTime = float.NegativeInfinity;

        public int Ammunition { get; private set; }
        public int MagazineSize => magazineSize;

        public override bool IsAutomatic => automatic;
        public override bool IsReadyToFire => Time.time - lastShotTime >= 60f / roundsPerMinute;
        public override bool HasAmmunition => Ammunition > 0;
        public override bool CanReload => Ammunition < magazineSize;
        public override AmmoDefinition AmmoType => ammoType;
        public override int MissingRounds => magazineSize - Ammunition;
        public override bool ReloadsPerRound => reloadPerRound;

        protected override void Awake()
        {
            base.Awake();
            Ammunition = magazineSize;
        }

        public override void Fire(Ray aimRay)
        {
            if (!HasAmmunition)
                return;

            lastShotTime = Time.time;
            Ammunition--;
            PlayAnimation(FireState);

            if (muzzleFlash != null)
                muzzleFlash.Play();

            Transform ignored = Owner != null ? Owner.transform : transform;
            for (int i = 0; i < pelletsPerShot; i++)
                FirePellet(Scatter(aimRay), ignored);
        }

        private void FirePellet(Ray ray, Transform ignored)
        {
            bool hitWorld = PhysicsQuery.Raycast(ray, range, hitMask, ignored, out RaycastHit hit);
            if (ShootableRegistry.Raycast(ray, hitWorld ? hit.distance : range, out ShootableHit shot))
                HandleShootableHit(ray, shot);
            else if (hitWorld)
                HandleHit(ray, hit);
        }

        private Ray Scatter(Ray aimRay)
        {
            if (spreadAngle <= 0f)
                return aimRay;

            Vector2 offset = Random.insideUnitCircle * Mathf.Tan(spreadAngle * Mathf.Deg2Rad);
            Quaternion basis = Quaternion.LookRotation(aimRay.direction);
            Vector3 direction = basis * new Vector3(offset.x, offset.y, 1f);
            return new Ray(aimRay.origin, direction.normalized);
        }

        public override void FireEmpty()
        {
            lastShotTime = Time.time;
        }

        public override void BeginReload()
        {
            PlayAnimation(HasAmmunition ? ReloadState : ReloadEmptyState);
        }

        public override void ContinueReload()
        {
            PlayAnimation(ReloadInsertState);
        }

        public override void FinishReload()
        {
            PlayAnimation(ReloadCloseState);
        }

        public override void FillAmmunition(int rounds)
        {
            Ammunition = Mathf.Clamp(Ammunition + rounds, 0, magazineSize);
        }

        public override void EjectCasing()
        {
            if (casingPrefab == null || ejectionSocket == null)
                return;

            Transform reference = Owner != null ? Owner.transform : transform;
            Vector3 velocity = reference.right * Random.Range(casingSideSpeed.x, casingSideSpeed.y)
                               + Vector3.up * Random.Range(casingUpSpeed.x, casingUpSpeed.y);

            Casing casing = Instantiate(casingPrefab, ejectionSocket.position, ejectionSocket.rotation);
            casing.Launch(velocity, Owner != null ? Owner.GetComponent<Collider>() : null);
        }

        private void HandleShootableHit(Ray aimRay, ShootableHit shot)
        {
            shot.Target.ApplyHit(shot, new DamageInfo(damage, shot.Point, aimRay.direction, Owner));

            if (impactPrefab != null)
                Instantiate(impactPrefab, shot.Point, Quaternion.LookRotation(shot.Normal));
        }

        private void HandleHit(Ray aimRay, RaycastHit hit)
        {
            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            damageable?.TakeDamage(new DamageInfo(damage, hit.point, aimRay.direction, Owner));

            if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                hit.rigidbody.AddForceAtPosition(aimRay.direction * impactForce, hit.point, ForceMode.Impulse);

            if (impactPrefab != null)
                Instantiate(impactPrefab, hit.point, Quaternion.LookRotation(hit.normal));

            BulletHole.TrySpawn(bulletHolePrefab, hit);
        }
    }
}
