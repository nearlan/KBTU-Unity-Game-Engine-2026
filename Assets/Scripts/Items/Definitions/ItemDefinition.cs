using UnityEngine;

namespace RUSH.Items.Definitions
{
    [CreateAssetMenu(menuName = "RUSH/Items/Item", fileName = "Item")]
    public class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField, TextArea] private string description;
        [SerializeField] private Sprite icon;
        [SerializeField, Min(1)] private int maxStack = 1;
        [SerializeField] private Vector2Int size = Vector2Int.one;
        [SerializeField] private ItemPickup worldPrefab;

        [Header("Held view")]
        [SerializeField] private GameObject heldModel;
        [SerializeField] private Vector3 heldRotation;
        [SerializeField] private Vector3 heldOffset;
        [SerializeField] private AnimatorOverrideController heldController;

        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public int MaxStack => Mathf.Max(1, maxStack);
        public Vector2Int Size => Vector2Int.Max(size, Vector2Int.one);
        public ItemPickup WorldPrefab => worldPrefab;
        public GameObject HeldModel => heldModel != null ? heldModel : worldPrefab != null ? worldPrefab.gameObject : null;
        public Vector3 HeldRotation => heldRotation;
        public Vector3 HeldOffset => heldOffset;
        public AnimatorOverrideController HeldController => heldController;

        public virtual bool IsUsable => false;

        public Vector2Int GetSize(bool rotated) => rotated ? new Vector2Int(Size.y, Size.x) : Size;

        public virtual bool Use(GameObject user) => false;
    }
}
