using System;
using RUSH.Core.Combat;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using RUSH.Enemies.WormSwarm.Runtime.Rendering;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Gameplay
{
    public sealed class SwarmHealth
    {
        private const float NeighborImpulse = 0.5f;

        private readonly WormSimulation simulation;
        private readonly WormMeshRenderer meshRenderer;

        public SwarmHealth(WormSimulation simulation, WormMeshRenderer meshRenderer)
        {
            this.simulation = simulation;
            this.meshRenderer = meshRenderer;
        }

        public event Action<int, DamageInfo> WormKilled;
        public event Action Died;

        public bool IsDead => simulation.AliveCount == 0;
        public int AliveCount => simulation.AliveCount;

        public bool Damage(int worm, int point, DamageInfo damage)
        {
            if (worm < 0 || worm >= simulation.WormCount)
                return false;

            ref WormData data = ref simulation.Worms[worm];
            if (!data.Alive || damage.Amount <= 0f)
                return false;

            ApplyImpulse(data, point, damage.Direction);
            data.Health -= damage.Amount;
            if (data.Health > 0f)
                return true;

            simulation.Kill(worm);
            meshRenderer.MarkTopologyDirty();
            WormKilled?.Invoke(worm, damage);

            if (simulation.AliveCount == 0)
                Died?.Invoke();

            return true;
        }

        private void ApplyImpulse(WormData worm, int point, Vector3 direction)
        {
            float impulse = simulation.Settings.hitImpulse * simulation.LastSubstep(worm);
            if (impulse <= 0f)
                return;

            Vector3 push = direction.normalized * impulse;
            for (int i = worm.FirstPoint; i < worm.FirstPoint + worm.PointCount; i++)
                simulation.Previous[i] -= i == point ? push : push * NeighborImpulse;
        }
    }
}
