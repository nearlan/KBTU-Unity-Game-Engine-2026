using RUSH.Core.Combat;
using RUSH.Core.Interfaces;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Gameplay
{
    public sealed class SwarmAttack
    {
        private readonly WormSimulation simulation;
        private readonly GameObject source;
        private float nextAttackTime;

        public SwarmAttack(WormSimulation simulation, GameObject source)
        {
            this.simulation = simulation;
            this.source = source;
        }

        public int TouchingWorms { get; private set; }
        public float LastDamage { get; private set; }
        public int Attacks { get; private set; }

        public void Update(IDamageable target, Vector3 capsuleStart, Vector3 capsuleEnd, float capsuleRadius, float time)
        {
            TouchingWorms = CountTouching(capsuleStart, capsuleEnd, capsuleRadius, out Vector3 contactPoint);

            WormSwarmSettings settings = simulation.Settings;
            if (target == null || target.IsDead || TouchingWorms == 0 || time < nextAttackTime)
                return;

            nextAttackTime = time + settings.attackCooldown;
            LastDamage = Mathf.Min(settings.attackDamage * TouchingWorms, settings.maxAttackDamage);
            if (LastDamage <= 0f)
                return;

            Vector3 center = (capsuleStart + capsuleEnd) * 0.5f;
            Vector3 direction = center - contactPoint;
            direction.y = 0f;
            Attacks++;
            Vector3 hitDirection = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector3.forward;
            target.TakeDamage(new DamageInfo(LastDamage, contactPoint, hitDirection, source));
        }

        private int CountTouching(Vector3 start, Vector3 end, float radius, out Vector3 contactPoint)
        {
            float reach = simulation.Settings.contactDistance;
            Vector3 segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            Vector3 sum = Vector3.zero;
            int count = 0;

            for (int w = 0; w < simulation.WormCount; w++)
            {
                WormData worm = simulation.Worms[w];
                if (!worm.Alive)
                    continue;

                int head = worm.FirstPoint;
                Vector3 position = simulation.Positions[head];
                float t = lengthSquared > 1e-6f ? Mathf.Clamp01(Vector3.Dot(position - start, segment) / lengthSquared) : 0f;
                float limit = radius + simulation.Radii[head] + reach;
                if ((start + segment * t - position).sqrMagnitude > limit * limit)
                    continue;

                sum += position;
                count++;
            }

            contactPoint = count > 0 ? sum / count : start;
            return count;
        }
    }
}
