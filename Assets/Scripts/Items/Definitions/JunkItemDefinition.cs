using System;
using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Items.Definitions
{
    [CreateAssetMenu(menuName = "RUSH/Items/Junk", fileName = "Junk")]
    public sealed class JunkItemDefinition : ItemDefinition
    {
        [SerializeField] private ItemStack[] components = Array.Empty<ItemStack>();

        public IReadOnlyList<ItemStack> Components => components;
    }
}
