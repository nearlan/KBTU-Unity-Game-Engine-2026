using RUSH.Core.Utilities;
using UnityEngine;

namespace RUSH.Level
{
    [DisallowMultipleComponent]
    public sealed class AmbientAudio : MonoBehaviour
    {
        [SerializeField] private CharacterController player;

        [Header("Background")]
        [SerializeField] private AudioClip music;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.15f;
        [SerializeField] private AudioClip wind;
        [SerializeField, Range(0f, 1f)] private float windVolume = 0.1f;
        [SerializeField, Min(0f)] private float fadeInTime = 4f;

        [Header("Distant sounds")]
        [SerializeField] private AudioClip[] distantClips;
        [SerializeField, Range(0f, 1f)] private float distantVolume = 0.25f;
        [Tooltip("Pause between distant sounds, in seconds.")]
        [SerializeField] private Vector2 distantInterval = new(12f, 30f);
        [Tooltip("How far from the player a distant sound appears, in meters.")]
        [SerializeField] private Vector2 distantRange = new(15f, 35f);
        [SerializeField] private Vector2 distantPitch = new(0.94f, 1.06f);

        private AudioSource musicSource;
        private AudioSource windSource;
        private AudioSource distantSource;
        private AudioClip lastDistantClip;
        private float fade;
        private float fadeOutTime = -1f;
        private float nextDistantTime;

        private void Awake()
        {
            musicSource = CreateSource("Music", music, true);
            windSource = CreateSource("Wind", wind, true);
            distantSource = CreateSource("Distant sound", null, false);
            distantSource.spatialBlend = 1f;
            distantSource.dopplerLevel = 0f;
            distantSource.minDistance = 10f;
            distantSource.maxDistance = 80f;
            distantSource.volume = distantVolume;
        }

        private void OnEnable()
        {
            fade = 0f;
            fadeOutTime = -1f;
            ApplyFade();
            musicSource.Play();
            windSource.Play();
            nextDistantTime = Time.time + Random.Range(distantInterval.x, distantInterval.y);
        }

        private void OnDisable()
        {
            musicSource.Stop();
            windSource.Stop();
            distantSource.Stop();
        }

        private void Update()
        {
            if (fadeOutTime >= 0f)
            {
                fade = fadeOutTime > 0f ? Mathf.MoveTowards(fade, 0f, Time.unscaledDeltaTime / fadeOutTime) : 0f;
                ApplyFade();
                return;
            }

            if (fade < 1f)
            {
                fade = fadeInTime > 0f ? Mathf.MoveTowards(fade, 1f, Time.deltaTime / fadeInTime) : 1f;
                ApplyFade();
            }

            if (Time.time >= nextDistantTime)
                PlayDistant();
        }

        public void FadeOut(float duration)
        {
            fadeOutTime = duration;
        }

        private void ApplyFade()
        {
            musicSource.volume = musicVolume * fade;
            windSource.volume = windVolume * fade;
        }

        private void PlayDistant()
        {
            AudioClip clip = distantClips.GetRandom();
            if (clip == lastDistantClip)
                clip = distantClips.GetRandom();

            lastDistantClip = clip;
            nextDistantTime = Time.time + Random.Range(distantInterval.x, distantInterval.y);
            if (clip == null || player == null)
                return;

            float angle = Random.Range(0f, Mathf.PI * 2f);
            float distance = Random.Range(distantRange.x, distantRange.y);
            Vector3 offset = new(Mathf.Cos(angle) * distance, 3f, Mathf.Sin(angle) * distance);

            distantSource.transform.position = player.transform.position + offset;
            distantSource.pitch = Random.Range(distantPitch.x, distantPitch.y);
            distantSource.clip = clip;
            distantSource.Play();
            nextDistantTime += clip.length;
        }

        private AudioSource CreateSource(string label, AudioClip clip, bool loop)
        {
            var source = new GameObject(label).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.priority = loop ? 0 : 160;
            return source;
        }
    }
}
