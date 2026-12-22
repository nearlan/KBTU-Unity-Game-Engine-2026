using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-200)]
    public abstract class MonsterBody : MonoBehaviour
    {
        public readonly struct PartPose
        {
            public readonly Transform Transform;
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            public readonly Vector3 Scale;

            public PartPose(Transform part)
            {
                Transform = part;
                Position = part.localPosition;
                Rotation = part.localRotation;
                Scale = part.localScale;
            }

            public void Restore()
            {
                Transform.SetLocalPositionAndRotation(Position, Rotation);
                Transform.localScale = Scale;
            }
        }

        private readonly struct Surface
        {
            public readonly MeshRenderer Renderer;
            public readonly Color Tint;
            public readonly bool Glowing;

            public Surface(MeshRenderer renderer, Color tint, bool glowing)
            {
                Renderer = renderer;
                Tint = tint;
                Glowing = glowing;
            }
        }

        [SerializeField] protected Material fleshMaterial;
        [SerializeField] protected Material boneMaterial;
        [SerializeField] protected Material glowMaterial;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color HitColor = new(1f, .34f, .21f, 1f);
        private const float FlashDuration = .14f;
        private readonly Dictionary<string, PartPose> parts = new();
        private readonly List<Surface> surfaces = new();
        private readonly List<Mesh> meshes = new();
        private MaterialPropertyBlock block;
        private Mesh sphere;
        private Mesh limb;
        private Mesh spike;
        private Mesh plate;
        private float flashRemaining;
        private float glowIntensity = 1f;

        public abstract Bounds BodyBounds { get; }
        public Transform VisualRoot { get; private set; }
        public IReadOnlyDictionary<string, PartPose> Parts => parts;
        public float GlowIntensity => glowIntensity;
        public bool IsBuilt => VisualRoot != null;

        protected virtual void Awake()
        {
            if (IsBuilt) return;
            if (!fleshMaterial || !boneMaterial || !glowMaterial)
            {
                Debug.LogError($"{name}: assign fleshMaterial, boneMaterial and glowMaterial.", this);
                enabled = false;
                return;
            }

            block = new MaterialPropertyBlock();
            sphere = Own(MonsterMeshes.Sphere());
            limb = Own(MonsterMeshes.Limb(.54f));
            spike = Own(MonsterMeshes.Limb(.035f));
            plate = Own(MonsterMeshes.Plate());
            VisualRoot = Joint("VisualRoot", transform, Vector3.zero);
            Build();
            Refresh(false);
        }

        protected abstract void Build();
        internal abstract void BuildRagdoll(MonsterRagdoll rig);

        private Mesh Own(Mesh mesh)
        {
            meshes.Add(mesh);
            return mesh;
        }

        public Transform Part(string partName) => parts[partName].Transform;
        public PartPose Rest(string partName) => parts[partName];
        public bool TryGetPart(string partName, out PartPose pose) => parts.TryGetValue(partName, out pose);

        public void RestorePose()
        {
            foreach (PartPose pose in parts.Values)
                pose.Restore();
        }

        protected Transform Joint(string partName, Transform parent, Vector3 position, Vector3 euler = default)
        {
            Transform joint = new GameObject(partName).transform;
            joint.gameObject.layer = gameObject.layer;
            joint.SetParent(parent, false);
            joint.SetLocalPositionAndRotation(position, Quaternion.Euler(euler));
            parts.Add(partName, new PartPose(joint));
            return joint;
        }

        private Transform Piece(string label, Transform parent, Mesh mesh, Material material, Color tint,
            Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var node = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            node.layer = gameObject.layer;
            Transform piece = node.transform;
            piece.SetParent(parent, false);
            piece.SetLocalPositionAndRotation(position, rotation);
            piece.localScale = scale;
            node.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = node.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            surfaces.Add(new Surface(renderer, tint, material == glowMaterial));
            return piece;
        }

        protected Transform Oval(string label, Transform parent, Vector3 center, Vector3 radii,
            Material material, Color tint, Vector3 euler = default)
        {
            return Piece(label, parent, sphere, material, tint, center, Quaternion.Euler(euler), radii);
        }

        protected Transform Segment(string label, Transform parent, Vector3 start, Vector3 end,
            float radius, Material material, Color tint, bool pointed = false)
        {
            Vector3 direction = end - start;
            return Piece(label, parent, pointed ? spike : limb, material, tint, start,
                Quaternion.FromToRotation(Vector3.up, direction.normalized),
                new Vector3(radius, direction.magnitude, radius));
        }

        protected Transform Plate(string label, Transform parent, Vector3 center, Vector3 radii,
            Material material, Color tint, Vector3 euler = default)
        {
            return Piece(label, parent, plate, material, tint, center, Quaternion.Euler(euler), radii);
        }

        protected void Spur(string label, Transform parent, Vector3 root, Vector3 bend, Vector3 tip,
            float radius, Color tint, bool ridged = false)
        {
            var mesh = Own(MonsterMeshes.CurvedBone(Vector3.zero, bend - root, tip - root, radius, ridged));
            Piece(label, parent, mesh, boneMaterial, tint, root, Quaternion.identity, Vector3.one);
        }

        public void Flash()
        {
            if (!IsBuilt) return;
            flashRemaining = FlashDuration;
            Refresh(false);
        }

        public void SetGlow(float intensity)
        {
            intensity = Mathf.Clamp(intensity, 0f, 12f);
            if (Mathf.Abs(intensity - glowIntensity) < .001f) return;
            glowIntensity = intensity;
            if (IsBuilt) Refresh(true);
        }

        private void Update()
        {
            if (flashRemaining <= 0f || Time.deltaTime <= 0f) return;
            flashRemaining = Mathf.Max(0f, flashRemaining - Time.deltaTime);
            Refresh(false);
        }

        private void Refresh(bool glowOnly)
        {
            float flash = flashRemaining / FlashDuration;
            for (int i = 0; i < surfaces.Count; i++)
            {
                Surface surface = surfaces[i];
                if (glowOnly && !surface.Glowing) continue;
                if (!surface.Renderer) continue;
                block.Clear();
                block.SetColor(BaseColorId, Color.Lerp(surface.Tint, HitColor, flash * .92f));
                if (surface.Glowing)
                {
                    Color emission = surface.Tint * (glowIntensity * 2.3f) + HitColor * (flash * 1.5f);
                    emission.a = 1f;
                    block.SetColor(EmissionColorId, emission);
                }
                surface.Renderer.SetPropertyBlock(block);
            }
        }

        protected virtual void OnDestroy()
        {
            for (int i = 0; i < meshes.Count; i++)
            {
                Mesh mesh = meshes[i];
                if (!mesh) continue;
                if (Application.isPlaying) Destroy(mesh);
                else DestroyImmediate(mesh);
            }
            meshes.Clear();
            surfaces.Clear();
            parts.Clear();
        }
    }
}
