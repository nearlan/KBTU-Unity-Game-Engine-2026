using System;
using RUSH.Items.Definitions;
using RUSH.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace RUSH.UI.Inventory
{
    public sealed class WeaponAttachmentsView : MonoBehaviour
    {
        [Serializable]
        private struct SlotView
        {
            public AttachmentSlot slot;
            public GameObject root;
            public Button button;
            public Image icon;
        }

        [SerializeField] private SlotView[] slots = Array.Empty<SlotView>();

        public void Bind(Action<AttachmentSlot> detach)
        {
            foreach (SlotView view in slots)
            {
                AttachmentSlot slot = view.slot;
                view.button.onClick.AddListener(() => detach(slot));
            }
        }

        public void Show(Weapon weapon)
        {
            gameObject.SetActive(weapon != null);
            if (weapon == null)
                return;

            foreach (SlotView view in slots)
            {
                WeaponAttachmentDefinition attachment = weapon.Attachments.Get(view.slot);
                view.root.SetActive(weapon.Attachments.Supports(view.slot));
                view.button.interactable = attachment != null;
                view.icon.sprite = attachment != null ? attachment.Icon : null;
                view.icon.enabled = view.icon.sprite != null;
            }
        }
    }
}
