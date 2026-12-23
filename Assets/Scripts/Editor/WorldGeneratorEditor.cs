using RUSH.Level;
using UnityEditor;
using UnityEngine;

namespace RUSH.Editor
{
    [InitializeOnLoad]
    internal static class WorldGeneratorPreview
    {
        static WorldGeneratorPreview()
        {
            WorldGenerator.EditModeEnabled += world => EditorApplication.delayCall += () => Refresh(world);
            Undo.undoRedoPerformed += RefreshChanged;
        }

        private static void RefreshChanged()
        {
            foreach (WorldGenerator world in Object.FindObjectsByType<WorldGenerator>())
            {
                if (world.preview != world.Generated || (world.Generated && world.seed != world.ActiveSeed))
                    Refresh(world);
            }
        }

        private static void Refresh(WorldGenerator world)
        {
            if (!world || !world.isActiveAndEnabled || BuildPipeline.isBuildingPlayer ||
                EditorApplication.isPlayingOrWillChangePlaymode || !world.gameObject.scene.isLoaded ||
                EditorUtility.IsPersistent(world))
                return;

            if (world.preview && world.profile)
                world.Generate(world.seed);
            else
                world.Clear();
            SceneView.RepaintAll();
        }
    }

    [CustomEditor(typeof(WorldGenerator))]
    public sealed class WorldGeneratorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var world = (WorldGenerator)target;
            DrawDefaultInspector();
            EditorGUILayout.Space();
            if (!world.profile || !world.isActiveAndEnabled)
                return;

            bool playing = Application.isPlaying;
            if (!playing)
                EditorGUILayout.HelpBox("Generate after editing the profile or layers. Keep manual objects outside Generated Village.", MessageType.Info);
            if (GUILayout.Button(playing ? "Regenerate World" : "Generate Preview"))
                Generate(world, false);
            if (GUILayout.Button("Randomize Seed & Generate"))
                Generate(world, true);
            if (!world.Generated)
                return;

            EditorGUILayout.HelpBox($"Seed {world.ActiveSeed}   |   {world.InstanceCount:N0} instances   |   " +
                $"{world.EnemySpawns.Count} enemy spawns", MessageType.Info);
            if (GUILayout.Button("Validate Paths"))
            {
                if (world.ValidatePaths())
                    Debug.Log("All trail segments connect in both directions across the seven sites.", world);
                else
                    Debug.LogError("Incomplete route in the generated village.", world);
            }

            if (!playing && GUILayout.Button("Clear Preview"))
            {
                Undo.RecordObject(world, "Clear village preview");
                world.preview = false;
                world.Clear();
                EditorUtility.SetDirty(world);
            }
        }

        private static void Generate(WorldGenerator world, bool randomize)
        {
            if (!Application.isPlaying)
                Undo.RecordObject(world, "Generate village");
            if (randomize)
                world.seed = System.Guid.NewGuid().GetHashCode();
            world.preview = true;
            world.Generate(world.seed);
            if (!Application.isPlaying)
                EditorUtility.SetDirty(world);
        }
    }
}
