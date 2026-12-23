using RUSH.Enemies.Common;
using UnityEngine;

namespace RUSH.Level
{
    [CreateAssetMenu(menuName = "RUSH/World Profile")]
    public sealed class WorldProfile : ScriptableObject
    {
        [Header("Terrain and paths")]
        [Range(350, 800)] public int size = 500;
        [Range(0, 28)] public float relief = 17;
        [Range(2, 6)] public float pathWidth = 4;
        public Material terrainMaterial;
        public TerrainLayer forest, meadow, earth, stone;

        [Header("Woodland palette and vegetation")]
        public Material woodlandMaterial;
        [Range(3, 9)] public float treeSpacing = 4.3f;
        [Range(0, 1)] public float groundCover = .68f;
        [Range(0, 1)] public float rockDensity = .25f;
        public GameObject pine, oak, birch, stump, bush, fern, grass, tallGrass, mushrooms, boulders;

        [Header("Buildings and props")]
        public GameObject cottage, shed, fence, cart, crate, barrel, logs, bench, sign, lamp, campfire;
        public AudioClip campfireLoop;
        [Range(0, 1)] public float campfireVolume = .6f;
        public GameObject coffin, wheelchair, television, chair;
        public StageSupplies supplies;

        [Header("Enemies")]
        public Enemy zombie;
        [Range(0, 10)] public int zombiesPerSite = 3;
        [Range(2, 15)] public float zombieSpread = 6;

        [Header("Threats")]
        public ThreatSettings ram = new();
        public ThreatSettings watcher = new();
        public ThreatSettings weaver = new();
        public ThreatSettings wormSwarm = new();

        [Header("Visibility")]
        [Range(90, 220)] public float forestDistance = 155;
        [Range(20, 100)] public float detailDistance = 48;
    }
}
