using UnityEngine;

namespace RUSH.UI.Menus
{
    public static class MenuSounds
    {
        private const float HoverVolume = 0.35f;
        private const float ClickVolume = 0.5f;

        private static AudioSource source;
        private static AudioClip hoverClip;
        private static AudioClip clickClip;

        public static void PlayHover()
        {
            EnsureSource();
            Play(hoverClip, HoverVolume);
        }

        public static void PlayClick()
        {
            EnsureSource();
            Play(clickClip, ClickVolume);
        }

        private static void Play(AudioClip clip, float volume)
        {
            if (clip != null)
                source.PlayOneShot(clip, volume);
        }

        private static void EnsureSource()
        {
            if (source != null)
                return;

            var host = new GameObject("Menu Sounds");
            Object.DontDestroyOnLoad(host);
            source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.ignoreListenerPause = true;

            hoverClip = Resources.Load<AudioClip>("Sounds/UI/S_UI_Hover");
            clickClip = Resources.Load<AudioClip>("Sounds/UI/S_UI_Click");
        }
    }
}
