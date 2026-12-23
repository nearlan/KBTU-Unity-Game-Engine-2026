using System;
using RUSH.Items.Definitions;
using UnityEngine;

namespace RUSH.Weapons.Attachments
{
    [DisallowMultipleComponent]
    public sealed class WeaponAttachments : MonoBehaviour
    {
        [Serializable]
        private struct Mount
        {
            public AttachmentSlot slot;
            public Transform socket;
            public GameObject defaultPart;
            public float sightHeight;
        }

        private struct Installed
        {
            public WeaponAttachmentDefinition Definition;
            public WeaponAttachmentDefinition.Fit Fit;
            public AttachmentView View;
        }

        private static readonly int SlotCount = Enum.GetValues(typeof(AttachmentSlot)).Length;

        [SerializeField] private Mount[] mounts = Array.Empty<Mount>();
        [SerializeField] private Transform muzzleFlash;

        private readonly Installed[] installed = new Installed[SlotCount];
        private Weapon weapon;
        private Vector3 muzzleFlashPosition;
        private bool isHeld;

        private Weapon Weapon => weapon != null ? weapon : weapon = GetComponent<Weapon>();

        public float DamageMultiplier => Multiply(definition => definition.DamageMultiplier);
        public float SpreadMultiplier => Multiply(definition => definition.SpreadMultiplier);
        public bool HidesMuzzleFlash => Get(AttachmentSlot.Muzzle) is { HidesMuzzleFlash: true };
        public AudioClip FireClip => installed[(int)AttachmentSlot.Muzzle].Fit.FireClip;

        public int ExtraRounds
        {
            get
            {
                WeaponAttachmentDefinition magazine = Get(AttachmentSlot.Magazine);
                return magazine != null ? magazine.ExtraRounds : 0;
            }
        }

        private void Awake()
        {
            if (muzzleFlash != null)
                muzzleFlashPosition = muzzleFlash.localPosition;
        }

        public WeaponAttachmentDefinition Get(AttachmentSlot slot) => installed[(int)slot].Definition;

        public bool Supports(AttachmentSlot slot) => TryGetMount(slot, out _);

        public bool CanInstall(WeaponAttachmentDefinition definition)
        {
            return definition != null && definition.View != null && Supports(definition.Slot)
                   && definition.TryGetFit(Weapon.ItemDefinition, out _);
        }

        public float RecoilMultiplier(bool aiming)
        {
            float result = Multiply(definition => definition.RecoilMultiplier);
            return aiming ? result : result * Multiply(definition => definition.HipRecoilMultiplier);
        }

        public bool TryGetAimView(out AimView view)
        {
            Installed optic = installed[(int)AttachmentSlot.Optic];
            if (optic.Definition == null || !TryGetMount(AttachmentSlot.Optic, out Mount mount))
            {
                view = default;
                return false;
            }

            view = new AimView(optic.Definition.AimFieldOfView, optic.Definition.ArmsFieldOfView,
                optic.Definition.OpticHeight * optic.Fit.Scale - mount.sightHeight);
            return true;
        }

        public bool Install(WeaponAttachmentDefinition definition)
        {
            if (!CanInstall(definition) || !TryGetMount(definition.Slot, out Mount mount)
                || !definition.TryGetFit(Weapon.ItemDefinition, out WeaponAttachmentDefinition.Fit fit))
                return false;

            Uninstall(definition.Slot);

            AttachmentView view = Instantiate(definition.View, mount.socket, false);
            view.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            view.transform.localScale = Vector3.one * fit.Scale;
            foreach (Transform child in view.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = gameObject.layer;

            installed[(int)definition.Slot] = new Installed { Definition = definition, Fit = fit, View = view };
            view.SetHeld(isHeld);

            if (mount.defaultPart != null)
                mount.defaultPart.SetActive(false);
            if (definition.Slot == AttachmentSlot.Muzzle && muzzleFlash != null)
                muzzleFlash.position += mount.socket.forward * (definition.MuzzleLength * fit.Scale);
            return true;
        }

        public WeaponAttachmentDefinition Uninstall(AttachmentSlot slot)
        {
            Installed current = installed[(int)slot];
            if (current.Definition == null)
                return null;

            installed[(int)slot] = default;
            current.View.gameObject.SetActive(false);
            Destroy(current.View.gameObject);

            if (TryGetMount(slot, out Mount mount) && mount.defaultPart != null)
                mount.defaultPart.SetActive(true);
            if (slot == AttachmentSlot.Muzzle && muzzleFlash != null)
                muzzleFlash.localPosition = muzzleFlashPosition;
            return current.Definition;
        }

        public void SetHeld(bool held)
        {
            isHeld = held;
            foreach (Installed item in installed)
            {
                if (item.View != null)
                    item.View.SetHeld(held);
            }
        }

        public void SetAiming(bool aiming)
        {
            AttachmentView optic = installed[(int)AttachmentSlot.Optic].View;
            if (optic != null)
                optic.SetAiming(aiming);
        }

        private float Multiply(Func<WeaponAttachmentDefinition, float> modifier)
        {
            float result = 1f;
            foreach (Installed item in installed)
            {
                if (item.Definition != null)
                    result *= modifier(item.Definition);
            }

            return result;
        }

        private bool TryGetMount(AttachmentSlot slot, out Mount result)
        {
            foreach (Mount mount in mounts)
            {
                if (mount.slot != slot || mount.socket == null)
                    continue;

                result = mount;
                return true;
            }

            result = default;
            return false;
        }
    }
}
