using System.Collections.Generic;
using UnityEngine;

namespace RUSH.Enemies.Threats
{
    public enum ThreatKind
    {
        Ram,
        Watcher,
        Weaver,
        WormSwarm
    }

    public enum ThreatPhase
    {
        Idle,
        Move,
        Windup,
        Attack,
        Recover,
        Stunned,
        Frozen,
        Dead
    }

    public interface IThreat
    {
        ThreatKind Kind { get; }
        ThreatPhase Phase { get; }
        bool IsDead { get; }
        Transform Target { get; }
        int HitsLanded { get; }

        void SetTarget(Transform target);
        void Damage(float amount);
    }

    public interface IThreatTrap
    {
        bool IsArmed { get; }
        bool IsPlayerInside { get; }
        float PlayerSpeedMultiplier { get; }

        void Damage(float amount);
    }

    public interface IThreatSlowable
    {
        float SpeedMultiplier { get; }
    }

    public interface IThreatWorld
    {
        int ActiveSeed { get; }
        int ZombieCount { get; }
        IReadOnlyList<Vector3> ZombiePositions { get; }
        IReadOnlyList<Vector3> ThreatPositions { get; }
        int ActiveSwarmSimulations { get; }
        Transform SwarmTarget { get; }
        IReadOnlyList<string> SkipReasons { get; }

        void Regenerate(int seed);
        void Clear();
        int Count(ThreatKind kind);
    }
}
