using System.Collections.Generic;
using RUSH.Core.Combat;
using RUSH.Players.Movement;
using UnityEngine;

namespace RUSH.Enemies.Threats
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class WebTrap : Entity, IThreatTrap
    {
        private const int ArcSegments = 32;
        private const int SpokeCount = 8;
        private const int SpokeSteps = 6;
        private const float RimWidth = 0.14f;
        private const float StrandWidth = 0.05f;
        private const float SurfaceLift = 0.06f;
        private const float GroundProbeHeight = 2f;
        private const float GroundProbeDistance = 4f;
        private const float StakeHeight = 0.7f;
        private const float StakeRadius = 0.05f;
        private const float FadeDuration = 1f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly Color CocoonColor = new(0.78f, 0.76f, 0.7f, 1f);
        private static readonly Color WarningColor = new(1f, 0.5f, 0.08f, 1f);
        private static readonly Color ArmedColor = new(0.19f, 0.93f, 0.73f, 1f);
        private static readonly RaycastHit[] GroundHits = new RaycastHit[32];
        private static readonly List<WebTrap> ActiveTraps = new();

        [Header("Zone")]
        [SerializeField, Min(0.1f)] private float radius = 2.2f;
        [SerializeField, Min(0.1f)] private float zoneHeight = 2.5f;
        [SerializeField, Min(0.1f)] private float armDelay = 1.4f;
        [SerializeField, Min(0.1f)] private float activeDuration = 8f;

        [Header("Effect")]
        [SerializeField, Min(0f)] private float damage = 6f;
        [SerializeField, Range(0.05f, 1f)] private float slowMultiplier = 0.5f;

        [Header("Visuals")]
        [SerializeField] private Material cocoonMaterial;
        [SerializeField] private Material glowMaterial;

        private readonly List<Mesh> meshes = new();
        private readonly List<MeshRenderer> glowing = new();
        private CapsuleCollider cocoonCollider;
        private MaterialPropertyBlock block;
        private MeshRenderer strands;
        private WeaverMonster owner;
        private Transform target;
        private Entity targetEntity;
        private PlayerMovement targetMovement;
        private float age;
        private bool slowing;

        public static int ActiveCount => ActiveTraps.Count;
        public bool IsArmed { get; private set; }
        public bool IsPlayerInside { get; private set; }
        public float PlayerSpeedMultiplier => slowing ? slowMultiplier : 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActiveTraps()
        {
            ActiveTraps.Clear();
        }

        public static int CountOwnedBy(WeaverMonster weaver)
        {
            int count = 0;
            for (int i = 0; i < ActiveTraps.Count; i++)
            {
                if (ActiveTraps[i].owner == weaver)
                    count++;
            }

            return count;
        }

        public static void DismissOwnedBy(WeaverMonster weaver)
        {
            for (int i = ActiveTraps.Count - 1; i >= 0; i--)
            {
                if (ActiveTraps[i].owner == weaver)
                    ActiveTraps[i].Dismiss();
            }
        }

        public static bool AnyWithin(Vector3 point, float distance)
        {
            for (int i = 0; i < ActiveTraps.Count; i++)
            {
                if ((ActiveTraps[i].transform.position - point).sqrMagnitude < distance * distance)
                    return true;
            }

            return false;
        }

        public static bool TryFindGround(Vector3 origin, float distance, out Vector3 ground)
        {
            ground = default;
            float nearest = float.MaxValue;
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, GroundHits, distance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = GroundHits[i];
                if (hit.distance >= nearest || hit.rigidbody != null ||
                    hit.collider.GetComponentInParent<Entity>() != null)
                    continue;

                nearest = hit.distance;
                ground = hit.point;
            }

            return nearest < float.MaxValue;
        }

        protected override void Awake()
        {
            base.Awake();
            cocoonCollider = GetComponent<CapsuleCollider>();
            block = new MaterialPropertyBlock();

            if (cocoonMaterial == null || glowMaterial == null)
            {
                Debug.LogError($"{name}: assign cocoonMaterial and glowMaterial.", this);
                return;
            }

            BuildVisuals();
            RefreshGlow();
        }

        private void OnEnable()
        {
            ActiveTraps.Add(this);
        }

        private void OnDisable()
        {
            ActiveTraps.Remove(this);
            ReleaseTarget();
            IsPlayerInside = false;
            IsArmed = false;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < meshes.Count; i++)
                Destroy(meshes[i]);

            meshes.Clear();
        }

        public void Deploy(WeaverMonster weaver)
        {
            owner = weaver;
            target = weaver.Target;
            if (target == null)
                return;

            targetEntity = target.GetComponent<Entity>();
            targetMovement = target.GetComponent<PlayerMovement>();

            if (target.TryGetComponent(out Collider targetCollider))
                Physics.IgnoreCollision(cocoonCollider, targetCollider);
        }

        public void Damage(float amount)
        {
            TakeDamage(new DamageInfo(amount, transform.position, Vector3.down, null));
        }

        protected override void Die(DamageInfo killingBlow)
        {
            Dismiss();
        }

        private void Update()
        {
            if (owner == null || owner.IsDead || !owner.isActiveAndEnabled)
            {
                Dismiss();
                return;
            }

            if (Time.deltaTime <= 0f)
                return;

            age += Time.deltaTime;
            if (age >= armDelay + activeDuration)
            {
                Dismiss();
                return;
            }

            IsPlayerInside = ContainsTarget();
            bool triggered = !IsArmed && age >= armDelay;
            if (triggered)
                Arm();

            UpdateSlow();
            RefreshGlow();

            if (triggered && IsPlayerInside)
                owner.LandTrapHit(target, damage);
        }

        private void Arm()
        {
            IsArmed = true;
            if (strands != null)
                strands.enabled = true;
        }

        private bool ContainsTarget()
        {
            if (target == null || targetEntity == null || targetEntity.IsDead)
                return false;

            Vector3 offset = target.position - transform.position;
            if (Mathf.Abs(offset.y) > zoneHeight)
                return false;

            offset.y = 0f;
            return offset.sqrMagnitude <= radius * radius;
        }

        private void UpdateSlow()
        {
            if (!IsArmed || !IsPlayerInside || targetMovement == null)
            {
                ReleaseTarget();
                return;
            }

            targetMovement.SetSlow(this, slowMultiplier);
            slowing = true;
        }

        private void ReleaseTarget()
        {
            if (slowing && targetMovement != null)
                targetMovement.ClearSlow(this);

            slowing = false;
        }

        private void Dismiss()
        {
            ReleaseTarget();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void RefreshGlow()
        {
            Color tint = ArmedColor;
            float intensity = 1.8f * Mathf.Clamp01((armDelay + activeDuration - age) / FadeDuration);

            if (!IsArmed)
            {
                float progress = Mathf.Clamp01(age / armDelay);
                float cycles = 1.5f * progress + 2.5f * progress * progress;
                float pulse = 0.5f + 0.5f * Mathf.Sin(Mathf.PI * 2f * cycles);
                tint = WarningColor;
                intensity = Mathf.Lerp(1f, 4f, pulse);
            }

            Color emission = tint * intensity;
            emission.a = 1f;
            block.Clear();
            block.SetColor(BaseColorId, tint);
            block.SetColor(EmissionColorId, emission);
            for (int i = 0; i < glowing.Count; i++)
                glowing[i].SetPropertyBlock(block);
        }

        private void BuildVisuals()
        {
            BuildCocoon();

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            AddArc(vertices, triangles, radius, RimWidth);
            GlowPiece("Rim", CreateMesh("Web rim", vertices, triangles));

            vertices.Clear();
            triangles.Clear();
            AddArc(vertices, triangles, radius * 0.7f, StrandWidth);
            AddArc(vertices, triangles, radius * 0.4f, StrandWidth);
            for (int i = 0; i < SpokeCount; i++)
                AddSpoke(vertices, triangles, Mathf.PI * 2f * i / SpokeCount);

            strands = GlowPiece("Strands", CreateMesh("Web strands", vertices, triangles));
            strands.enabled = false;
            BuildStakes();
        }

        private void BuildCocoon()
        {
            Mesh sphere = Own(MonsterMeshes.Sphere());
            float width = cocoonCollider.radius;
            float halfHeight = Mathf.Max(width, cocoonCollider.height * 0.5f);

            MeshRenderer shell = Piece("Cocoon", sphere, cocoonMaterial);
            shell.transform.localPosition = cocoonCollider.center;
            shell.transform.localScale = new Vector3(width, halfHeight, width);
            block.Clear();
            block.SetColor(BaseColorId, CocoonColor);
            shell.SetPropertyBlock(block);

            MeshRenderer band = GlowPiece("Band", sphere);
            band.transform.localPosition = cocoonCollider.center;
            band.transform.localScale = new Vector3(width * 1.06f, halfHeight * 0.14f, width * 1.06f);
        }

        private void BuildStakes()
        {
            Mesh spike = Own(MonsterMeshes.Limb(0.035f));
            for (int i = 0; i < SpokeCount; i++)
            {
                Vector3 direction = Direction(Mathf.PI * 2f * i / SpokeCount);
                Transform stake = GlowPiece("Stake", spike).transform;
                stake.localPosition = OnGround(direction * radius);
                stake.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.up - direction * 0.25f);
                stake.localScale = new Vector3(StakeRadius, StakeHeight, StakeRadius);
            }
        }

        private void AddArc(List<Vector3> vertices, List<int> triangles, float outerRadius, float width)
        {
            int start = vertices.Count;
            for (int i = 0; i < ArcSegments; i++)
            {
                Vector3 direction = Direction(Mathf.PI * 2f * i / ArcSegments);
                vertices.Add(OnGround(direction * (outerRadius - width)));
                vertices.Add(OnGround(direction * outerRadius));
            }

            for (int i = 0; i < ArcSegments; i++)
            {
                int current = start + i * 2;
                int next = start + (i + 1) % ArcSegments * 2;
                AddQuad(triangles, current, next, current + 1, next + 1);
            }
        }

        private void AddSpoke(List<Vector3> vertices, List<int> triangles, float angle)
        {
            int start = vertices.Count;
            Vector3 direction = Direction(angle);
            Vector3 side = new Vector3(-direction.z, 0f, direction.x) * (StrandWidth * 0.5f);
            for (int i = 0; i <= SpokeSteps; i++)
            {
                Vector3 point = direction * (radius * i / SpokeSteps);
                vertices.Add(OnGround(point - side));
                vertices.Add(OnGround(point + side));
            }

            for (int i = 0; i < SpokeSteps; i++)
            {
                int current = start + i * 2;
                AddQuad(triangles, current, current + 1, current + 2, current + 3);
            }
        }

        private static void AddQuad(List<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(b);
            triangles.Add(d);
            triangles.Add(c);
        }

        private static Vector3 Direction(float angle)
        {
            return new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
        }

        private Vector3 OnGround(Vector3 localPoint)
        {
            Vector3 point = transform.TransformPoint(localPoint);
            if (TryFindGround(point + Vector3.up * GroundProbeHeight, GroundProbeDistance, out Vector3 ground))
                point = ground;

            return transform.InverseTransformPoint(point + Vector3.up * SurfaceLift);
        }

        private Mesh CreateMesh(string label, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh { name = label, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return Own(mesh);
        }

        private Mesh Own(Mesh mesh)
        {
            meshes.Add(mesh);
            return mesh;
        }

        private MeshRenderer GlowPiece(string label, Mesh mesh)
        {
            MeshRenderer piece = Piece(label, mesh, glowMaterial);
            glowing.Add(piece);
            return piece;
        }

        private MeshRenderer Piece(string label, Mesh mesh, Material material)
        {
            var node = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            node.layer = gameObject.layer;
            node.transform.SetParent(transform, false);
            node.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer piece = node.GetComponent<MeshRenderer>();
            piece.sharedMaterial = material;
            return piece;
        }
    }
}
