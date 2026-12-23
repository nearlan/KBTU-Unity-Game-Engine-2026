using System;
using System.Collections.Generic;
using RUSH.Items.Definitions;
using RUSH.Items.Inventory;

namespace RUSH.Items.Crafting
{
    internal sealed class CraftingPlan
    {
        private readonly Dictionary<ItemDefinition, long> remaining;
        private readonly Dictionary<InventoryItem, int> removed = new();
        private readonly Dictionary<ItemDefinition, long> outputs = new();

        public IReadOnlyDictionary<InventoryItem, int> Removed => removed;
        public IReadOnlyDictionary<ItemDefinition, long> Outputs => outputs;

        private CraftingPlan(CraftingRecipe recipe)
        {
            remaining = recipe.GetRequiredMaterials();
            outputs.Add(recipe.Result.Definition, recipe.Result.Count);
        }

        public static CraftingStatus TryCreate(CraftingRecipe recipe, IReadOnlyList<InventoryItem> items, out CraftingPlan plan)
        {
            plan = null;
            if (recipe.Result.IsEmpty || recipe.Ingredients.Count == 0)
                return CraftingStatus.InvalidRecipe;

            foreach (ItemStack ingredient in recipe.Ingredients)
            {
                if (ingredient.IsEmpty || ingredient.Definition is JunkItemDefinition)
                    return CraftingStatus.InvalidRecipe;
            }

            plan = new CraftingPlan(recipe);
            plan.ReserveLooseMaterials(items);
            foreach (InventoryItem item in items)
            {
                if (item.Instance == null && item.Definition is JunkItemDefinition junk)
                    plan.ReserveJunk(item, junk);
            }

            foreach (long needed in plan.remaining.Values)
            {
                if (needed > 0)
                    return CraftingStatus.MissingMaterials;
            }

            return CraftingStatus.Ready;
        }

        private void ReserveLooseMaterials(IReadOnlyList<InventoryItem> items)
        {
            for (int i = items.Count - 1; i >= 0; i--)
            {
                InventoryItem item = items[i];
                if (item.Instance != null || !remaining.TryGetValue(item.Definition, out long needed) || needed <= 0)
                    continue;

                int take = (int)Math.Min(needed, item.Count);
                remaining[item.Definition] -= take;
                removed.Add(item, take);
            }
        }

        private void ReserveJunk(InventoryItem item, JunkItemDefinition junk)
        {
            Dictionary<ItemDefinition, long> composition = ItemStack.Totals(junk.Components);
            long units = 0;
            foreach (KeyValuePair<ItemDefinition, long> component in composition)
            {
                if (remaining.TryGetValue(component.Key, out long needed) && needed > 0)
                    units = Math.Max(units, (needed - 1) / component.Value + 1);
            }

            int take = (int)Math.Min(units, item.Count);
            if (take == 0)
                return;

            removed.Add(item, take);
            foreach (KeyValuePair<ItemDefinition, long> component in composition)
            {
                if (component.Key is JunkItemDefinition)
                    continue;

                remaining.TryGetValue(component.Key, out long needed);
                long recovered = component.Value * take;
                long used = Math.Min(needed, recovered);
                if (used > 0)
                    remaining[component.Key] -= used;
                if (recovered > used)
                {
                    outputs.TryGetValue(component.Key, out long previous);
                    outputs[component.Key] = previous + recovered - used;
                }
            }
        }
    }
}
