using RUSH.Items.Inventory;
using ItemInventory = RUSH.Items.Inventory.Inventory;
using UnityEngine;

namespace RUSH.UI.Inventory
{
    internal sealed class InventoryDrag
    {
        public ItemInventory Source { get; private set; }
        public InventoryItem Item { get; private set; }
        public bool Active => Item != null;
        public bool Rotated { get; private set; }
        public Vector2Int Grab { get; private set; }

        public void Begin(ItemInventory source, InventoryItem item, Vector2Int cell)
        {
            Source = source;
            Item = item;
            Rotated = item.Rotated;
            Grab = cell - item.Position;
        }

        public void Clear()
        {
            Source = null;
            Item = null;
        }

        public bool Rotate()
        {
            Vector2Int size = Item.Definition.Size;
            if (size.x == size.y)
                return false;

            Rotated = !Rotated;
            Grab = ClampGrab(new Vector2Int(Grab.y, Grab.x), Item.Definition.GetSize(Rotated));
            return true;
        }

        public (Vector2Int Position, Vector2Int Size, bool Valid, InventoryItem MergeTarget) Evaluate(
            ItemInventory target, Vector2Int cell)
        {
            InventoryItem occupant = target.GetAt(cell);
            if (Item.CanMergeInto(occupant))
                return (occupant.Position, occupant.Size, true, occupant);

            bool rotated = target.AllowRotation && Rotated;
            Vector2Int size = Item.Definition.GetSize(rotated);
            Vector2Int grab = rotated == Rotated ? Grab : new Vector2Int(Grab.y, Grab.x);
            Vector2Int position = cell - ClampGrab(grab, size);
            bool valid = target.CanPlace(size, position, target == Source ? Item : null);
            return (position, size, valid, null);
        }

        public void Drop(ItemInventory target, Vector2Int cell)
        {
            var placement = Evaluate(target, cell);
            if (placement.MergeTarget != null)
                ItemInventory.TryMerge(Source, Item, target, placement.MergeTarget);
            else if (placement.Valid)
                ItemInventory.TryTransfer(Source, Item, target, placement.Position, target.AllowRotation && Rotated);
        }

        private static Vector2Int ClampGrab(Vector2Int grab, Vector2Int size)
        {
            return Vector2Int.Min(Vector2Int.Max(grab, Vector2Int.zero), size - Vector2Int.one);
        }
    }
}
