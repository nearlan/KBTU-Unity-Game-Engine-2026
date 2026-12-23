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

        private sealed class Surface
        {
            public readonly Material Source;
            public readonly Color Tint;
            public readonly bool Glowing;
            public readonly List<int> Triangles = new();
            public Material Instance;

            public Surface(Material source, Color tint, bool glowing)
            {
                Source = source;
                Tint = tint;
                Glowing = glowing;
            }
        }

        [SerializeField] protected Material fleshMaterial;
        [SerializeField] protected Material boneMaterial;
        [SerializeField] protected Material glowMaterial;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color HitColor = new(1f, 0.34f, 0.21f, 1f);
        private const float FlashDuration = 0.14f;
        private const float BoundsPadding = 1.2f;
        private readonly Dictionary<string, PartPose> parts = new();
        private readonly List<Surface> surfaces = new();
        private readonly List<Transform> bones = new();
        private readonly List<Vector3> vertices = new();
        private readonly List<Vector3> normals = new();
        private readonly List<BoneWeight> weights = new();
        private SkinnedMeshRenderer skin;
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
            if (IsBuilt)
                return;

            if (!fleshMaterial || !boneMaterial || !glowMaterial)
            {
                Debug.LogError($"{name}: assign fleshMaterial, boneMaterial and glowMaterial.", this);
                enabled = false;
                return;
            }

            sphere = MonsterMeshes.Sphere();
            limb = MonsterMeshes.Limb(0.54f);
            spike = MonsterMeshes.Limb(0.035f);
            plate = MonsterMeshes.Plate();
            VisualRoot = Joint("VisualRoot", transform, Vector3.zero);
            Build();
            BuildSkin();
            Refresh(false);
            Release(sphere);
            Release(limb);
            Release(spike);
            Release(plate);
        }

        protected abstract void Build();
        internal abstract void BuildRagdoll(MonsterRagdoll rig);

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

        private void Piece(Transform parent, Mesh mesh, Material material, Color tint,
            Vector3 position, Quaternion rotation, Vector3 scale)
        {
            Matrix4x4 toRoot = transform.worldToLocalMatrix * parent.localToWorldMatrix * Matrix4x4.TRS(position, rotation, scale);
            Matrix4x4 toNormal = toRoot.inverse.transpose;
            int firstVertex = vertices.Count;
            var weight = new BoneWeight { boneIndex0 = BoneIndex(parent), weight0 = 1f };
            foreach (Vector3 vertex in mesh.vertices)
            {
                vertices.Add(toRoot.MultiplyPoint3x4(vertex));
                weights.Add(weight);
            }

            foreach (Vector3 normal in mesh.normals)
                normals.Add(toNormal.MultiplyVector(normal).normalized);

            List<int> triangles = SurfaceFor(material, tint).Triangles;
            foreach (int index in mesh.triangles)
                triangles.Add(firstVertex + index);
        }

        private int BoneIndex(Transform joint)
        {
            int index = bones.IndexOf(joint);
            if (index >= 0)
                return index;

            bones.Add(joint);
            return bones.Count - 1;
        }

        private Surface SurfaceFor(Material material, Color tint)
        {
            foreach (Surface surface in surfaces)
            {
                if (surface.Source == material && surface.Tint == tint)
                    return surface;
            }

            var added = new Surface(material, tint, material == glowMaterial);
            surfaces.Add(added);
            return added;
        }

        private void BuildSkin()
        {
            var mesh = new Mesh { name = name + " Body", hideFlags = HideFlags.DontSave, subMeshCount = surfaces.Count };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = bones.ConvertAll(bone => bone.worldToLocalMatrix * transform.localToWorldMatrix).ToArray();

            var materials = new Material[surfaces.Count];
            for (int i = 0; i < surfaces.Count; i++)
            {
                Surface surface = surfaces[i];
                mesh.SetTriangles(surface.Triangles, i);
                surface.Triangles.Clear();
                surface.Instance = new Material(surface.Source) { hideFlags = HideFlags.DontSave };
                materials[i] = surface.Instance;
            }

            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(BoundsPadding);

            var node = new GameObject("Skin") { layer = gameObject.layer };
            node.transform.SetParent(VisualRoot, false);
            skin = node.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = bones.ToArray();
            skin.sharedMaterials = materials;
            skin.localBounds = bounds;
            vertices.Clear();
            normals.Clear();
            weights.Clear();
        }

        internal void FollowRagdoll()
        {
            if (skin)
                skin.updateWhenOffscreen = true;
        }

        protected void Oval(Transform parent, Vector3 center, Vector3 radii,
            Material material, Color tint, Vector3 euler = default)
        {
            Piece(parent, sphere, material, tint, center, Quaternion.Euler(euler), radii);
        }

        protected void Segment(Transform parent, Vector3 start, Vector3 end,
            float radius, Material material, Color tint, bool pointed = false)
        {
            Vector3 direction = end - start;
            Piece(parent, pointed ? spike : limb, material, tint, start,
                Quaternion.FromToRotation(Vector3.up, direction.normalized),
                new Vector3(radius, direction.magnitude, radius));
        }

        protected void Plate(Transform parent, Vector3 center, Vector3 radii,
            Material material, Color tint, Vector3 euler = default)
        {
            Piece(parent, plate, material, tint, center, Quaternion.Euler(euler), radii);
        }

        protected void Spur(Transform parent, Vector3 root, Vector3 bend, Vector3 tip,
            float radius, Color tint, bool ridged = false)
        {
            Mesh mesh = MonsterMeshes.CurvedBone(Vector3.zero, bend - root, tip - root, radius, ridged);
            Piece(parent, mesh, boneMaterial, tint, root, Quaternion.identity, Vector3.one);
            Release(mesh);
        }

        public void Flash()
        {
            if (!IsBuilt)
                return;

            flashRemaining = FlashDuration;
            Refresh(false);
        }

        public void SetGlow(float intensity)
        {
            intensity = Mathf.Clamp(intensity, 0f, 12f);
            if (Mathf.Abs(intensity - glowIntensity) < 0.001f)
                return;

            glowIntensity = intensity;
            if (IsBuilt)
                Refresh(true);
        }

        private void Update()
        {
            if (flashRemaining <= 0f || Time.deltaTime <= 0f)
                return;

            flashRemaining = Mathf.Max(0f, flashRemaining - Time.deltaTime);
            Refresh(false);
        }

        private void Refresh(bool glowOnly)
        {
            float flash = flashRemaining / FlashDuration;
            foreach (Surface surface in surfaces)
            {
                if (surface.Glowing)
                {
                    Color emission = surface.Tint * (glowIntensity * 2.3f) + HitColor * (flash * 1.5f);
                    emission.a = 1f;
                    surface.Instance.SetColor(EmissionColorId, emission);
                }

                if (!glowOnly)
                    surface.Instance.SetColor(BaseColorId, Color.Lerp(surface.Tint, HitColor, flash * 0.92f));
            }
        }

        protected virtual void OnDestroy()
        {
            if (skin)
                Release(skin.sharedMesh);
            foreach (Surface surface in surfaces)
                Release(surface.Instance);
            surfaces.Clear();
            parts.Clear();
        }

        private static void Release(Object asset)
        {
            if (Application.isPlaying)
                Destroy(asset);
            else
                DestroyImmediate(asset);
        }
    }
}
