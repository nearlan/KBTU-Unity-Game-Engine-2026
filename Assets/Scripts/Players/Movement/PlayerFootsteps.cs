using UnityEngine;

namespace RUSH.Players.Movement
{
    [RequireComponent(typeof(AudioSource))]
    public class PlayerFootsteps : MonoBehaviour
    {
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private AudioClip walkClip;
        [SerializeField] private AudioClip sprintClip;
        [SerializeField, Min(0f)] private float minimumSpeed = 0.5f;
        [Tooltip("Steps keep playing through ground contact losses shorter than this, in seconds. Running downhill loses contact constantly.")]
        [SerializeField, Min(0f)] private float contactGrace = 0.2f;
        [Tooltip("Fade before the steps stop or change pace, in seconds.")]
        [SerializeField, Min(0f)] private float fadeTime = 0.1f;

        private AudioSource audioSource;
        private float fullVolume;
        private float lastStepTime = float.NegativeInfinity;

        private void Awake()
        {
            audioSource = GetComponent<AudioSource>();
            audioSource.loop = true;
            audioSource.playOnAwake = false;
            fullVolume = audioSource.volume;
        }

        private void Update()
        {
            bool isMoving = movement.enabled && !movement.IsJumping && movement.PlanarSpeed > minimumSpeed;
            if (isMoving && movement.IsGrounded)
                lastStepTime = Time.time;

            bool isWalking = isMoving && Time.time - lastStepTime <= contactGrace;
            AudioClip clip = movement.IsSprinting ? sprintClip : walkClip;

            if (audioSource.isPlaying)
            {
                bool keepPlaying = isWalking && audioSource.clip == clip;
                float step = fadeTime > 0f ? fullVolume * Time.deltaTime / fadeTime : fullVolume;
                audioSource.volume = Mathf.MoveTowards(audioSource.volume, keepPlaying ? fullVolume : 0f, step);
                if (keepPlaying || audioSource.volume > 0f)
                    return;

                audioSource.Stop();
            }

            if (!isWalking)
                return;

            audioSource.clip = clip;
            audioSource.volume = fullVolume;
            audioSource.Play();
        }
    }
}
