using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Runtime.Core
{
    public struct WormData
    {
        public int FirstPoint;
        public int PointCount;
        public float SegmentLength;
        public float Radius;
        public float Speed;
        public float WiggleFrequency;
        public float Phase;
        public float PaletteU;

        public bool Alive;
        public float Health;

        public bool HasTarget;
        public Vector3 Target;
        public float SpeedMultiplier;
        public float RearWeight;
        public int Group;
        public Vector3 FormationOffset;

        public Vector3 ProgressAnchor;
        public float StuckTimer;
        public float UnstickTimer;
        public Vector3 UnstickDirection;

        public float LeapTimer;
        public float LeapElapsed;
        public float LeapCooldown;
        public float LeapWindup;
        public float LeapFlight;
        public Vector3 LeapVelocity;

        public int LodInterval;
        public int LodPending;
        public float LodScale;
        public float LastDelta;
    }
}
