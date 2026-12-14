using RUSH.Core.Combat;
using RUSH.Core.Utilities;
using RUSH.Enemies.WormSwarm.Runtime.Core;
using UnityEngine;

namespace RUSH.Enemies.WormSwarm.Gameplay
{
    [DisallowMultipleComponent]
    public class SwarmAudio : MonoBehaviour, ISwarmListener
    {
        private const float SilentVolume = 0.001f;
        private const float SnapDistance = 6f;
        private const string CrawlPrefix = "CrawlEmitter_";
        private const string DeathPrefix = "DeathVoice_";

        [Header("Crawl")]
        [Tooltip("Looping crawl sound. One emitter follows each group of worms.")]
        [SerializeField] private AudioClip crawlLoop;
        [SerializeField, Range(0f, 1f)] private float crawlVolume = 1f;
        [Tooltip("Crawl loudness of a group that writhes in place, relative to a group crawling at full speed.")]
        [SerializeField, Range(0f, 1f)] private float idleCrawlLevel = 0.35f;
        [Tooltip("A group of this many worms plays the crawl sound at full volume.")]
        [SerializeField, Min(1)] private int wormsForFullVolume = 40;
        [Tooltip("Time for the crawl volume to follow the colony's activity, in seconds.")]
        [SerializeField, Min(0.01f)] private float volumeSmoothing = 0.3f;
        [Tooltip("Range of the base pitch, picked once per emitter.")]
        [SerializeField] private Vector2 crawlPitch = new(0.9f, 1.1f);
        [Tooltip("How far the pitch of each emitter drifts around its base pitch.")]
        [SerializeField, Range(0f, 0.3f)] private float crawlPitchWander = 0.06f;
        [Tooltip("How fast the pitch drifts. Lower values give slower, smoother changes.")]
        [SerializeField, Min(0.01f)] private float crawlPitchWanderRate = 0.3f;
        [SerializeField, Range(1, 8)] private int maxCrawlEmitters = 4;

        [Header("Death")]
        [SerializeField] private AudioClip[] deathClips;
        [SerializeField, Range(0f, 1f)] private float deathVolume = 0.85f;
        [SerializeField] private Vector2 deathPitch = new(0.85f, 1.2f);
        [Tooltip("Death sounds that can play at the same time.")]
        [SerializeField, Range(1, 16)] private int deathVoices = 6;
        [Tooltip("Deaths closer together than this are not voiced, so a burst of fire does not stack dozens of sounds.")]
        [SerializeField, Min(0f)] private float minDeathInterval = 0.05f;

        [Header("3D Audio")]
        [SerializeField, Min(0.1f)] private float minDistance = 2.5f;
        [SerializeField, Min(1f)] private float maxDistance = 30f;

        [System.NonSerialized] private WormSimulation simulation;
        [System.NonSerialized] private SwarmHealth health;
        [System.NonSerialized] private AudioSource[] crawlSources;
        [System.NonSerialized] private float[] basePitches;
        [System.NonSerialized] private float[] pitchSeeds;
        [System.NonSerialized] private AudioSource[] deathSources;
        [System.NonSerialized] private Vector3[] previousHeads;
        [System.NonSerialized] private Vector3[] groupSums;
        [System.NonSerialized] private float[] groupSpeeds;
        [System.NonSerialized] private int[] groupCounts;
        [System.NonSerialized] private int nextDeathVoice;
        [System.NonSerialized] private float lastDeathTime = float.NegativeInfinity;

        public int PlayingCrawlEmitters
        {
            get
            {
                int playing = 0;
                if (crawlSources == null)
                    return playing;

                foreach (AudioSource source in crawlSources)
                {
                    if (source.isPlaying && source.volume > SilentVolume)
                        playing++;
                }

                return playing;
            }
        }

        public void Bind(WormSimulation target, SwarmHealth targetHealth)
        {
            Unbind();
            EnsureSources();

            simulation = target;
            health = targetHealth;
            health.WormKilled += HandleWormKilled;

            previousHeads = new Vector3[simulation.WormCount];
            for (int w = 0; w < simulation.WormCount; w++)
                previousHeads[w] = simulation.HeadPosition(w);
        }

        public void Unbind()
        {
            if (health != null)
                health.WormKilled -= HandleWormKilled;

            simulation = null;
            health = null;
            previousHeads = null;
        }

        private void OnDestroy()
        {
            Unbind();
        }

        private void Update()
        {
            if (crawlSources == null)
                return;

            int emitters = crawlSources.Length;
            for (int g = 0; g < emitters; g++)
            {
                groupSums[g] = Vector3.zero;
                groupSpeeds[g] = 0f;
                groupCounts[g] = 0;
            }

            float deltaTime = Time.deltaTime;
            if (simulation != null && deltaTime > 0f)
                Accumulate(emitters, 1f / deltaTime);

            float blend = 1f - Mathf.Exp(-deltaTime / volumeSmoothing);
            float referenceSpeed = simulation != null ? Mathf.Max(0.01f, simulation.Settings.moveSpeed) : 1f;
            for (int g = 0; g < emitters; g++)
                UpdateEmitter(crawlSources[g], g, referenceSpeed, blend);
        }

        private void Accumulate(int emitters, float inverseDeltaTime)
        {
            WormData[] worms = simulation.Worms;
            for (int w = 0; w < simulation.WormCount; w++)
            {
                if (!worms[w].Alive)
                    continue;

                Vector3 head = simulation.HeadPosition(w);
                int group = Mathf.Clamp(worms[w].Group, 0, emitters - 1);
                groupSums[group] += head;
                groupSpeeds[group] += (head - previousHeads[w]).magnitude * inverseDeltaTime;
                groupCounts[group]++;
                previousHeads[w] = head;
            }
        }

        private void UpdateEmitter(AudioSource source, int group, float referenceSpeed, float blend)
        {
            int count = groupCounts[group];
            float target = 0f;
            if (count > 0)
            {
                Vector3 center = groupSums[group] / count;
                float activity = Mathf.Clamp01(groupSpeeds[group] / count / referenceSpeed);
                float size = Mathf.Sqrt(Mathf.Clamp01(count / (float)wormsForFullVolume));
                target = crawlVolume * size * Mathf.Lerp(idleCrawlLevel, 1f, activity);

                bool snap = source.volume <= SilentVolume || (source.transform.position - center).sqrMagnitude > SnapDistance * SnapDistance;
                source.transform.position = snap ? center : Vector3.Lerp(source.transform.position, center, blend);
            }

            source.volume = Mathf.Lerp(source.volume, target, blend);
            float drift = Mathf.PerlinNoise(pitchSeeds[group], Time.time * crawlPitchWanderRate) * 2f - 1f;
            source.pitch = Mathf.Max(0.1f, basePitches[group] + drift * crawlPitchWander);

            if (target > SilentVolume && !source.isPlaying && source.clip != null)
            {
                source.time = Random.Range(0f, source.clip.length);
                source.Play();
            }
            else if (target <= SilentVolume && source.volume <= SilentVolume && source.isPlaying)
            {
                source.Stop();
            }
        }

        private void HandleWormKilled(int worm, DamageInfo damage)
        {
            if (simulation == null || Time.time - lastDeathTime < minDeathInterval)
                return;

            AudioClip clip = deathClips.GetRandom();
            if (clip == null)
                return;

            lastDeathTime = Time.time;
            WormData data = simulation.Worms[worm];
            AudioSource source = deathSources[nextDeathVoice];
            nextDeathVoice = (nextDeathVoice + 1) % deathSources.Length;

            source.transform.position = simulation.Positions[data.FirstPoint + data.PointCount / 2];
            source.pitch = RandomIn(deathPitch);
            source.clip = clip;
            source.volume = deathVolume;
            source.Play();
        }

        private void EnsureSources()
        {
            if (crawlSources != null)
                return;

            RemoveEmitters(CrawlPrefix, DeathPrefix);
            crawlSources = new AudioSource[Mathf.Max(1, maxCrawlEmitters)];
            basePitches = new float[crawlSources.Length];
            pitchSeeds = new float[crawlSources.Length];
            groupSums = new Vector3[crawlSources.Length];
            groupSpeeds = new float[crawlSources.Length];
            groupCounts = new int[crawlSources.Length];
            for (int i = 0; i < crawlSources.Length; i++)
            {
                AudioSource source = CreateSource(CrawlPrefix + i);
                source.clip = crawlLoop;
                source.loop = true;
                source.volume = 0f;
                basePitches[i] = RandomIn(crawlPitch);
                pitchSeeds[i] = Random.Range(0f, 1000f);
                source.pitch = basePitches[i];
                crawlSources[i] = source;
            }

            deathSources = new AudioSource[Mathf.Max(1, deathVoices)];
            for (int i = 0; i < deathSources.Length; i++)
                deathSources[i] = CreateSource(DeathPrefix + i);
        }

        private void RemoveEmitters(params string[] prefixes)
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                foreach (string prefix in prefixes)
                {
                    if (child.name.StartsWith(prefix, System.StringComparison.Ordinal))
                    {
                        Destroy(child.gameObject);
                        break;
                    }
                }
            }
        }

        private AudioSource CreateSource(string sourceName)
        {
            GameObject emitter = new(sourceName);
            emitter.transform.SetParent(transform, false);
            AudioSource source = emitter.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = minDistance;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            return source;
        }

        private static float RandomIn(Vector2 range)
        {
            return Random.Range(Mathf.Min(range.x, range.y), Mathf.Max(range.x, range.y));
        }
    }
}
