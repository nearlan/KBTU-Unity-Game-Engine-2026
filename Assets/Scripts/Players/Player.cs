using RUSH.Core.Combat;
using RUSH.Players.Animation;
using RUSH.Players.Interaction;
using RUSH.Players.Movement;
using RUSH.Weapons;
using RUSH.Weapons.Attachments;
using UnityEngine;

namespace RUSH.Players
{
    [RequireComponent(typeof(PlayerMovement), typeof(PlayerLook), typeof(PlayerWeaponHandler))]
    public class Player : Entity
    {
        [SerializeField] private PlayerArms arms;

        private PlayerMovement movement;
        private PlayerLook look;
        private PlayerWeaponHandler weapons;

        protected override void Awake()
        {
            base.Awake();
            movement = GetComponent<PlayerMovement>();
            look = GetComponent<PlayerLook>();
            weapons = GetComponent<PlayerWeaponHandler>();
        }

        private void OnEnable()
        {
            weapons.Fired += HandleWeaponFired;
        }

        private void OnDisable()
        {
            weapons.Fired -= HandleWeaponFired;
        }

        private void Update()
        {
            bool isAiming = weapons.IsAiming;

            movement.IsAiming = isAiming;
            movement.SprintBlocked = isAiming || weapons.IsBusy || weapons.IsFiring;
            UpdateSight(isAiming);
            arms.UpdateLocomotion(movement.MoveAmount, movement.IsSprinting, isAiming);
        }

        private void UpdateSight(bool isAiming)
        {
            AimView? view = null;
            if (weapons.CurrentWeapon != null)
            {
                WeaponAttachments attachments = weapons.CurrentWeapon.Attachments;
                attachments.SetAiming(isAiming);
                if (attachments.TryGetAimView(out AimView optic))
                    view = optic;
            }

            look.SetAiming(isAiming, view);
        }

        private void HandleWeaponFired(Weapon weapon)
        {
            look.AddRecoil(weapon.EvaluateKick(weapons.IsAiming, movement.IsCrouching));
        }

        protected override void Die(DamageInfo killingBlow)
        {
            movement.enabled = false;
            look.enabled = false;
            weapons.enabled = false;
            enabled = false;
        }
    }
}
