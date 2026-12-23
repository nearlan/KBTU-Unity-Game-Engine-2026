using RUSH.Core.Combat;
using RUSH.Core.Interfaces;
using RUSH.Core.Utilities;
using RUSH.Effects;
using RUSH.Items.Definitions;
using RUSH.Weapons.Attachments;
using UnityEngine;

namespace RUSH.Weapons
{
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(WeaponAttachments))]
    public class Weapon : MonoBehaviour
    {
        private static readonly int FireState = Animator.StringToHash("Fire");
        private static readonly int ReloadState = Animator.StringToHash("Reload");
        private static readonly int ReloadEmptyState = Animator.StringToHash("Reload Empty");
        private static readonly int ReloadInsertState = Animator.StringToHash("Reload Insert");
        private static readonly int ReloadCloseState = Animator.StringToHash("Reload Close");

        [Header("Inventory")]
        [SerializeField] private WeaponItemDefinition itemDefinition;

        [Header("Holding")]
        [SerializeField] private RuntimeAnimatorController armsController;
        [SerializeField] private Vector3 gripPosition;
        [SerializeField] private Quaternion gripRotation = Quaternion.identity;

        [Header("World")]
        [SerializeField] private Collider worldCollider;
        [SerializeField, Min(0f)] private float dropSpin = 4f;

        [Header("Audio")]
        [SerializeField] private WeaponSounds sounds = new();

        [Header("Recoil")]
        [SerializeField] private WeaponRecoil recoil = new();

        [Header("HUD")]
        [SerializeField] private Sprite hudIcon;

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

        private Rigidbody body;
        private Animator animator;
        private WeaponAttachments attachments;
        private float lastShotTime = float.NegativeInfinity;

        public GameObject Owner { get; private set; }
        public bool IsEquipped => Owner != null;
        public RuntimeAnimatorController ArmsController => armsController;
        public WeaponAttachments Attachments => attachments != null ? attachments : attachments = GetComponent<WeaponAttachments>();
        public Sprite HudIcon => hudIcon;
        public WeaponItemDefinition ItemDefinition => itemDefinition;

        public int Ammunition { get; private set; }
        public int MagazineSize => magazineSize + Attachments.ExtraRounds;
        public AmmoDefinition AmmoType => ammoType;
        public int MissingRounds => MagazineSize - Ammunition;
        public bool ReloadsPerRound => reloadPerRound;
        public bool IsAutomatic => automatic;
        public bool IsReadyToFire => Time.time - lastShotTime >= 60f / roundsPerMinute;
        public bool HasAmmunition => Ammunition > 0;
        public bool CanReload => Ammunition < MagazineSize;

        private float ShotDamage => damage * Attachments.DamageMultiplier;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            animator = GetComponent<Animator>();
            Ammunition = MagazineSize;

            if (!IsEquipped)
                EnterWorldState();
        }

        public void Equip(GameObject owner, Transform socket, int layer)
        {
            Owner = owner;

            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.None;
            worldCollider.enabled = false;

            transform.SetParent(socket, false);
            transform.SetLocalPositionAndRotation(gripPosition, gripRotation);
            transform.localScale = Vector3.one;
            SetLayer(layer);
            Attachments.SetHeld(true);

            if (animator != null)
            {
                animator.enabled = true;
                animator.Rebind();
            }
        }

        public void Drop(Vector3 position, Quaternion rotation, Vector3 velocity, int layer)
        {
            Collider ownerCollider = Owner != null ? Owner.GetComponent<Collider>() : null;
            Owner = null;

            transform.SetParent(null, true);
            transform.SetPositionAndRotation(position, rotation);
            SetLayer(layer);
            Attachments.SetHeld(false);
            EnterWorldState();

            if (ownerCollider != null)
                Physics.IgnoreCollision(worldCollider, ownerCollider);

            body.linearVelocity = velocity;
            body.angularVelocity = Random.insideUnitSphere * dropSpin;
        }

        public void Fire(Ray aimRay)
        {
            if (!HasAmmunition)
                return;

            lastShotTime = Time.time;
            Ammunition--;
            PlayAnimation(FireState);

            if (muzzleFlash != null && !Attachments.HidesMuzzleFlash)
                muzzleFlash.Play();

            Transform ignored = Owner != null ? Owner.transform : transform;
            for (int i = 0; i < pelletsPerShot; i++)
                FirePellet(Scatter(aimRay), ignored);
        }

        public void FireEmpty()
        {
            lastShotTime = Time.time;
        }

        public void BeginReload()
        {
            PlayAnimation(HasAmmunition ? ReloadState : ReloadEmptyState);
        }

        public void ContinueReload()
        {
            PlayAnimation(ReloadInsertState);
        }

        public void FinishReload()
        {
            PlayAnimation(ReloadCloseState);
        }

        public void FillAmmunition(int rounds)
        {
            Ammunition = Mathf.Clamp(Ammunition + rounds, 0, MagazineSize);
        }

        public int TakeSurplusRounds()
        {
            int surplus = Mathf.Max(0, Ammunition - MagazineSize);
            Ammunition -= surplus;
            return surplus;
        }

        public AudioClip GetSound(WeaponSoundType type)
        {
            AudioClip attached = type == WeaponSoundType.Fire ? Attachments.FireClip : null;
            return attached != null ? attached : sounds.Get(type);
        }

        public Vector2 EvaluateKick(bool aiming, bool crouching)
        {
            return recoil.EvaluateKick(aiming, crouching) * Attachments.RecoilMultiplier(aiming);
        }

        public void EjectCasing()
        {
            if (casingPrefab == null || ejectionSocket == null)
                return;

            Transform reference = Owner != null ? Owner.transform : transform;
            Vector3 velocity = reference.right * Random.Range(casingSideSpeed.x, casingSideSpeed.y)
                               + Vector3.up * Random.Range(casingUpSpeed.x, casingUpSpeed.y);

            Casing casing = Instantiate(casingPrefab, ejectionSocket.position, ejectionSocket.rotation);
            casing.Launch(velocity, Owner != null ? Owner.GetComponent<Collider>() : null);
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
            float spread = spreadAngle * Attachments.SpreadMultiplier;
            if (spread <= 0f)
                return aimRay;

            Vector2 offset = Random.insideUnitCircle * Mathf.Tan(spread * Mathf.Deg2Rad);
            Vector3 direction = Quaternion.LookRotation(aimRay.direction) * new Vector3(offset.x, offset.y, 1f);
            return new Ray(aimRay.origin, direction.normalized);
        }

        private void HandleShootableHit(Ray aimRay, ShootableHit shot)
        {
            shot.Target.ApplyHit(shot, new DamageInfo(ShotDamage, shot.Point, aimRay.direction, Owner));

            if (impactPrefab != null)
                Instantiate(impactPrefab, shot.Point, Quaternion.LookRotation(shot.Normal));
        }

        private void HandleHit(Ray aimRay, RaycastHit hit)
        {
            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            damageable?.TakeDamage(new DamageInfo(ShotDamage, hit.point, aimRay.direction, Owner));

            if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                hit.rigidbody.AddForceAtPosition(aimRay.direction * impactForce, hit.point, ForceMode.Impulse);

            if (impactPrefab != null)
                Instantiate(impactPrefab, hit.point, Quaternion.LookRotation(hit.normal));

            BulletHole.TrySpawn(bulletHolePrefab, hit);
        }

        private void PlayAnimation(int stateHash)
        {
            if (animator != null && animator.isActiveAndEnabled)
                animator.Play(stateHash, 0, 0f);
        }

        private void EnterWorldState()
        {
            if (animator != null)
            {
                animator.Rebind();
                animator.Update(0f);
                animator.enabled = false;
            }

            worldCollider.enabled = true;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
        }

        private void SetLayer(int layer)
        {
            foreach (Transform child in GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = layer;
        }
    }
}
