using System;
using RUSH.Items.Definitions;
using RUSH.Weapons;
using UnityEngine;

namespace RUSH.Saving
{
    [CreateAssetMenu(menuName = "RUSH/Saving/Save Catalog", fileName = "SaveCatalog")]
    public sealed class SaveCatalog : ScriptableObject
    {
        [SerializeField] private ItemDefinition[] items = Array.Empty<ItemDefinition>();
        [SerializeField] private Weapon[] weapons = Array.Empty<Weapon>();

        public ItemDefinition FindItem(string id)
        {
            foreach (ItemDefinition item in items)
            {
                if (item != null && item.name == id)
                    return item;
            }

            return null;
        }

        public Weapon FindWeapon(string id)
        {
            foreach (Weapon weapon in weapons)
            {
                if (weapon != null && weapon.ItemDefinition != null && weapon.ItemDefinition.name == id)
                    return weapon;
            }

            return null;
        }

        public bool Contains(ItemDefinition definition)
        {
            return definition != null && (FindItem(definition.name) != null || FindWeapon(definition.name) != null);
        }
    }
}
