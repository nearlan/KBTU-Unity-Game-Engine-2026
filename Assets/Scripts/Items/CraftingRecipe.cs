using System;
using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Items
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

        public CraftingStatus Check(Inventory inventory)
        {
            return inventory != null ? inventory.ExchangeForCrafting(Ingredients, Result, false) : CraftingStatus.InvalidRecipe;
        }

        public CraftingStatus TryCraft(Inventory inventory)
        {
            return inventory != null ? inventory.ExchangeForCrafting(Ingredients, Result, true) : CraftingStatus.InvalidRecipe;
        }
    }
}
