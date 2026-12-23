using RUSH.Core.Combat;
using RUSH.Items.Definitions;
using RUSH.Items.Inventory;
using RUSH.Players.Interaction;
using RUSH.Players.Movement;
using RUSH.Weapons;
using ItemInventory = RUSH.Items.Inventory.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace RUSH.UI.Inventory
{
    [RequireComponent(typeof(CanvasGroup))]
    public class InventoryWindow : MonoBehaviour
    {
        [SerializeField] private Entity owner;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private ItemInventory inventory;
        [SerializeField] private PlayerItemActions itemActions;
        [SerializeField] private PlayerWeaponHandler weaponHandler;
        [SerializeField] private PlayerLook look;
        [SerializeField] private PlayerWeaponCustomizer customizer;

        [Header("View")]
        [SerializeField] private RectTransform panel;
        [SerializeField] private InventoryGridView backpackGrid;
        [SerializeField] private InventoryGridView[] handGrids;
        [SerializeField] private InventoryItemView dragGhost;
        [SerializeField] private InventoryItemDetails details;
        [SerializeField, Range(0f, 1f)] private float draggedAlpha = 0.35f;
        [SerializeField, Range(0f, 1f)] private float ghostAlpha = 0.85f;
        [SerializeField, Min(0f)] private float fadeSpeed = 12f;

        private CanvasGroup canvasGroup;
        private Vector2 pointer;
        private bool dirty = true;
        private int shownAmmunition;
        private InventoryItem hoveredItem;
        private ItemInventory inspectedInventory;
        private InventoryItem inspectedItem;

        private readonly InventoryDrag drag = new();

        public bool IsOpen { get; private set; }

        private ItemInventory Hands => weaponHandler.Hands;
        private RectTransform Rect => (RectTransform)transform;

        private void Awake()
        {
            canvasGroup = GetComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            canvasGroup.interactable = false;
            canvasGroup.blocksRaycasts = false;

            backpackGrid.Bind(this);
            foreach (InventoryGridView grid in handGrids)
                grid.Bind(this);
            if (details != null)
                details.Bind(UseInspectedItem, DropInspectedItem, DetachFromInspected);

            if (dragGhost != null)
            {
                dragGhost.GetComponent<CanvasGroup>().blocksRaycasts = false;
                dragGhost.gameObject.SetActive(false);
            }
        }

        private void OnEnable()
        {
            inventory.Changed += MarkDirty;
            Hands.Changed += MarkDirty;
            weaponHandler.SelectionChanged += MarkDirty;
            owner.Died += HandleOwnerDied;
            MarkDirty();
        }

        private void OnDisable()
        {
            inventory.Changed -= MarkDirty;
            Hands.Changed -= MarkDirty;
            weaponHandler.SelectionChanged -= MarkDirty;
            owner.Died -= HandleOwnerDied;
            SetOpen(false);
        }

        private void Update()
        {
            if (input.InventoryPressed && !owner.IsDead)
                SetOpen(!IsOpen);

            float target = IsOpen ? 1f : 0f;
            canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, target, fadeSpeed * Time.unscaledDeltaTime);

            if (!IsOpen)
                return;

            if (Pointer.current != null)
                pointer = Pointer.current.position.ReadValue();

            UpdateHover();

            if (drag.Active)
            {
                if (input.RotateItemPressed && drag.Rotate())
                    ShowGhost();

                UpdateDragPreview();
                MoveGhost();
            }
            else if (input.InteractPressed)
            {
                if (TryGetHovered(out InventoryGridView grid, out Vector2Int cell))
                    UseAt(grid, cell);
                else
                    UseInspectedItem();
            }

            int ammunition = HandsAmmunition();
            if (ammunition != shownAmmunition)
            {
                shownAmmunition = ammunition;
                dirty = true;
            }

            if (dirty)
                Refresh();
        }

        public void SetOpen(bool open)
        {
            if (open == IsOpen || (open && weaponHandler.InputBlocked))
                return;

            IsOpen = open;
            canvasGroup.interactable = open;
            canvasGroup.blocksRaycasts = open;
            look.InputBlocked = open;
            weaponHandler.InputBlocked = open;

            if (!open)
            {
                CancelDrag();
                Inspect(null, null);
            }

            hoveredItem = null;
            Refresh();
        }

        public void HandleClick(InventoryGridView grid, PointerEventData eventData)
        {
            if (!IsOpen || drag.Active || (eventData.button != PointerEventData.InputButton.Left &&
                                           eventData.button != PointerEventData.InputButton.Right))
                return;

            ItemInventory source = InventoryOf(grid);
            InventoryItem item = source.GetAt(ToInventoryCell(grid, grid.ScreenToCell(eventData.position)));
            Inspect(source, item);
        }

        public void HandleBeginDrag(InventoryGridView grid, PointerEventData eventData)
        {
            if (!IsOpen || drag.Active || eventData.button != PointerEventData.InputButton.Left)
                return;

            ItemInventory source = InventoryOf(grid);
            Vector2Int cell = ToInventoryCell(grid, grid.ScreenToCell(eventData.pressPosition));
            InventoryItem item = source.GetAt(cell);
            if (item == null)
                return;

            Inspect(null, null);
            drag.Begin(source, item, cell);
            pointer = eventData.position;
            ShowGhost();
            dirty = true;
        }

        public void HandleDrag(PointerEventData eventData)
        {
            if (drag.Active)
                pointer = eventData.position;
        }

        public void HandleEndDrag(PointerEventData eventData)
        {
            if (!drag.Active)
                return;

            pointer = eventData.position;
            InventoryGridView grid = GridAt(pointer);
            if (grid != null)
            {
                Vector2Int cell = ToInventoryCell(grid, grid.ScreenToCell(pointer));
                if (TryGetAttachTarget(grid, cell, out InventoryItem target))
                {
                    AttachmentStatus status = customizer.Attach(drag.Source, drag.Item, (Weapon)target.Instance);
                    Inspect(InventoryOf(grid), target);
                    details?.SetFeedback(StatusMessage(status));
                }
                else
                {
                    drag.Drop(InventoryOf(grid), cell);
                }
            }
            else if (!RectTransformUtility.RectangleContainsScreenPoint(panel, pointer, null))
            {
                weaponHandler.DropItem(drag.Source, drag.Item);
            }

            CancelDrag();
        }

        private void UseAt(InventoryGridView grid, Vector2Int cell)
        {
            ItemInventory source = InventoryOf(grid);
            InventoryItem item = source.GetAt(ToInventoryCell(grid, cell));
            if (item == null)
                return;

            if (CanUse(item))
                UseItem(source, item);
            else if (source == Hands)
                weaponHandler.Select(item);
            else
                weaponHandler.MoveToHands(source, item);
        }

        private void Inspect(ItemInventory source, InventoryItem item)
        {
            inspectedInventory = item != null ? source : null;
            inspectedItem = item;
            details?.SetFeedback(string.Empty);
            dirty = true;
        }

        private bool CanActOnInspectedItem => IsOpen && !drag.Active && inspectedInventory != null &&
            inspectedInventory.Contains(inspectedItem);

        private void UseInspectedItem()
        {
            if (CanActOnInspectedItem && CanUse(inspectedItem))
                UseItem(inspectedInventory, inspectedItem);
        }

        private static bool CanUse(InventoryItem item)
        {
            return item.Definition.IsUsable || item.Definition is WeaponAttachmentDefinition;
        }

        private bool TryGetAttachTarget(InventoryGridView grid, Vector2Int cell, out InventoryItem target)
        {
            target = InventoryOf(grid).GetAt(cell);
            return target?.Instance is Weapon && drag.Item.Definition is WeaponAttachmentDefinition;
        }

        private void AttachItem(ItemInventory source, InventoryItem item)
        {
            AttachmentStatus status = customizer.Attach(source, item, out Weapon weapon);
            if (status == AttachmentStatus.Ready)
                InspectWeapon(weapon);
            else
                Inspect(source, item);
            details?.SetFeedback(StatusMessage(status));
        }

        private void InspectWeapon(Weapon weapon)
        {
            foreach (ItemInventory source in new[] { Hands, inventory })
            {
                foreach (InventoryItem item in source.Items)
                {
                    if (item.Instance != weapon)
                        continue;

                    Inspect(source, item);
                    return;
                }
            }
        }

        private void DetachFromInspected(AttachmentSlot slot)
        {
            if (!CanActOnInspectedItem || inspectedItem.Instance is not Weapon weapon)
                return;

            AttachmentStatus status = customizer.Detach(weapon, slot);
            details?.SetFeedback(status == AttachmentStatus.Ready ? "Снято" : StatusMessage(status));
            dirty = true;
        }

        private static string StatusMessage(AttachmentStatus status)
        {
            return status switch
            {
                AttachmentStatus.Ready => "Установлено",
                AttachmentStatus.NoWeapon => "Нет подходящего оружия",
                AttachmentStatus.AlreadyInstalled => "Уже установлено",
                AttachmentStatus.Reloading => "Дождитесь перезарядки",
                AttachmentStatus.NoSpace => "В рюкзаке нет места",
                _ => "Не подходит к этому оружию"
            };
        }

        private void UseItem(ItemInventory source, InventoryItem item)
        {
            if (item.Definition is WeaponAttachmentDefinition)
            {
                AttachItem(source, item);
                return;
            }

            bool used = itemActions.Use(source, item);
            if (item != inspectedItem)
                return;

            string message = string.Empty;
            if (!used)
                message = item.Definition is HealingItemDefinition && owner.CurrentHealth >= owner.MaxHealth
                    ? "Здоровье уже полное"
                    : "Предмет нельзя использовать";
            details?.SetFeedback(message);
        }

        private void DropInspectedItem()
        {
            if (CanActOnInspectedItem && !weaponHandler.DropItem(inspectedInventory, inspectedItem))
                details?.SetFeedback("Предмет нельзя выбросить");
        }

        private void UpdateDragPreview()
        {
            ClearPreviews();
            InventoryGridView grid = GridAt(pointer);
            if (grid == null)
                return;

            Vector2Int cell = ToInventoryCell(grid, grid.ScreenToCell(pointer));
            if (TryGetAttachTarget(grid, cell, out InventoryItem target))
            {
                bool valid = customizer.Check(drag.Item, (Weapon)target.Instance) == AttachmentStatus.Ready;
                grid.ShowPreview(target.Position - new Vector2Int(0, grid.RowOffset), target.Size, valid);
                return;
            }

            var preview = drag.Evaluate(InventoryOf(grid), cell);
            grid.ShowPreview(preview.Position - new Vector2Int(0, grid.RowOffset), preview.Size, preview.Valid);
        }

        private void ClearPreviews()
        {
            backpackGrid.ClearPreview();
            foreach (InventoryGridView grid in handGrids)
                grid.ClearPreview();
        }

        private void ShowGhost()
        {
            if (dragGhost == null)
                return;

            RectTransform rect = dragGhost.Rect;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = backpackGrid.CellSizeFor(drag.Item.Definition.GetSize(drag.Rotated));
            dragGhost.gameObject.SetActive(true);
            dragGhost.transform.SetAsLastSibling();
            dragGhost.Show(IconOf(drag.Item), string.Empty, drag.Rotated, false, false, ghostAlpha);
            MoveGhost();
        }

        private void MoveGhost()
        {
            if (dragGhost == null || !dragGhost.gameObject.activeSelf)
                return;

            RectTransformUtility.ScreenPointToLocalPointInRectangle(Rect, pointer, null, out Vector2 local);
            float step = backpackGrid.CellStep;
            float half = backpackGrid.CellSize * 0.5f;
            dragGhost.Rect.anchoredPosition = local + new Vector2(-(drag.Grab.x * step + half), drag.Grab.y * step + half);
        }

        private void CancelDrag()
        {
            drag.Clear();

            if (dragGhost != null)
                dragGhost.gameObject.SetActive(false);

            ClearPreviews();
            dirty = true;
        }

        private void UpdateHover()
        {
            InventoryItem current = null;
            if (!drag.Active && TryGetHovered(out InventoryGridView grid, out Vector2Int cell))
                current = InventoryOf(grid).GetAt(ToInventoryCell(grid, cell));

            if (current == hoveredItem)
                return;

            hoveredItem = current;
            dirty = true;
        }

        private bool TryGetHovered(out InventoryGridView grid, out Vector2Int cell)
        {
            grid = GridAt(pointer);
            cell = grid != null ? grid.ScreenToCell(pointer) : default;
            return grid != null;
        }

        private InventoryGridView GridAt(Vector2 screenPoint)
        {
            if (backpackGrid.Contains(screenPoint))
                return backpackGrid;

            foreach (InventoryGridView grid in handGrids)
            {
                if (grid.Contains(screenPoint))
                    return grid;
            }

            return null;
        }

        private ItemInventory InventoryOf(InventoryGridView grid)
        {
            return grid.Kind == InventoryGridKind.Hands ? Hands : inventory;
        }

        private static Vector2Int ToInventoryCell(InventoryGridView grid, Vector2Int cell)
        {
            return cell + new Vector2Int(0, grid.RowOffset);
        }

        private void Refresh()
        {
            if (inspectedItem != null && !inspectedInventory.Contains(inspectedItem))
                Inspect(null, null);

            if (details != null)
                details.Show(inspectedItem, inspectedItem != null ? IconOf(inspectedItem) : null);
            dirty = false;

            RefreshGrid(backpackGrid, inventory);
            foreach (InventoryGridView grid in handGrids)
                RefreshGrid(grid, Hands);
        }

        private void RefreshGrid(InventoryGridView grid, ItemInventory source)
        {
            grid.BeginItems();
            foreach (InventoryItem item in source.Items)
            {
                if (grid.Kind == InventoryGridKind.Hands && item.Position.y != grid.RowOffset)
                    continue;

                AddItemView(grid, item, item.Position - new Vector2Int(0, grid.RowOffset));
            }

            grid.EndItems();
        }

        private void AddItemView(InventoryGridView grid, InventoryItem item, Vector2Int position)
        {
            float alpha = item == drag.Item ? draggedAlpha : 1f;
            bool selected = item == weaponHandler.SelectedItem;
            grid.AddItem(IconOf(item), position, item.Size, item.Rotated, LabelFor(item), item == hoveredItem, selected,
                alpha, item == inspectedItem);
        }

        private static Sprite IconOf(InventoryItem item)
        {
            if (item.Definition.Icon != null)
                return item.Definition.Icon;

            return item.Instance is Weapon weapon ? weapon.HudIcon : null;
        }

        private static string LabelFor(InventoryItem item)
        {
            if (item.Instance is Weapon weapon)
                return $"{weapon.Ammunition}/{weapon.MagazineSize}";

            return item.Definition.MaxStack > 1 ? item.Count.ToString() : string.Empty;
        }

        private int HandsAmmunition()
        {
            int total = 0;
            foreach (InventoryItem item in Hands.Items)
            {
                if (item.Instance is Weapon weapon)
                    total += weapon.Ammunition;
            }

            return total;
        }

        private void MarkDirty()
        {
            dirty = true;
        }

        private void HandleOwnerDied(Entity entity)
        {
            SetOpen(false);
        }
    }
}
