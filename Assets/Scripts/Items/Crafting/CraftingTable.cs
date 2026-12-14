using System;
using System.Collections.Generic;
using RUSH.Core.Interfaces;
using RUSH.UI.Crafting;
using UnityEngine;

namespace RUSH.Items.Crafting
{
    [DisallowMultipleComponent]
    public sealed class CraftingTable : MonoBehaviour, IInteractable
    {
        [SerializeField] private CraftingRecipe[] recipes = Array.Empty<CraftingRecipe>();

        public event Action Disabled;

        public IReadOnlyList<CraftingRecipe> Recipes => recipes;

        public bool Interact(GameObject interactor)
        {
            if (!isActiveAndEnabled || interactor == null)
                return false;

            CraftingWindow window = interactor.GetComponentInChildren<CraftingWindow>();
            return window != null && window.TryOpen(this);
        }

        private void OnDisable()
        {
            Disabled?.Invoke();
        }
    }
}
