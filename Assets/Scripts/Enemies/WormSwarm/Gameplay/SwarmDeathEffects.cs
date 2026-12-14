using RUSH.Core.Combat;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Gameplay
{
    [DisallowMultipleComponent]
    public class SwarmDeathEffects : MonoBehaviour, ISwarmListener
    {
        [Tooltip("Particle effect played where a worm dies.")]
        [SerializeField] private ParticleSystem deathEffect;
        [Tooltip("Effects that can play at the same time. The oldest one restarts when all are busy.")]
        [SerializeField, Range(1, 32)] private int poolSize = 10;
        [Tooltip("Deaths closer together than this do not spawn an effect, so a burst of fire stays readable.")]
        [SerializeField, Min(0f)] private float minInterval = 0.02f;
        [Tooltip("How much the spray leans along the direction of the killing shot.")]
        [SerializeField, Range(0f, 1f)] private float shotInfluence = 0.5f;
        [SerializeField, Min(0.1f)] private float effectScale = 1f;

        [System.NonSerialized] private WormSimulation simulation;
        [System.NonSerialized] private SwarmHealth health;
        [System.NonSerialized] private ParticleSystem[] pool;
        [System.NonSerialized] private int next;
        [System.NonSerialized] private float lastTime = float.NegativeInfinity;

        public int PlayingEffects
        {
            get
            {
                int playing = 0;
                if (pool == null)
                    return playing;

                foreach (ParticleSystem effect in pool)
                {
                    if (effect.isPlaying)
                        playing++;
                }

                return playing;
            }
        }

        public void Bind(WormSimulation target, SwarmHealth targetHealth)
        {
            Unbind();
            EnsurePool();

            simulation = target;
            health = targetHealth;
            health.WormKilled += HandleWormKilled;
        }

        public void Unbind()
        {
            if (health != null)
                health.WormKilled -= HandleWormKilled;

            simulation = null;
            health = null;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void HandleWormKilled(int worm, DamageInfo damage)
        {
            if (simulation == null || pool == null || Time.time - lastTime < minInterval)
                return;

            lastTime = Time.time;
            WormData data = simulation.Worms[worm];
            Vector3 center = simulation.Positions[data.FirstPoint + data.PointCount / 2];
            Vector3 shot = damage.Direction.sqrMagnitude > 1e-6f ? damage.Direction.normalized : Vector3.zero;
            Vector3 direction = simulation.Up + shot * shotInfluence;
            if (direction.sqrMagnitude < 1e-6f)
                direction = simulation.Up;

            ParticleSystem effect = pool[next];
            next = (next + 1) % pool.Length;
            effect.transform.SetPositionAndRotation(center, Quaternion.LookRotation(direction.normalized));
            effect.Clear(true);
            effect.Play(true);
        }

        private void EnsurePool()
        {
            if (pool != null || deathEffect == null)
                return;

            string prefix = deathEffect.name + "_";
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (child.name.StartsWith(prefix, System.StringComparison.Ordinal))
                    Destroy(child);
            }

            pool = new ParticleSystem[Mathf.Max(1, poolSize)];
            for (int i = 0; i < pool.Length; i++)
            {
                ParticleSystem effect = Instantiate(deathEffect, transform);
                effect.name = prefix + i;
                effect.transform.localScale = Vector3.one * effectScale;
                effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                pool[i] = effect;
            }
        }
    }
}
