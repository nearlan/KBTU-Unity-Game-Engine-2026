using System;
using System.Collections.Generic;
using System.IO;
using RUSH.Enemies.WormSwarm.Runtime.Physics.Sdf;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RUSH.Editor
{
    public class SDFBakerWindow : EditorWindow
    {
        private const int ValidationSamples = 2000;
        private const int ValidationSeed = 4242;

        private readonly List<WormSdfVolume> volumes = new();
        private WormSdfVolume selected;
        private Vector2 scroll;
        private string report = "";

        private bool showSlice = true;
        private bool showNormals;
        private float sliceHeight = 0.1f;
        private int maxSlicePoints = 20000;

        [MenuItem("Tools/RUSH/Worm Swarm SDF Baker")]
        public static void Open()
        {
            GetWindow<SDFBakerWindow>("Worm SDF Baker");
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += DrawSceneGUI;
            Refresh();
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= DrawSceneGUI;
        }

        private void OnFocus()
        {
            Refresh();
        }

        private void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            DrawVolumes();
            EditorGUILayout.Space();
            DrawActions();

            if (selected != null)
                DrawSelected();

            EditorGUILayout.Space();
            DrawSceneViewOptions();

            if (!string.IsNullOrEmpty(report))
                EditorGUILayout.HelpBox(report, MessageType.None);

            EditorGUILayout.EndScrollView();
        }

        private void DrawVolumes()
        {
            EditorGUILayout.LabelField("Volumes in scene", EditorStyles.boldLabel);
            if (volumes.Count == 0)
                EditorGUILayout.HelpBox("No WormSdfVolume in the open scene.", MessageType.Info);

            foreach (WormSdfVolume volume in volumes)
            {
                if (volume != null)
                    DrawVolume(volume);
            }
        }

        private void DrawVolume(WormSdfVolume volume)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                bool isSelected = volume == selected;
                if (GUILayout.Toggle(isSelected, volume.name, "Button") && !isSelected)
                {
                    selected = volume;
                    Selection.activeObject = volume;
                    SceneView.RepaintAll();
                }

                string status = volume.Data != null ? $"{volume.Data.StoredChunks}/{volume.Data.TotalChunks} chunks" : "not baked";
                GUILayout.Label(status, GUILayout.Width(130f));
            }
        }

        private void DrawActions()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Create Volume From Static Geometry"))
                    CreateVolume();

                using (new EditorGUI.DisabledScope(volumes.Count == 0))
                {
                    if (GUILayout.Button("Bake All"))
                        volumes.ForEach(Bake);
                }
            }
        }

        private void DrawSceneViewOptions()
        {
            EditorGUILayout.LabelField("Scene view", EditorStyles.boldLabel);
            showSlice = EditorGUILayout.Toggle("Show slice", showSlice);
            sliceHeight = EditorGUILayout.FloatField("Slice height", sliceHeight);
            showNormals = EditorGUILayout.Toggle("Show surface normals", showNormals);
            maxSlicePoints = EditorGUILayout.IntSlider("Max slice points", maxSlicePoints, 1000, 100000);
            if (GUI.changed)
                SceneView.RepaintAll();
        }

        private void DrawSelected()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(selected.name, EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Bounds", selected.BakeBounds.size.ToString("F1"));
            EditorGUILayout.LabelField("Voxel / chunk", $"{selected.VoxelSize:0.###} m, {selected.ChunkSize}^3 voxels");
            EditorGUILayout.LabelField("Max distance", $"{selected.MaxDistance:0.##} m");

            WormSdfData data = selected.Data;
            if (data != null)
            {
                EditorGUILayout.LabelField("Stored chunks", $"{data.StoredChunks} of {data.TotalChunks}");
                EditorGUILayout.LabelField("Stored voxels",
                    $"{data.StoredVoxels:N0} ({data.StoredVoxels / 1024f:0} KB on disk, {data.MemoryBytes / 1024f:0} KB in memory)");
                EditorGUILayout.LabelField("Bake time", $"{data.BakeSeconds:0.00} s");
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Bake"))
                    Bake(selected);

                using (new EditorGUI.DisabledScope(data == null))
                {
                    if (GUILayout.Button("Validate"))
                        report = Validate(selected);

                    if (GUILayout.Button("Clear"))
                        Clear(selected);
                }
            }
        }

        private void Refresh()
        {
            volumes.Clear();
            volumes.AddRange(Object.FindObjectsByType<WormSdfVolume>(FindObjectsInactive.Include));
            if (selected == null && volumes.Count > 0)
                selected = volumes[0];
        }

        private void CreateVolume()
        {
            Bounds bounds = new();
            bool any = false;
            foreach (Collider collider in Object.FindObjectsByType<Collider>())
            {
                if (!SdfBaker.IsBakeable(collider, true))
                    continue;

                if (any)
                    bounds.Encapsulate(collider.bounds);
                else
                    bounds = collider.bounds;
                any = true;
            }

            if (!any)
            {
                report = "No static colliders found.";
                return;
            }

            bounds.Expand(1f);
            GameObject go = new("WormSdfVolume");
            Undo.RegisterCreatedObjectUndo(go, "Create Worm SDF Volume");
            go.transform.position = bounds.center;
            WormSdfVolume volume = go.AddComponent<WormSdfVolume>();
            SerializedObject so = new(volume);
            so.FindProperty("size").vector3Value = bounds.size;
            so.ApplyModifiedPropertiesWithoutUndo();
            selected = volume;
            Refresh();
        }

        public static string BakeVolume(WormSdfVolume volume)
        {
            WormSdfData data;
            try
            {
                data = SdfBaker.Bake(volume.BakeSettings, progress =>
                    EditorUtility.DisplayCancelableProgressBar("Baking worm SDF", volume.name, progress));
            }
            catch (OperationCanceledException)
            {
                return "Bake cancelled.";
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            string folder = VolumeFolder(volume);
            string assetPath = $"{folder}/SDF_{volume.name}.asset";
            string bytesPath = $"{folder}/SDF_{volume.name}.bytes";

            File.WriteAllBytes(bytesPath, data.EncodeVoxels());
            AssetDatabase.ImportAsset(bytesPath);
            data.SetVoxelFile(AssetDatabase.LoadAssetAtPath<TextAsset>(bytesPath));
            data.name = Path.GetFileNameWithoutExtension(assetPath);

            WormSdfData existing = AssetDatabase.LoadAssetAtPath<WormSdfData>(assetPath);
            if (existing != null)
            {
                EditorUtility.CopySerialized(data, existing);
                Object.DestroyImmediate(data);
                data = existing;
                data.Invalidate();
                data.EnsureLoaded();
                EditorUtility.SetDirty(data);
            }
            else
            {
                AssetDatabase.CreateAsset(data, assetPath);
            }

            AssetDatabase.SaveAssets();
            WormSdfData saved = AssetDatabase.LoadAssetAtPath<WormSdfData>(assetPath);
            Undo.RecordObject(volume, "Assign Worm SDF");
            volume.Data = saved;
            EditorUtility.SetDirty(volume);
            EditorSceneManager.MarkSceneDirty(volume.gameObject.scene);

            return $"{volume.name}: {saved.StoredChunks}/{saved.TotalChunks} chunks, {saved.StoredVoxels:N0} voxels, {saved.BakeSeconds:0.00} s -> {assetPath}";
        }

        private void Bake(WormSdfVolume volume)
        {
            report = BakeVolume(volume);
            SceneView.RepaintAll();
        }

        private void Clear(WormSdfVolume volume)
        {
            Undo.RecordObject(volume, "Clear Worm SDF");
            volume.Data = null;
            EditorUtility.SetDirty(volume);
            EditorSceneManager.MarkSceneDirty(volume.gameObject.scene);
            report = $"{volume.name}: data reference cleared. The asset files were kept.";
        }

        public static string Validate(WormSdfVolume volume)
        {
            if (!volume.TryGetData(out WormSdfData data))
                return "Volume has no loadable data.";

            Physics.SyncTransforms();
            SphereCollider probe = SdfBaker.CreateProbe();
            Collider[] buffer = new Collider[64];
            List<Collider> colliders = new();
            System.Random random = new(ValidationSeed);
            Bounds bounds = data.WorldBounds;

            int tested = 0;
            int normalTested = 0;
            double errorSum = 0;
            float errorMax = 0f;
            double angleSum = 0;
            float angleMax = 0f;

            try
            {
                for (int attempt = 0; attempt < ValidationSamples * 20 && tested < ValidationSamples; attempt++)
                {
                    Vector3 point = RandomPoint(bounds, random);
                    int count = Physics.OverlapSphereNonAlloc(point, data.MaxDistance, buffer, volume.Mask, QueryTriggerInteraction.Ignore);
                    SdfBaker.CollectBakeable(buffer, count, volume.StaticOnly, colliders);
                    if (colliders.Count == 0)
                        continue;

                    float truth = SdfBaker.SignedDistance(point, colliders, probe, data.MaxDistance);
                    if (Mathf.Abs(truth) >= data.MaxDistance * 0.9f)
                        continue;

                    float sampled = data.Sample(point, out Vector3 gradient);
                    float error = Mathf.Abs(sampled - truth);
                    errorSum += error;
                    errorMax = Mathf.Max(errorMax, error);
                    tested++;

                    if (truth <= data.VoxelSize || gradient.sqrMagnitude < 1e-6f)
                        continue;

                    Vector3 numeric = NumericGradient(point, truth, colliders, probe, data.MaxDistance);
                    if (numeric.sqrMagnitude < 1e-8f)
                        continue;

                    float angle = Vector3.Angle(gradient, numeric);
                    angleSum += angle;
                    angleMax = Mathf.Max(angleMax, angle);
                    normalTested++;
                }
            }
            finally
            {
                Object.DestroyImmediate(probe.gameObject);
            }

            if (tested == 0)
                return "No validation points near geometry.";

            return $"{volume.name}: {tested} points near surfaces, distance error mean {errorSum / tested * 100:0.0} cm, max {errorMax * 100:0.0} cm; " +
                   $"normal angle mean {(normalTested > 0 ? angleSum / normalTested : 0):0.0}°, max {angleMax:0.0}° over {normalTested} points.";
        }

        private static Vector3 RandomPoint(Bounds bounds, System.Random random)
        {
            Vector3 fraction = new((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
            return bounds.min + Vector3.Scale(bounds.size, fraction);
        }

        private static Vector3 NumericGradient(Vector3 point, float distance, List<Collider> colliders, SphereCollider probe,
            float maxDistance)
        {
            const float delta = 0.01f;
            Vector3 gradient = Vector3.zero;
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 offset = Vector3.zero;
                offset[axis] = delta;
                gradient[axis] = SdfBaker.SignedDistance(point + offset, colliders, probe, maxDistance) - distance;
            }

            return gradient;
        }

        private static string VolumeFolder(WormSdfVolume volume)
        {
            string scenePath = volume.gameObject.scene.path;
            string folder = string.IsNullOrEmpty(scenePath)
                ? "Assets/Data/Enemies/WormSwarm"
                : Path.Combine(Path.GetDirectoryName(scenePath) ?? "Assets",
                    Path.GetFileNameWithoutExtension(scenePath)).Replace('\\', '/');

            if (!AssetDatabase.IsValidFolder(folder))
            {
                string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/') ?? "Assets";
                AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
            }

            return folder;
        }

        private void DrawSceneGUI(SceneView view)
        {
            if (selected == null || selected.Data == null || !selected.TryGetData(out WormSdfData data))
                return;

            Bounds bounds = data.WorldBounds;
            Vector3Int dimensions = data.ChunkCounts * data.ChunkSize;
            int y = Mathf.Clamp(Mathf.FloorToInt((sliceHeight - bounds.min.y) / data.VoxelSize), 0, dimensions.y - 1);
            int stride = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt((float)dimensions.x * dimensions.z / maxSlicePoints)));
            float dotSize = data.VoxelSize * stride * 0.25f;

            for (int z = 0; z < dimensions.z; z += stride)
            {
                for (int x = 0; x < dimensions.x; x += stride)
                {
                    float distance = data.VoxelValue(x, y, z);
                    Vector3 center = data.VoxelCenter(x, y, z);

                    if (showSlice && distance < data.MaxDistance)
                        DrawSlicePoint(center, distance / data.MaxDistance, dotSize);

                    if (showNormals && Mathf.Abs(distance) < data.VoxelSize)
                        DrawNormal(data, center);
                }
            }
        }

        private static void DrawSlicePoint(Vector3 center, float relativeDistance, float dotSize)
        {
            Handles.color = relativeDistance < 0f
                ? new Color(1f, 0.2f, 0.2f, 0.8f)
                : Color.Lerp(new Color(1f, 0.9f, 0.2f, 0.9f), new Color(0.2f, 1f, 0.3f, 0.3f), relativeDistance);
            Handles.DotHandleCap(0, center, Quaternion.identity, dotSize, EventType.Repaint);
        }

        private static void DrawNormal(WormSdfData data, Vector3 center)
        {
            data.Sample(center, out Vector3 gradient);
            if (gradient.sqrMagnitude <= 1e-6f)
                return;

            Handles.color = Color.cyan;
            Handles.DrawLine(center, center + gradient.normalized * data.VoxelSize * 2f);
        }
    }
}
