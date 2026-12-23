using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RUSH.UI.Menus
{
    public class MenuSettingsPanel : MonoBehaviour
    {
        private const string VolumePrefKey = "rush.settings.volume";
        private const string FullscreenPrefKey = "rush.settings.fullscreen";

        [SerializeField] private Slider volumeSlider;
        [SerializeField] private TMP_Text volumeValueLabel;
        [SerializeField] private Toggle fullscreenToggle;
        [SerializeField] private TMP_Text fullscreenValueLabel;
        [SerializeField] private Button closeButton;

        public bool IsVisible => gameObject.activeSelf;

        public event System.Action Closed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplySavedSettingsOnStartup()
        {
            float savedVolume = PlayerPrefs.GetFloat(VolumePrefKey, 1f);
            AudioListener.volume = Mathf.Clamp01(savedVolume);

            if (PlayerPrefs.HasKey(FullscreenPrefKey))
                Screen.fullScreen = PlayerPrefs.GetInt(FullscreenPrefKey, 1) == 1;
        }

        private void Awake()
        {
            if (volumeSlider != null)
                volumeSlider.onValueChanged.AddListener(HandleVolumeChanged);

            if (fullscreenToggle != null)
                fullscreenToggle.onValueChanged.AddListener(HandleFullscreenChanged);

            if (closeButton != null)
                closeButton.onClick.AddListener(Hide);
        }

        private void OnDestroy()
        {
            if (volumeSlider != null)
                volumeSlider.onValueChanged.RemoveListener(HandleVolumeChanged);

            if (fullscreenToggle != null)
                fullscreenToggle.onValueChanged.RemoveListener(HandleFullscreenChanged);

            if (closeButton != null)
                closeButton.onClick.RemoveListener(Hide);
        }

        public void Show()
        {
            SyncControlsFromCurrentState();
            gameObject.SetActive(true);
            if (volumeSlider != null)
                volumeSlider.Select();
        }

        public void Hide()
        {
            if (!IsVisible)
                return;

            gameObject.SetActive(false);
            Closed?.Invoke();
        }

        public void ToggleVisibility()
        {
            if (IsVisible)
                Hide();
            else
                Show();
        }

        public static float CurrentVolume => Mathf.Clamp01(PlayerPrefs.GetFloat(VolumePrefKey, AudioListener.volume));

        public static bool CurrentFullscreen => PlayerPrefs.HasKey(FullscreenPrefKey)
            ? PlayerPrefs.GetInt(FullscreenPrefKey, 1) == 1
            : Screen.fullScreen;

        public static void SetVolume(float value)
        {
            float clamped = Mathf.Clamp01(value);
            AudioListener.volume = clamped;
            PlayerPrefs.SetFloat(VolumePrefKey, clamped);
            PlayerPrefs.Save();
        }

        public static void SetFullscreen(bool isFullscreen)
        {
            Screen.fullScreen = isFullscreen;
            PlayerPrefs.SetInt(FullscreenPrefKey, isFullscreen ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static string FormatVolume(float volume) => $"{Mathf.RoundToInt(Mathf.Clamp01(volume) * 100f)}%";

        public static string FormatFullscreen(bool isFullscreen) => isFullscreen ? "Вкл" : "Выкл";

        private void SyncControlsFromCurrentState()
        {
            float volume = CurrentVolume;
            AudioListener.volume = volume;

            if (volumeSlider != null)
                volumeSlider.SetValueWithoutNotify(volume);

            UpdateVolumeLabel(volume);

            bool isFullscreen = CurrentFullscreen;

            if (fullscreenToggle != null)
                fullscreenToggle.SetIsOnWithoutNotify(isFullscreen);

            UpdateFullscreenLabel(isFullscreen);
        }

        private void HandleVolumeChanged(float value)
        {
            SetVolume(value);
            UpdateVolumeLabel(value);
        }

        private void HandleFullscreenChanged(bool isFullscreen)
        {
            SetFullscreen(isFullscreen);
            UpdateFullscreenLabel(isFullscreen);
        }

        private void UpdateVolumeLabel(float volume)
        {
            if (volumeValueLabel != null)
                volumeValueLabel.text = FormatVolume(volume);
        }

        private void UpdateFullscreenLabel(bool isFullscreen)
        {
            if (fullscreenValueLabel != null)
                fullscreenValueLabel.text = FormatFullscreen(isFullscreen);
        }
    }
}
