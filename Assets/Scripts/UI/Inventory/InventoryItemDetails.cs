using RUSH.Items.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace RUSH.UI.Inventory
{
    public sealed class InventoryItemDetails : MonoBehaviour
    {
        [SerializeField] private GameObject emptyPrompt;
        [SerializeField] private GameObject content;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text itemName;
        [SerializeField] private TMP_Text description;
        [SerializeField] private TMP_Text quantity;
        [SerializeField] private TMP_Text feedback;
        [SerializeField] private Button useButton;
        [SerializeField] private Button dropButton;

        public void Bind(UnityAction use, UnityAction drop)
        {
            useButton.onClick.AddListener(use);
            dropButton.onClick.AddListener(drop);
        }

        public void Show(InventoryItem item, Sprite sprite)
        {
            emptyPrompt.SetActive(item == null);
            content.SetActive(item != null);
            if (item == null)
                return;

            itemName.text = item.Definition.DisplayName;
            description.text = item.Definition.Description;
            icon.sprite = sprite;
            icon.enabled = sprite != null;
            quantity.text = item.Count > 1 ? $"×{item.Count}" : string.Empty;
            useButton.gameObject.SetActive(item.Definition.IsUsable);
        }

        public void SetFeedback(string message)
        {
            feedback.text = message;
        }
    }
}
