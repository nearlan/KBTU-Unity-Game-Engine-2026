using RUSH.Enemies.WormSwarm.Runtime.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RUSH.Enemies.WormSwarm.Runtime.Rendering
{
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class WormMeshRenderer : MonoBehaviour
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        private const MeshUpdateFlags UpdateFlags =
            MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;

        private WormSimulation simulation;
        private WormMeshBuilder builder;
        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private MaterialPropertyBlock propertyBlock;
        private Texture2D palette;
        private Mesh mesh;
        private bool topologyDirty;

        public int VertexCount => builder?.VertexCount ?? 0;
        public int TriangleCount => builder != null ? builder.IndexCount / 3 : 0;
        public Mesh Mesh => mesh;

        public void Initialize(WormSimulation source, Material material)
        {
            Release();

            simulation = source;
            meshFilter = GetComponent<MeshFilter>();
            meshRenderer = GetComponent<MeshRenderer>();
            builder = new WormMeshBuilder(source.WormCount, source.PointsPerWorm, source.Settings.meshSides);

            mesh = new Mesh
            {
                name = "WormSwarm",
                hideFlags = HideFlags.DontSave,
                indexFormat = builder.VertexCount > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16
            };
            mesh.MarkDynamic();

            builder.BuildUVs(source.Worms);
            Bounds bounds = builder.BuildVertices(source);
            mesh.SetVertices(builder.Vertices);
            mesh.SetNormals(builder.Normals);
            mesh.SetUVs(0, builder.UVs);
            builder.BuildIndices(source.Worms);
            mesh.SetIndices(builder.Indices, 0, builder.IndexCount, MeshTopology.Triangles, 0, false);
            mesh.bounds = bounds;

            meshFilter.sharedMesh = mesh;
            meshRenderer.sharedMaterial = material;
            meshRenderer.shadowCastingMode = ShadowCastingMode.On;
            meshRenderer.receiveShadows = true;

            palette = WormPalette.Create(source.Settings);
            propertyBlock ??= new MaterialPropertyBlock();
            propertyBlock.SetTexture(BaseMapId, palette);
            propertyBlock.SetTexture(MainTexId, palette);
            meshRenderer.SetPropertyBlock(propertyBlock);
            topologyDirty = false;
        }

        public void MarkTopologyDirty()
        {
            topologyDirty = true;
        }

        public void Render()
        {
            if (simulation == null || mesh == null)
                return;

            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Bounds bounds = builder.BuildVertices(simulation);
            mesh.SetVertices(builder.Vertices, 0, builder.VertexCount, UpdateFlags);
            mesh.SetNormals(builder.Normals, 0, builder.VertexCount, UpdateFlags);

            if (topologyDirty)
            {
                builder.BuildIndices(simulation.Worms);
                mesh.SetIndices(builder.Indices, 0, builder.IndexCount, MeshTopology.Triangles, 0, false);
                topologyDirty = false;
            }

            mesh.bounds = bounds;
        }

        private void OnDestroy()
        {
            Release();
        }

        public void Release()
        {
            if (meshFilter != null)
                meshFilter.sharedMesh = null;

            if (mesh != null)
                DestroyAsset(mesh);

            if (palette != null)
                DestroyAsset(palette);

            builder?.Dispose();
            builder = null;
            simulation = null;
            mesh = null;
            palette = null;
        }

        private static void DestroyAsset(Object target)
        {
            if (Application.isPlaying)
                Object.Destroy(target);
            else
                Object.DestroyImmediate(target);
        }
    }
}
