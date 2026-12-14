using RUSH.Core.Combat;
using RUSH.Core.Interfaces;
using RUSH.Enemies.WormSwarm.Runtime.Combat;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Gameplay
{
    public sealed class SwarmHitDetection : IShootable
    {
        private readonly WormSimulation simulation;
        private readonly SwarmHealth health;

        public SwarmHitDetection(WormSimulation simulation, SwarmHealth health)
        {
            this.simulation = simulation;
            this.health = health;
        }

        public int Hits { get; private set; }

        public bool Raycast(Ray ray, float maxDistance, out ShootableHit hit)
        {
            hit = default;
            if (health.IsDead || !SwarmRaycaster.Raycast(simulation, ray, maxDistance, simulation.Settings.hitRadiusScale,
                    out int worm, out int point, out float distance, out Vector3 normal))
                return false;

            hit = new ShootableHit
            {
                Target = this,
                Point = ray.origin + ray.direction * distance,
                Normal = normal,
                Distance = distance,
                Element = point
            };
            return true;
        }

        public void ApplyHit(in ShootableHit hit, DamageInfo damage)
        {
            int point = hit.Element;
            if (point < 0 || point >= simulation.PointCount)
                return;

            if (health.Damage(simulation.PointWorm[point], point, damage))
                Hits++;
        }
    }
}
