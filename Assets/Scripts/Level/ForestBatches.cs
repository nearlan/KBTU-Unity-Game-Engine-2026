using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RUSH.Level
{
    internal sealed class ForestBatches
    {
        private sealed class Patch
        {
            public Mesh Mesh;
            public Bounds Bounds;
            public bool Detail;
            public readonly List<Matrix4x4> Instances = new();
        }

        private readonly Dictionary<(Mesh, int, int), Patch> patches = new();
        private readonly Plane[] planes = new Plane[6];
        private readonly WorldProfile profile;

        public int Count { get; private set; }

        public ForestBatches(WorldProfile settings) => profile = settings;

        public void Add(GameObject model, Vector3 position, Quaternion rotation, float scale, bool detail)
        {
            Mesh mesh = model.GetComponent<MeshFilter>().sharedMesh;
            float cell = detail ? 18 : 32;
            var key = (mesh, Mathf.FloorToInt(position.x / cell), Mathf.FloorToInt(position.z / cell));
            if (!patches.TryGetValue(key, out Patch patch))
            {
                patch = new Patch { Mesh = mesh, Detail = detail, Bounds = new Bounds(position, Vector3.zero) };
                patches.Add(key, patch);
            }

            float diameter = (mesh.bounds.extents.magnitude + mesh.bounds.center.magnitude) * scale * 2;
            patch.Bounds.Encapsulate(new Bounds(position, Vector3.one * diameter));
            patch.Instances.Add(Matrix4x4.TRS(position, rotation, Vector3.one * scale));
            Count++;
        }

        public void Draw(ScriptableRenderContext context, Camera camera)
        {
            if (camera.cameraType != CameraType.Game && camera.cameraType != CameraType.SceneView)
                return;

            if ((camera.cullingMask & 1) == 0)
                return;

            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            Vector3 eye = camera.transform.position;
            var parameters = new RenderParams(profile.woodlandMaterial)
            {
                camera = camera, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off
            };
            foreach (Patch patch in patches.Values)
            {
                float range = patch.Detail ? profile.detailDistance : profile.forestDistance;
                if (camera.cameraType == CameraType.Game && patch.Bounds.SqrDistance(eye) > range * range)
                    continue;

                if (!GeometryUtility.TestPlanesAABB(planes, patch.Bounds))
                    continue;

                parameters.worldBounds = patch.Bounds;
                parameters.shadowCastingMode = patch.Detail ? ShadowCastingMode.Off : ShadowCastingMode.On;
                for (int start = 0; start < patch.Instances.Count; start += 511)
                    Graphics.RenderMeshInstanced(parameters, patch.Mesh, 0, patch.Instances,
                        Mathf.Min(511, patch.Instances.Count - start), start);
            }
        }
    }
}
