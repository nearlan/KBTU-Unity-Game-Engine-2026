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

        private static readonly Color ButtonColor = new(0.16f, 0.17f, 0.15f, 0.95f);
        private static readonly Color PrimaryButtonColor = new(0.22f, 0.23f, 0.19f, 0.98f);
        private static readonly Color AccentColor = new(0.96f, 0.78f, 0.25f, 1f);
        private static readonly Color TextColor = new(0.92f, 0.90f, 0.85f, 1f);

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

            TMP_Text headerText = labelGroup != null ? labelGroup.GetComponent<TMP_Text>() : null;
            TMP_FontAsset font = headerText != null ? headerText.font : null;
            pauseMenu.Initialize(target, font, mainMenuSceneName);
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

            TMP_Text headerText = labelGroup.GetComponent<TMP_Text>();
            TMP_FontAsset font = headerText != null ? headerText.font : null;

            GameObject timeObj = new("SurvivalTime", typeof(RectTransform), typeof(TextMeshProUGUI));
            timeObj.layer = labelGroup.gameObject.layer;
            RectTransform timeRect = (RectTransform)timeObj.transform;
            timeRect.SetParent(labelGroup.transform, false);
            timeRect.anchorMin = timeRect.anchorMax = new Vector2(0.5f, 0.5f);
            timeRect.pivot = new Vector2(0.5f, 1f);
            timeRect.anchoredPosition = new Vector2(0f, -86f);
            timeRect.sizeDelta = new Vector2(420f, 36f);
            survivalTimeText = timeObj.GetComponent<TextMeshProUGUI>();
            if (font != null)
                survivalTimeText.font = font;
            survivalTimeText.fontSize = 24f;
            survivalTimeText.color = new Color(0.92f, 0.90f, 0.85f, 0.70f);
            survivalTimeText.alignment = TextAlignmentOptions.Center;
            survivalTimeText.raycastTarget = false;

            GameObject container = new("GameOverButtons", typeof(RectTransform), typeof(VerticalLayoutGroup));
            container.layer = labelGroup.gameObject.layer;
            RectTransform rect = (RectTransform)container.transform;
            rect.SetParent(labelGroup.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -140f);
            rect.sizeDelta = new Vector2(400f, 156f);

            VerticalLayoutGroup layout = container.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 16f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            restartButton = CreateButton("RestartButton", "НАЧАТЬ ЗАНОВО", rect, font, true);
            restartButton.interactable = CanRestart();
            restartButton.onClick.AddListener(HandleRestartClicked);

            menuButton = CreateButton("MainMenuButton", "В ГЛАВНОЕ МЕНЮ", rect, font, false);
            menuButton.onClick.AddListener(HandleMainMenuClicked);
        }

        private static Button CreateButton(string name, string text, Transform parent, TMP_FontAsset font, bool isPrimary)
        {
            GameObject btnObj = new(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnObj.layer = parent.gameObject.layer;
            btnObj.transform.SetParent(parent, false);

            btnObj.GetComponent<LayoutElement>().preferredHeight = 66f;

            Image bg = btnObj.GetComponent<Image>();
            bg.color = isPrimary ? PrimaryButtonColor : ButtonColor;

            GameObject barObj = new("AccentBar", typeof(RectTransform), typeof(Image));
            barObj.layer = btnObj.layer;
            RectTransform barRect = (RectTransform)barObj.transform;
            barRect.SetParent(btnObj.transform, false);
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(0f, 1f);
            barRect.pivot = new Vector2(0f, 0.5f);
            barRect.anchoredPosition = new Vector2(6f, 0f);
            barRect.sizeDelta = new Vector2(6f, -16f);

            Image barImage = barObj.GetComponent<Image>();
            barImage.color = AccentColor;
            barImage.raycastTarget = false;

            Button button = btnObj.GetComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.highlightedColor = new Color(1.1f, 1.06f, 0.96f, 1f);
            colors.pressedColor = new Color(0.74f, 0.71f, 0.64f, 1f);
            colors.colorMultiplier = 1.1f;
            colors.fadeDuration = 0.1f;
            button.colors = colors;

            GameObject labelObj = new("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObj.layer = btnObj.layer;
            RectTransform labelRect = (RectTransform)labelObj.transform;
            labelRect.SetParent(btnObj.transform, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            TextMeshProUGUI tmp = labelObj.GetComponent<TextMeshProUGUI>();
            if (font != null)
                tmp.font = font;
            tmp.text = text;
            tmp.fontSize = 30f;
            tmp.color = isPrimary ? AccentColor : TextColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;

            MenuButtonHover hover = btnObj.AddComponent<MenuButtonHover>();
            hover.Configure(labelRect, barImage, isPrimary, 6f);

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
