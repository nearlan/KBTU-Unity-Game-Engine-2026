using System;
using System.Collections.Generic;
using RUSH.Items.Definitions;
using ItemInventory = RUSH.Items.Inventory.Inventory;
using UnityEngine;

namespace RUSH.Items.Crafting
{
    public enum CraftingStatus
    {
        Ready,
        InvalidRecipe,
        MissingMaterials,
        NoSpace
    }

    [CreateAssetMenu(menuName = "RUSH/Crafting/Recipe", fileName = "CraftingRecipe")]
    public sealed class CraftingRecipe : ScriptableObject
    {
        [SerializeField] private ItemStack result;
        [SerializeField] private ItemStack[] ingredients = Array.Empty<ItemStack>();

        public ItemStack Result => result;
        public IReadOnlyList<ItemStack> Ingredients => ingredients;

        internal Dictionary<ItemDefinition, long> GetRequiredMaterials() => ItemStack.Totals(ingredients);

        public CraftingStatus Check(ItemInventory inventory)
        {
            return inventory != null ? inventory.ExchangeForCrafting(this, false) : CraftingStatus.InvalidRecipe;
        }

        public CraftingStatus TryCraft(ItemInventory inventory)
        {
            return inventory != null ? inventory.ExchangeForCrafting(this, true) : CraftingStatus.InvalidRecipe;
        }
    }
}
