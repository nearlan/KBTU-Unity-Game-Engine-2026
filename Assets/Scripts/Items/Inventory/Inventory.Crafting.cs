using System;
using System.Collections.Generic;
using RUSH.Items.Crafting;
using RUSH.Items.Definitions;
using UnityEngine;

namespace RUSH.Items.Inventory
{
    public partial class Inventory
    {
        public long CountCraftingMaterial(ItemDefinition definition)
        {
            long count = 0;
            foreach (InventoryItem item in ItemList)
            {
                if (item.Instance != null)
                    continue;
                if (item.Definition == definition)
                    count += item.Count;
                else if (item.Definition is JunkItemDefinition junk)
                {
                    foreach (ItemStack component in junk.Components)
                    {
                        if (!component.IsEmpty && component.Definition == definition)
                            count += (long)component.Count * item.Count;
                    }
                }
            }

            return count;
        }

        internal CraftingStatus ExchangeForCrafting(CraftingRecipe recipe, bool commit)
        {
            CraftingStatus status = CraftingPlan.TryCreate(recipe, ItemList, out CraftingPlan plan);
            if (status != CraftingStatus.Ready)
                return status;

            var grid = (InventoryItem[])Cells.Clone();
            var updatedCounts = new Dictionary<InventoryItem, int>();
            var newItems = new List<InventoryItem>();
            foreach (var removal in plan.Removed)
            {
                int count = removal.Key.Count - removal.Value;
                updatedCounts.Add(removal.Key, count);
                if (count == 0)
                    Occupy(grid, removal.Key, null);
            }

            foreach (var output in plan.Outputs)
            {
                ItemDefinition definition = output.Key;
                long left = FillExistingStacks(definition, output.Value, updatedCounts);
                while (left > 0)
                {
                    if (!TryFindSpace(definition, grid, out Vector2Int position, out bool rotated))
                        return CraftingStatus.NoSpace;
                    int added = (int)Math.Min(left, definition.MaxStack);
                    var item = new InventoryItem(definition, added, null, position, rotated);
                    newItems.Add(item);
                    Occupy(grid, item, item);
                    left -= added;
                }
            }

            if (commit)
                CommitCraft(grid, updatedCounts, newItems);
            return CraftingStatus.Ready;
        }

        private long FillExistingStacks(ItemDefinition definition, long left, Dictionary<InventoryItem, int> updatedCounts)
        {
            foreach (InventoryItem item in ItemList)
            {
                if (left == 0)
                    break;
                if (item.Definition != definition || !item.IsStackable)
                    continue;
                int count = updatedCounts.TryGetValue(item, out int updated) ? updated : item.Count;
                if (count <= 0 || count >= definition.MaxStack)
                    continue;
                int added = (int)Math.Min(left, definition.MaxStack - count);
                updatedCounts[item] = count + added;
                left -= added;
            }
            return left;
        }

        private void CommitCraft(InventoryItem[] grid, Dictionary<InventoryItem, int> updatedCounts, List<InventoryItem> newItems)
        {
            foreach (var update in updatedCounts)
            {
                update.Key.Count = update.Value;
                if (update.Value == 0)
                    ItemList.Remove(update.Key);
            }

            ItemList.AddRange(newItems);
            cells = grid;
            Changed?.Invoke();
        }
    }
}
