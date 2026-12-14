using System;
using UnityEditor;
using UnityEngine;

namespace RUSH.Editor
{
    internal static class HudPrefab
    {
        public const string PlayerPath = "Assets/Prefabs/Players/Player.prefab";
        public const string SyntyRoot = "Assets/Packages/Synty/InterfaceApocalypseHUD/";

        public static void Edit(Action<GameObject> build)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                build(root);
                PrefabUtility.SaveAsPrefabAsset(root, PlayerPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
