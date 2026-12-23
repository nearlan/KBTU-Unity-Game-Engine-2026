using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Physics.Sdf
{
    [ExecuteAlways]
    public class WormSdfVolume : MonoBehaviour
    {
        private static readonly List<WormSdfVolume> ActiveVolumes = new();

        [Tooltip("Size of the baked box around this transform, in metres.")]
        [SerializeField] private Vector3 size = new(20f, 4f, 20f);
        [Tooltip("Voxel edge length. Smaller is more precise but needs more memory and bake time.")]
        [SerializeField, Min(0.02f)] private float voxelSize = 0.2f;
        [Tooltip("Voxels per chunk edge. Chunks far from geometry are not stored.")]
        [SerializeField, Range(2, 32)] private int chunkSize = 8;
        [Tooltip("Distances are clamped to this value. Must exceed the worm radius plus the distance a point moves in one substep.")]
        [SerializeField, Min(0.05f)] private float maxDistance = 0.5f;
        [Tooltip("Layers baked into the field.")]
        [SerializeField] private LayerMask mask = ~0;
        [Tooltip("Bake only colliders on static GameObjects.")]
        [SerializeField] private bool staticOnly = true;
        [SerializeField] private WormSdfData data;

        [Header("Gizmos")]
        [SerializeField] private bool drawChunks = true;

        public static IReadOnlyList<WormSdfVolume> Active => ActiveVolumes;

        public WormSdfData Data
        {
            get => data;
            set => data = value;
        }

        public Bounds BakeBounds => new(transform.position, size);
        public float VoxelSize => voxelSize;
        public int ChunkSize => chunkSize;
        public float MaxDistance => maxDistance;
        public LayerMask Mask => mask;
        public bool StaticOnly => staticOnly;

        public SdfBaker.BakeSettings BakeSettings => new()
        {
            Bounds = BakeBounds,
            VoxelSize = voxelSize,
            ChunkSize = chunkSize,
            MaxDistance = maxDistance,
            Mask = mask,
            StaticOnly = staticOnly
        };

        public bool TryGetData(out WormSdfData loaded)
        {
            loaded = data;
            return data != null && data.EnsureLoaded();
        }

        private void OnEnable()
        {
            if (!ActiveVolumes.Contains(this))
                ActiveVolumes.Add(this);
        }

        private void OnDisable()
        {
            ActiveVolumes.Remove(this);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 1f, 0.8f);
            Bounds bounds = BakeBounds;
            Gizmos.DrawWireCube(bounds.center, bounds.size);

            if (!drawChunks || data == null || data.TotalChunks == 0)
                return;

            Vector3Int counts = data.ChunkCounts;
            int index = 0;
            for (int z = 0; z < counts.z; z++)
            {
                for (int y = 0; y < counts.y; y++)
                {
                    for (int x = 0; x < counts.x; x++, index++)
                    {
                        int state = data.ChunkState(index);
                        if (state == WormSdfData.FarChunk)
                            continue;

                        Gizmos.color = state == WormSdfData.SolidChunk
                            ? new Color(1f, 0.3f, 0.2f, 0.25f)
                            : new Color(0.3f, 1f, 0.4f, 0.12f);
                        Bounds chunk = data.ChunkBounds(x, y, z);
                        Gizmos.DrawWireCube(chunk.center, chunk.size);
                    }
                }
            }
        }
    }
}
