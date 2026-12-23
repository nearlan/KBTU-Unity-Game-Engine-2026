using RUSH.Items;
using RUSH.Items.Definitions;
using RUSH.Items.Inventory;
using RUSH.Players.Animation;
using RUSH.Weapons;
using UnityEngine;

namespace RUSH.Players.Interaction
{
    public enum AttachmentStatus
    {
        Ready,
        Unsupported,
        NoWeapon,
        AlreadyInstalled,
        Reloading,
        NoSpace
    }

    [DisallowMultipleComponent]
    public sealed class PlayerWeaponCustomizer : MonoBehaviour
    {
        [SerializeField] private Inventory backpack;
        [SerializeField] private PlayerWeaponHandler weapons;
        [SerializeField] private PlayerArms arms;
        [SerializeField] private Vector3 surplusOffset = new(0f, 1f, 0.6f);

        public AttachmentStatus Check(InventoryItem item, Weapon weapon)
        {
            if (item?.Definition is not WeaponAttachmentDefinition attachment || weapon == null
                || !weapon.Attachments.CanInstall(attachment))
                return AttachmentStatus.Unsupported;

            if (weapon.Attachments.Get(attachment.Slot) == attachment)
                return AttachmentStatus.AlreadyInstalled;

            return IsReloading(weapon) ? AttachmentStatus.Reloading : AttachmentStatus.Ready;
        }

        public AttachmentStatus Attach(Inventory source, InventoryItem item, out Weapon weapon)
        {
            weapon = null;
            if (item?.Definition is not WeaponAttachmentDefinition attachment)
                return AttachmentStatus.Unsupported;

            weapon = FindWeapon(attachment);
            return weapon != null ? Attach(source, item, weapon) : AttachmentStatus.NoWeapon;
        }

        public AttachmentStatus Attach(Inventory source, InventoryItem item, Weapon weapon)
        {
            AttachmentStatus status = Check(item, weapon);
            if (status != AttachmentStatus.Ready)
                return status;

            var attachment = (WeaponAttachmentDefinition)item.Definition;
            WeaponAttachmentDefinition previous = weapon.Attachments.Get(attachment.Slot);
            Vector2Int position = item.Position;
            bool rotated = item.Rotated;
            if (previous != null && !source.CanPlace(previous.GetSize(rotated), position, item))
                return AttachmentStatus.NoSpace;

            if (!source.Remove(item))
                return AttachmentStatus.Unsupported;

            weapon.Attachments.Install(attachment);
            if (previous != null)
                source.TryAddAt(previous, null, position, rotated);

            ReturnSurplus(weapon);
            arms.PlayClip(attachment.AttachClip);
            return AttachmentStatus.Ready;
        }

        public AttachmentStatus Detach(Weapon weapon, AttachmentSlot slot)
        {
            WeaponAttachmentDefinition attachment = weapon != null ? weapon.Attachments.Get(slot) : null;
            if (attachment == null)
                return AttachmentStatus.Unsupported;

            if (IsReloading(weapon))
                return AttachmentStatus.Reloading;

            if (backpack.Add(attachment, 1) > 0)
                return AttachmentStatus.NoSpace;

            weapon.Attachments.Uninstall(slot);
            ReturnSurplus(weapon);
            arms.PlayClip(attachment.DetachClip);
            return AttachmentStatus.Ready;
        }

        private bool IsReloading(Weapon weapon) => weapon == weapons.CurrentWeapon && weapons.IsReloading;

        private Weapon FindWeapon(WeaponAttachmentDefinition attachment)
        {
            Weapon current = weapons.CurrentWeapon;
            if (current != null && current.Attachments.CanInstall(attachment))
                return current;

            Weapon result = null;
            foreach (Inventory source in new[] { weapons.Hands, backpack })
            {
                foreach (InventoryItem item in source.Items)
                {
                    if (item.Instance is not Weapon weapon || !weapon.Attachments.CanInstall(attachment))
                        continue;

                    if (weapon.Attachments.Get(attachment.Slot) == null)
                        return weapon;

                    if (result == null)
                        result = weapon;
                }
            }

            return result;
        }

        private void ReturnSurplus(Weapon weapon)
        {
            int surplus = weapon.TakeSurplusRounds();
            if (surplus <= 0 || weapon.AmmoType == null)
                return;

            int left = backpack.Add(weapon.AmmoType, surplus);
            if (left > 0)
                ItemPickup.Spawn(new ItemStack(weapon.AmmoType, left), transform.TransformPoint(surplusOffset),
                    transform.rotation, Vector3.zero);
        }
    }
}
