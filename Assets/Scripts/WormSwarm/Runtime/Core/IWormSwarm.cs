using UnityEngine;

namespace RUSH.WormSwarm
{
    public interface IWormSwarm
    {
        WormSimulation Simulation { get; }
        SwarmAI AI { get; }
        SwarmState State { get; }
        Transform Target { get; }
        bool IsSpawned { get; }
        bool IsDead { get; }
        int Hits { get; }
        int Attacks { get; }
        float LastAttackDamage { get; }

        void Spawn(int wormCount, int pointsPerWorm);
        bool Shoot(Ray ray, float maxDistance, float damage);
    }
}
