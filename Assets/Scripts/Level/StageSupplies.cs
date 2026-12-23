using System;
using RUSH.Items;
using RUSH.Items.Crafting;
using RUSH.Items.Definitions;
using TMPro;
using UnityEngine;

namespace RUSH.Level
{
    [CreateAssetMenu(menuName = "RUSH/Stage Supplies")]
    public sealed class StageSupplies : ScriptableObject
    {
        [Serializable]
        public struct MaterialDrop
        {
            public ItemDefinition item;
            [Min(0)] public int siteWeight;
            [Min(0)] public int forestWeight;
            [Min(1)] public int maxStack;
            public bool guaranteed;
        }

        [Header("Starting area")]
        public GameObject vehicle;
        public CraftingTable workbench;
        public TMP_FontAsset promptFont;

        [Header("Refueling")]
        public LargeItem fuel;
        [Range(1, 3)] public int fuelCount = 3;
        [Min(0)] public float minimumFuelDistance = 150;
        [Min(0.1f)] public float refuelSeconds = 3;

        [Header("Materials")]
        [Min(0)] public int minPickups = 100;
        [Min(0)] public int maxPickups = 150;
        [Range(0, 1)] public float siteFraction = 0.7f;
        [Min(0.5f)] public float spacing = 1.8f;
        public MaterialDrop[] materials = Array.Empty<MaterialDrop>();
    }
}
