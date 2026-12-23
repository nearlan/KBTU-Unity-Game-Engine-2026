using RUSH.Core.Combat;
using RUSH.Saving;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RUSH.UI.Menus
{
    public class GameOverView : MonoBehaviour
    {
        private static readonly int ActiveBool = Animator.StringToHash("Active");
        private static readonly Color SurvivalTimeColor = new(0.92f, 0.90f, 0.85f, 0.70f);

        [SerializeField] private Entity target;
        [SerializeField] private Animator hudAnimator;
        [SerializeField] private Animator fadeAnimator;
        [SerializeField] private CanvasGroup labelGroup;
        [SerializeField, Min(0f)] private float labelDelay = 0.6f;
        [SerializeField, Min(0.1f)] private float labelFadeSpeed = 3f;
        [SerializeField] private string mainMenuSceneName = "MainMenu";

        private bool isGameOver;
        private bool isLoading;
        private bool buttonsBuilt;
        private float labelTimer;
        private TMP_Text survivalTimeText;
        private Button restartButton;
        private Button menuButton;

        private void Awake()
        {
            EnsurePauseMenu();

            if (labelGroup == null)
                return;

            labelGroup.alpha = 0f;
            labelGroup.interactable = false;
            labelGroup.blocksRaycasts = false;
        }

        private void EnsurePauseMenu()
        {
            PauseMenuView pauseMenu = GetComponent<PauseMenuView>();
            if (pauseMenu == null)
                pauseMenu = gameObject.AddComponent<PauseMenuView>();

            pauseMenu.Initialize(target, HeaderFont(), mainMenuSceneName);
        }

        private TMP_FontAsset HeaderFont()
        {
            TMP_Text header = labelGroup != null ? labelGroup.GetComponent<TMP_Text>() : null;
            return header != null ? header.font : null;
        }

        private void OnEnable()
        {
            if (target != null)
                target.Died += HandleDied;
        }

        private void OnDisable()
        {
            if (target != null)
                target.Died -= HandleDied;
        }

        private void HandleDied(Entity entity)
        {
            isGameOver = true;
            labelTimer = labelDelay;
            float survivedSeconds = StageSave.ElapsedTime;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (hudAnimator != null)
                hudAnimator.SetBool(ActiveBool, false);

            if (fadeAnimator != null)
                fadeAnimator.SetBool(ActiveBool, true);

            EnsureButtons();

            if (survivalTimeText != null)
                survivalTimeText.text = $"ВРЕМЯ ВЫЖИВАНИЯ  {PauseMenuView.FormatSurvivalTime(survivedSeconds)}";
        }

        private void Update()
        {
            if (!isGameOver || labelGroup == null)
                return;

            if (labelTimer > 0f)
            {
                labelTimer -= Time.unscaledDeltaTime;
                return;
            }

            labelGroup.alpha = Mathf.MoveTowards(labelGroup.alpha, 1f, labelFadeSpeed * Time.unscaledDeltaTime);

            if (!labelGroup.interactable && labelGroup.alpha >= 0.5f)
            {
                labelGroup.interactable = true;
                labelGroup.blocksRaycasts = true;
                (restartButton.interactable ? restartButton : menuButton).Select();
            }
        }

        private void EnsureButtons()
        {
            if (buttonsBuilt || labelGroup == null)
                return;

            buttonsBuilt = true;

            Canvas parentCanvas = labelGroup.GetComponentInParent<Canvas>();
            if (parentCanvas != null && !parentCanvas.TryGetComponent(out GraphicRaycaster _))
                parentCanvas.gameObject.AddComponent<GraphicRaycaster>();

            RectTransform labelRect = labelGroup.GetComponent<RectTransform>();
            if (labelRect != null)
                labelRect.anchoredPosition = new Vector2(0f, 110f);

            TMP_FontAsset font = HeaderFont();
            Vector2 topCenter = new(0.5f, 1f);

            survivalTimeText = MenuUi.CreateText("SurvivalTime", labelGroup.transform, string.Empty, font, 24f,
                SurvivalTimeColor, TextAlignmentOptions.Center);
            MenuUi.Place(survivalTimeText.rectTransform, MenuUi.Center, MenuUi.Center, topCenter,
                new Vector2(0f, -86f), new Vector2(420f, 36f));

            RectTransform buttons = MenuUi.CreateRect("GameOverButtons", labelGroup.transform);
            MenuUi.Place(buttons, MenuUi.Center, MenuUi.Center, topCenter, new Vector2(0f, -140f), new Vector2(400f, 156f));
            MenuUi.AddVerticalLayout(buttons, 16f);

            restartButton = CreateButton("RestartButton", "НАЧАТЬ ЗАНОВО", buttons, font, true);
            restartButton.interactable = CanRestart();
            restartButton.onClick.AddListener(HandleRestartClicked);

            menuButton = CreateButton("MainMenuButton", "В ГЛАВНОЕ МЕНЮ", buttons, font, false);
            menuButton.onClick.AddListener(HandleMainMenuClicked);
        }

        private static Button CreateButton(string name, string text, Transform parent, TMP_FontAsset font, bool isPrimary)
        {
            Button button = MenuUi.CreateButton(name, parent, isPrimary, 0.1f);
            Image accentBar = MenuUi.CreateAccentBar(button.transform, 6f, 16f);

            TMP_Text label = MenuUi.CreateText("Label", button.transform, text, font, 30f,
                isPrimary ? MenuUi.AccentColor : MenuUi.TextColor, TextAlignmentOptions.Center);
            MenuUi.Stretch(label.rectTransform);

            button.gameObject.AddComponent<MenuButtonHover>().Configure(label.rectTransform, accentBar, isPrimary, 6f);
            return button;
        }

        private static bool CanRestart()
        {
            int index = SceneManager.GetActiveScene().buildIndex;
            return index >= 0 && Application.CanStreamedLevelBeLoaded(index);
        }

        private void HandleRestartClicked()
        {
            if (isLoading || !CanRestart())
                return;

            isLoading = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex, LoadSceneMode.Single);
        }

        private void HandleMainMenuClicked()
        {
            if (isLoading)
                return;

            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogError($"[GameOverView] Scene '{mainMenuSceneName}' is not in Build Settings.");
                return;
            }

            isLoading = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SceneManager.LoadScene(mainMenuSceneName, LoadSceneMode.Single);
        }
    }
}
