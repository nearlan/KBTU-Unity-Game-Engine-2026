using RUSH.Items.Definitions;
using UnityEngine;

namespace RUSH.Players.Animation
{
    public sealed class HeldItemView : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float maximumSize = 0.175f;

        private Transform visual;

        public bool Show(ItemDefinition item)
        {
            Clear();
            if (item.HeldModel == null)
                return false;

            visual = new GameObject(item.name + " (Held)").transform;
            visual.gameObject.layer = gameObject.layer;
            visual.SetParent(transform, false);
            visual.localRotation = Quaternion.Euler(item.HeldRotation);
            Transform model = new GameObject("Model").transform;
            model.SetParent(visual, false);
            model.localScale = item.HeldModel.transform.localScale;
            CopyMeshes(item.HeldModel.transform, model);

            MeshFilter[] meshes = visual.GetComponentsInChildren<MeshFilter>();
            if (meshes.Length == 0)
            {
                Clear();
                return false;
            }

            Bounds bounds = BoundsInSocket(meshes);
            Vector3 size = bounds.size;
            float largest = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            float scale = largest > maximumSize && item is not MeleeWeaponDefinition ? maximumSize / largest : 1f;
            Vector3 contact = new(bounds.center.x, bounds.min.y, bounds.center.z);
            visual.localScale = Vector3.one * scale;
            visual.localPosition = item.HeldOffset - contact * scale;
            return true;
        }

        public void Clear()
        {
            if (visual == null)
                return;

            visual.gameObject.SetActive(false);
            Destroy(visual.gameObject);
            visual = null;
        }

        private void CopyMeshes(Transform source, Transform target)
        {
            target.gameObject.layer = gameObject.layer;
            if (source.TryGetComponent(out MeshFilter mesh) && mesh.sharedMesh != null &&
                source.TryGetComponent(out MeshRenderer renderer) && renderer.enabled)
            {
                target.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                MeshRenderer copy = target.gameObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            foreach (Transform child in source)
            {
                if (!child.gameObject.activeSelf)
                    continue;

                Transform copy = new GameObject(child.name).transform;
                copy.SetParent(target, false);
                copy.SetLocalPositionAndRotation(child.localPosition, child.localRotation);
                copy.localScale = child.localScale;
                CopyMeshes(child, copy);
            }
        }

        private Bounds BoundsInSocket(MeshFilter[] meshes)
        {
            Matrix4x4 worldToSocket = transform.worldToLocalMatrix;
            MeshFilter first = meshes[0];
            Vector3 center = worldToSocket.MultiplyPoint3x4(first.transform.TransformPoint(first.sharedMesh.bounds.center));
            Bounds combined = new(center, Vector3.zero);
            foreach (MeshFilter mesh in meshes)
            {
                Bounds bounds = mesh.sharedMesh.bounds;
                Matrix4x4 toSocket = worldToSocket * mesh.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = new((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                    combined.Encapsulate(toSocket.MultiplyPoint3x4(corner));
                }
            }

            return combined;
        }
    }
}
