using RUSH.Items;
using RUSH.Weapons.Common;
using UnityEngine;

namespace RUSH.Effects
{
    [System.Serializable]
    public sealed class PickupGlow
    {
        [SerializeField] private Material material;
        [SerializeField] private Mesh quad;

        private static readonly int Fade = Shader.PropertyToID("_Fade");
        private Collider[] nearby = new Collider[64];
        private MaterialPropertyBlock properties;

        public void Draw(Camera camera, float range, LayerMask mask)
        {
            if (material == null || quad == null || range <= 0f)
                return;

            Transform view = camera.transform;
            int count;
            while ((count = Physics.OverlapSphereNonAlloc(view.position, range, nearby, mask,
                       QueryTriggerInteraction.Ignore)) == nearby.Length)
                nearby = new Collider[nearby.Length * 2];

            properties ??= new MaterialPropertyBlock();
            var parameters = new RenderParams(material) { camera = camera, matProps = properties };
            for (int i = 0; i < count; i++)
            {
                Collider candidate = nearby[i];
                if (!IsPickup(candidate))
                    continue;

                Bounds bounds = candidate.bounds;
                Vector3 offset = bounds.center - view.position;
                if (Vector3.Dot(view.forward, offset) <= 0f)
                    continue;

                float distance = Vector3.Distance(view.position, bounds.ClosestPoint(view.position));
                float fade = Mathf.InverseLerp(range, range * 0.8f, distance);
                if (fade <= 0f)
                    continue;

                float diameter = Mathf.Clamp(bounds.size.magnitude * 1.4f, 0.32f, 0.95f);
                properties.SetFloat(Fade, fade);
                Graphics.RenderMesh(parameters, quad, 0, Matrix4x4.TRS(bounds.center, view.rotation, Vector3.one * diameter));
            }
        }

        private static bool IsPickup(Collider candidate)
        {
            Rigidbody body = candidate.attachedRigidbody;
            GameObject owner = body != null ? body.gameObject : candidate.gameObject;
            if (owner.TryGetComponent(out LargeItem large))
                return large.isActiveAndEnabled && !large.IsHeld;

            if (owner.TryGetComponent(out ItemPickup item))
                return item.isActiveAndEnabled && item.Definition != null && item.Count > 0;

            return owner.TryGetComponent(out Weapon weapon) && weapon.isActiveAndEnabled &&
                   !weapon.IsEquipped && weapon.ItemDefinition != null;
        }
    }
}
