using RUSH.Core.Interfaces;
using RUSH.Core.Utilities;
using RUSH.Players.Interaction;
using UnityEngine;

namespace RUSH.Items
{
    [RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
    public sealed class LargeItem : MonoBehaviour, IInteractable
    {
        private const float ReleaseDistance = 0.68f;
        private static readonly float[] AlternateAngles = { 45f, -45f, 90f, -90f };

        [SerializeField] private Transform leftGrip;
        [SerializeField] private Transform rightGrip;
        [SerializeField] private Vector3 carryOffset = new(0f, -0.23f, 0.54f);

        private Rigidbody body;
        private BoxCollider volume;
        private Renderer[] visuals;
        private int[] layers;

        private Vector3 HalfSize => Vector3.Scale(volume.size, transform.lossyScale) * 0.5f;

        public Transform LeftGrip => leftGrip;
        public Transform RightGrip => rightGrip;
        public Vector3 CarryOffset => carryOffset;
        public bool IsHeld { get; private set; }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            volume = GetComponent<BoxCollider>();
            visuals = GetComponentsInChildren<Renderer>(true);
            layers = new int[visuals.Length];
        }

        public bool Interact(GameObject interactor)
        {
            return interactor != null && interactor.TryGetComponent(out PlayerWeaponHandler handler) &&
                   handler.TryCarry(this);
        }

        public bool TryLift(int layer)
        {
            if (!isActiveAndEnabled || IsHeld || leftGrip == null || rightGrip == null)
                return false;

            IsHeld = true;
            volume.enabled = false;
            body.isKinematic = true;
            for (int i = 0; i < visuals.Length; i++)
            {
                layers[i] = visuals[i].gameObject.layer;
                visuals[i].gameObject.layer = layer;
            }

            return true;
        }

        public float Clearance(Vector3 origin, Quaternion rotation, Vector3 direction, float range, Transform player)
        {
            return PhysicsQuery.BoxCast(origin, HalfSize, rotation, direction, range, player, out RaycastHit hit)
                ? Mathf.Max(0f, hit.distance - 0.015f)
                : range;
        }

        public void Release(Transform player, float height)
        {
            Vector3 origin = player.position + Vector3.up * Mathf.Max(HalfSize.y + 0.05f, height - 0.68f);
            Quaternion rotation = player.rotation;
            float distance = Clearance(origin, rotation, player.forward, ReleaseDistance, player);
            float minimum = HalfSize.z + 0.34f;
            foreach (float angle in AlternateAngles)
            {
                if (distance >= minimum)
                    break;

                Quaternion turn = player.rotation * Quaternion.Euler(0f, angle, 0f);
                float available = Clearance(origin, turn, turn * Vector3.forward, ReleaseDistance, player);
                if (available > distance)
                {
                    distance = available;
                    rotation = turn;
                }
            }

            Vector3 center = Vector3.Scale(volume.center, transform.lossyScale);
            body.position = origin + rotation * (Vector3.forward * distance - center);
            body.rotation = rotation;
            for (int i = 0; i < visuals.Length; i++)
                visuals[i].gameObject.layer = layers[i];

            IsHeld = false;
            body.isKinematic = false;
            volume.enabled = true;
            body.WakeUp();
        }
    }
}
