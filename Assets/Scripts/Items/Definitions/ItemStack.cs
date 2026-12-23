using System;
using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Items.Definitions
{
    [Serializable]
    public struct ItemStack
    {
        [SerializeField] private ItemDefinition definition;
        [SerializeField, Min(0)] private int count;

        public ItemStack(ItemDefinition definition, int count)
        {
            this.definition = count > 0 ? definition : null;
            this.count = definition != null ? Mathf.Max(0, count) : 0;
        }

        public ItemDefinition Definition => definition;
        public int Count => count;
        public bool IsEmpty => definition == null || count <= 0;

        internal static Dictionary<ItemDefinition, long> Totals(IReadOnlyList<ItemStack> stacks)
        {
            var totals = new Dictionary<ItemDefinition, long>();
            foreach (ItemStack stack in stacks)
            {
                if (stack.IsEmpty)
                    continue;

                totals.TryGetValue(stack.Definition, out long previous);
                totals[stack.Definition] = previous + stack.Count;
            }

            return totals;
        }
    }
}
