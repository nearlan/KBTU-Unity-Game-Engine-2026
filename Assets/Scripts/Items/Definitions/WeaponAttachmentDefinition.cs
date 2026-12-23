using System;
using RUSH.Weapons.Attachments;
using UnityEngine;

namespace RUSH.Items.Definitions
{
    public enum AttachmentSlot
    {
        Muzzle,
        Optic,
        Magazine,
        Laser
    }

    [CreateAssetMenu(menuName = "RUSH/Items/Weapon Attachment", fileName = "Attachment")]
    public sealed class WeaponAttachmentDefinition : ItemDefinition
    {
        [Serializable]
        public struct Fit
        {
            [SerializeField] private WeaponItemDefinition weapon;
            [SerializeField, Min(0.1f)] private float scale;
            [SerializeField] private AudioClip fireClip;

            public WeaponItemDefinition Weapon => weapon;
            public float Scale => scale;
            public AudioClip FireClip => fireClip;
        }

        [Header("Attachment")]
        [SerializeField] private AttachmentSlot slot;
        [SerializeField] private AttachmentView view;
        [SerializeField] private Fit[] fits = Array.Empty<Fit>();
        [SerializeField] private AudioClip attachClip;
        [SerializeField] private AudioClip detachClip;

        [Header("Modifiers")]
        [SerializeField, Min(0f)] private float damageMultiplier = 1f;
        [SerializeField, Min(0f)] private float spreadMultiplier = 1f;
        [SerializeField, Min(0f)] private float recoilMultiplier = 1f;
        [SerializeField, Min(0f)] private float hipRecoilMultiplier = 1f;
        [SerializeField, Min(0)] private int extraRounds;

        [Header("Muzzle")]
        [SerializeField] private bool hidesMuzzleFlash;
        [SerializeField, Min(0f)] private float muzzleLength;

        [Header("Optic")]
        [SerializeField, Min(0f)] private float opticHeight;
        [SerializeField, Range(5f, 120f)] private float aimFieldOfView = 50f;
        [SerializeField, Range(5f, 120f)] private float armsFieldOfView = 60f;

        public AttachmentSlot Slot => slot;
        public AttachmentView View => view;
        public AudioClip AttachClip => attachClip;
        public AudioClip DetachClip => detachClip;
        public float DamageMultiplier => damageMultiplier;
        public float SpreadMultiplier => spreadMultiplier;
        public float RecoilMultiplier => recoilMultiplier;
        public float HipRecoilMultiplier => hipRecoilMultiplier;
        public int ExtraRounds => extraRounds;
        public bool HidesMuzzleFlash => hidesMuzzleFlash;
        public float MuzzleLength => muzzleLength;
        public float OpticHeight => opticHeight;
        public float AimFieldOfView => aimFieldOfView;
        public float ArmsFieldOfView => armsFieldOfView;

        public bool TryGetFit(WeaponItemDefinition weapon, out Fit result)
        {
            foreach (Fit fit in fits)
            {
                if (weapon == null || fit.Weapon != weapon)
                    continue;

                result = fit;
                return true;
            }

            result = default;
            return false;
        }
    }
}
