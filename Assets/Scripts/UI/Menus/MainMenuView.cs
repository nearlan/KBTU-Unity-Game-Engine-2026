using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RUSH.UI.Menus
{
    public class MainMenuView : MonoBehaviour
    {
        [Header("Scene")]
        [SerializeField] private string gameplaySceneName = "Stage01_Village";

        [Header("Buttons")]
        [SerializeField] private Button continueButton;
        [SerializeField] private TMP_Text continueHintLabel;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Panels & Transitions")]
        [SerializeField] private MenuSettingsPanel settingsPanel;
        [SerializeField] private CanvasGroup fadeOverlay;
        [SerializeField, Min(0.05f)] private float fadeDuration = 0.45f;

        private bool isTransitioning;

        private void Awake()
        {
            if (continueButton != null)
                continueButton.onClick.AddListener(HandleContinueClicked);

            if (newGameButton != null)
                newGameButton.onClick.AddListener(HandleNewGameClicked);

            if (settingsButton != null)
                settingsButton.onClick.AddListener(HandleSettingsClicked);

            if (settingsPanel != null)
                settingsPanel.Closed += RestoreSettingsFocus;

            if (quitButton != null)
                quitButton.onClick.AddListener(HandleQuitClicked);
        }

        private void OnDestroy()
        {
            if (continueButton != null)
                continueButton.onClick.RemoveListener(HandleContinueClicked);

            if (newGameButton != null)
                newGameButton.onClick.RemoveListener(HandleNewGameClicked);

            if (settingsButton != null)
                settingsButton.onClick.RemoveListener(HandleSettingsClicked);

            if (settingsPanel != null)
                settingsPanel.Closed -= RestoreSettingsFocus;

            if (quitButton != null)
                quitButton.onClick.RemoveListener(HandleQuitClicked);
        }

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (settingsPanel != null)
                settingsPanel.Hide();

            RefreshContinueButton();
            if (continueButton != null && continueButton.interactable)
                continueButton.Select();
            else if (newGameButton != null)
                newGameButton.Select();

            if (fadeOverlay != null)
            {
                fadeOverlay.alpha = 1f;
                fadeOverlay.blocksRaycasts = true;
                StartCoroutine(FadeRoutine(1f, 0f));
            }
        }

        private void Update()
        {
            if (isTransitioning || settingsPanel == null || !settingsPanel.IsVisible)
                return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                settingsPanel.Hide();
        }

        public void RefreshContinueButton()
        {
            bool hasSave = HasSaveData();

            if (continueButton != null)
                continueButton.interactable = hasSave;

            if (continueHintLabel != null)
                continueHintLabel.gameObject.SetActive(!hasSave);
        }

        /// <summary>
        /// Hook for the upcoming save system.
        /// Replace with SaveSystem.HasSave() once persistence is implemented.
        /// </summary>
        private static bool HasSaveData()
        {
            return false;
        }

        private void HandleContinueClicked()
        {
            if (isTransitioning || !HasSaveData())
                return;

            // Future hook: request save load before loading gameplay scene.
            StartCoroutine(LoadGameplaySceneRoutine());
        }

        private void HandleNewGameClicked()
        {
            if (isTransitioning)
                return;

            // Future hook: reset active save slot before starting a new game.
            StartCoroutine(LoadGameplaySceneRoutine());
        }

        private void RestoreSettingsFocus()
        {
            if (!isTransitioning && settingsButton != null)
                settingsButton.Select();
        }

        private void HandleSettingsClicked()
        {
            if (isTransitioning || settingsPanel == null)
                return;

            settingsPanel.ToggleVisibility();
        }

        private void HandleQuitClicked()
        {
            if (isTransitioning)
                return;

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private IEnumerator LoadGameplaySceneRoutine()
        {
            isTransitioning = true;

            if (settingsPanel != null)
                settingsPanel.Hide();

            if (!Application.CanStreamedLevelBeLoaded(gameplaySceneName))
            {
                Debug.LogError($"[MainMenuView] Scene '{gameplaySceneName}' is not in Build Settings.");
                isTransitioning = false;
                yield break;
            }

            if (fadeOverlay != null)
                yield return FadeRoutine(fadeOverlay.alpha, 1f);

            // Wait one frame so the black overlay renders before synchronous scene load + world generation.
            yield return null;
            SceneManager.LoadScene(gameplaySceneName, LoadSceneMode.Single);
        }

        private IEnumerator FadeRoutine(float from, float to)
        {
            if (fadeOverlay == null)
                yield break;

            fadeOverlay.blocksRaycasts = true;
            float elapsed = 0f;
            while (elapsed < fadeDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                fadeOverlay.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / fadeDuration));
                yield return null;
            }

            fadeOverlay.alpha = to;
            fadeOverlay.blocksRaycasts = to > 0.01f;
        }
    }
}
