using RUSH.Items.Definitions;
using RUSH.Weapons;
using UnityEngine;

namespace RUSH.Players.Animation
{
    [RequireComponent(typeof(Animator))]
    public class PlayerArms : MonoBehaviour
    {
        private static readonly int MovementParameter = Animator.StringToHash("Movement");
        private static readonly int AimingParameter = Animator.StringToHash("Aiming");
        private static readonly int AimParameter = Animator.StringToHash("Aim");
        private static readonly int RunningParameter = Animator.StringToHash("Running");

        private static readonly int FireState = Animator.StringToHash("Fire");
        private static readonly int FireEmptyState = Animator.StringToHash("Fire Empty");
        private static readonly int ReloadState = Animator.StringToHash("Reload");
        private static readonly int ReloadEmptyState = Animator.StringToHash("Reload Empty");
        private static readonly int ReloadInsertState = Animator.StringToHash("Reload Insert");
        private static readonly int ReloadCloseState = Animator.StringToHash("Reload Close");
        private static readonly int InspectState = Animator.StringToHash("Inspect");
        private static readonly int DefaultState = Animator.StringToHash("Default");
        private static readonly int UnholsterState = Animator.StringToHash("Unholster");
        private static readonly int ItemEquipState = Animator.StringToHash("Base Layer.Equip");
        private static readonly int ItemUseState = Animator.StringToHash("Base Layer.Use");
        private static readonly int ReboundState = Animator.StringToHash("Base Layer.Rebound");

        [SerializeField] private AudioSource audioSource;
        [SerializeField] private Renderer[] renderers;
        [SerializeField, Min(0f)] private float locomotionDamping = 0.15f;
        [SerializeField, Min(0f)] private float aimingDamping = 0.075f;
        [SerializeField, Min(0f)] private float fireTransition = 0.05f;
        [SerializeField, Min(0f)] private float reloadStageTransition = 0.06f;
        [SerializeField] private RuntimeAnimatorController itemController;
        [SerializeField] private HeldItemView heldItemView;
        [SerializeField] private TwoHandCarryPose carryPose = new();

        private Animator animator;
        private int overlayLayer;
        private int actionsLayer;
        private int holsterLayer;
        private bool holdingItem;
        private bool carrying;

        public Weapon Weapon { get; private set; }
        public TwoHandCarryPose CarryPose => carryPose;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            CacheLayers();
        }

        public void SetWeapon(Weapon weapon)
        {
            carrying = false;
            holdingItem = false;
            if (heldItemView != null)
                heldItemView.Clear();
            Weapon = weapon;
            SetVisible(weapon != null);

            if (weapon == null)
                return;

            animator.runtimeAnimatorController = weapon.ArmsController;
            animator.Rebind();
            CacheLayers();
        }

        public void BeginCarry()
        {
            SetWeapon(null);
            carrying = true;
            carryPose.Begin(animator);
            SetVisible(true);
        }

        public void SetItem(ItemDefinition item)
        {
            carrying = false;
            Weapon = null;
            holdingItem = itemController != null && heldItemView != null && heldItemView.Show(item);
            SetVisible(holdingItem);
            if (!holdingItem)
                return;

            animator.runtimeAnimatorController = item.HeldController != null ? item.HeldController : itemController;
            animator.Rebind();
            animator.Play(ItemEquipState, 0, 0f);
        }

        public bool PlayItemUse()
        {
            if (!holdingItem)
                return false;
            animator.CrossFadeInFixedTime(ItemUseState, .07f, 0, 0f);
            return true;
        }

        // Called by the tab opening and hammer swing animation events.
        private void OnItemSound(AudioClip clip) => PlayClip(clip);

        public void PlayRebound(AudioClip clip)
        {
            PlayClip(clip);
            animator.CrossFadeInFixedTime(ReboundState, .035f, 0, 0f);
        }

        public void UpdateLocomotion(float movement, bool running, bool aiming)
        {
            if (carrying)
            {
                carryPose.UpdateMovement(movement, running);
                return;
            }

            if (Weapon == null && !holdingItem)
                return;

            float deltaTime = Time.deltaTime;
            animator.SetFloat(MovementParameter, movement, locomotionDamping, deltaTime);
            animator.SetBool(RunningParameter, running);
            if (holdingItem)
                return;
            animator.SetFloat(AimingParameter, aiming ? 1f : 0f, aimingDamping, deltaTime);
            animator.SetBool(AimParameter, aiming);
        }

        public void PlayFire() => animator.CrossFade(FireState, fireTransition, overlayLayer, 0f);

        public void PlayFireEmpty() => animator.CrossFade(FireEmptyState, fireTransition, overlayLayer, 0f);

        public void PlayReload(bool empty) => animator.Play(empty ? ReloadEmptyState : ReloadState, actionsLayer, 0f);

        public void PlayReloadInsert() => animator.CrossFadeInFixedTime(ReloadInsertState, reloadStageTransition, actionsLayer, 0f);

        public void PlayReloadClose() => animator.CrossFadeInFixedTime(ReloadCloseState, reloadStageTransition, actionsLayer, 0f);

        public void PlayInspect() => animator.Play(InspectState, actionsLayer, 0f);

        public void StopActions() => animator.Play(DefaultState, actionsLayer, 0f);

        public void CompleteUnholster() => animator.Play(UnholsterState, holsterLayer, 1f);

        public void PlayWeaponSound(WeaponSoundType type)
        {
            if (Weapon != null)
                PlayClip(Weapon.Sounds.Get(type));
        }

        public void PlayClip(AudioClip clip, float volume = 1f)
        {
            if (clip != null)
                audioSource.PlayOneShot(clip, volume);
        }

        private void SetVisible(bool visible)
        {
            foreach (Renderer target in renderers)
                target.enabled = visible;
        }

        private void CacheLayers()
        {
            overlayLayer = animator.GetLayerIndex("Layer Overlay");
            actionsLayer = animator.GetLayerIndex("Layer Actions");
            holsterLayer = animator.GetLayerIndex("Layer Holster");
        }
    }
}
