using System;
using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Items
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

        internal CraftingStatus ExchangeForCrafting(IReadOnlyList<ItemStack> ingredients, ItemStack result, bool commit)
        {
            if (result.IsEmpty || ingredients.Count == 0)
                return CraftingStatus.InvalidRecipe;

            var remaining = new Dictionary<ItemDefinition, long>();
            foreach (ItemStack ingredient in ingredients)
            {
                if (ingredient.IsEmpty || ingredient.Definition is JunkItemDefinition)
                    return CraftingStatus.InvalidRecipe;
                AddQuantity(remaining, ingredient.Definition, ingredient.Count);
            }

            var removed = new Dictionary<InventoryItem, int>();
            for (int i = ItemList.Count - 1; i >= 0; i--)
            {
                InventoryItem item = ItemList[i];
                if (item.Instance != null || !remaining.TryGetValue(item.Definition, out long needed) || needed <= 0)
                    continue;
                int take = (int)Math.Min(needed, item.Count);
                remaining[item.Definition] -= take;
                removed.Add(item, take);
            }

            var outputs = new Dictionary<ItemDefinition, long> { { result.Definition, result.Count } };
            // Loose materials take priority. Scrap whole units of junk and keep their unused components.
            foreach (InventoryItem item in ItemList)
            {
                if (item.Instance != null || item.Definition is not JunkItemDefinition junk)
                    continue;

                var composition = new Dictionary<ItemDefinition, long>();
                foreach (ItemStack component in junk.Components)
                {
                    if (!component.IsEmpty && component.Definition is not JunkItemDefinition)
                        AddQuantity(composition, component.Definition, component.Count);
                }

                long units = 0;
                foreach (var component in composition)
                {
                    if (remaining.TryGetValue(component.Key, out long needed) && needed > 0)
                        units = Math.Max(units, (needed - 1) / component.Value + 1);
                }

                int take = (int)Math.Min(units, item.Count);
                if (take == 0)
                    continue;

                removed.Add(item, take);
                foreach (var component in composition)
                {
                    remaining.TryGetValue(component.Key, out long needed);
                    long recovered = component.Value * take;
                    long used = Math.Min(needed, recovered);
                    if (used > 0)
                        remaining[component.Key] -= used;
                    if (recovered > used)
                        AddQuantity(outputs, component.Key, recovered - used);
                }
            }

            foreach (long needed in remaining.Values)
            {
                if (needed > 0)
                    return CraftingStatus.MissingMaterials;
            }

            return PlaceCraftedItems(removed, outputs, commit);
        }

        private CraftingStatus PlaceCraftedItems(Dictionary<InventoryItem, int> removed,
            Dictionary<ItemDefinition, long> outputs, bool commit)
        {
            // Plan against a copy so a failed craft leaves counts, positions and notifications untouched.
            var grid = (InventoryItem[])Cells.Clone();
            var updatedCounts = new Dictionary<InventoryItem, int>();
            var newItems = new List<InventoryItem>();
            foreach (var removal in removed)
            {
                int count = removal.Key.Count - removal.Value;
                updatedCounts.Add(removal.Key, count);
                if (count == 0)
                    Occupy(grid, removal.Key, null);
            }

            foreach (var output in outputs)
            {
                ItemDefinition definition = output.Key;
                long left = output.Value;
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

            return CraftingStatus.Ready;
        }

        private static void AddQuantity(Dictionary<ItemDefinition, long> quantities, ItemDefinition definition, long count)
        {
            quantities.TryGetValue(definition, out long previous);
            quantities[definition] = previous + count;
        }
    }
}
