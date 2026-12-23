using System;
using UnityEngine;

namespace RUSH.Level
{
    [Serializable]
    public sealed class ThreatSettings
    {
        public GameObject prefab;
        [Tooltip("Maximum number of enemies of this kind. 0 disables the kind.")]
        [Range(0, 10)] public int limit = 1;

        [Header("Minimum distances")]
        [Min(0)] public float playerDistance = 60;
        [Min(0)] public float objectiveDistance = 60;
        [Min(0)] public float fuelDistance = 14;
        [Min(0)] public float threatDistance = 14;
        [Min(0)] public float zombieDistance = 4;

        [Header("Required space")]
        [Min(0.1f)] public float radius = 1;
        [Min(0.1f)] public float height = 2;
        [Range(0, 45)] public float maxSlope = 25;
    }
}
