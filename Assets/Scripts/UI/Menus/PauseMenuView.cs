using RUSH.Core.Combat;
using RUSH.Players;
using RUSH.Players.Interaction;
using RUSH.Players.Movement;
using RUSH.Saving;
using RUSH.UI.Crafting;
using RUSH.UI.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RUSH.UI.Menus
{
    [DisallowMultipleComponent]
    public sealed class PauseMenuView : MonoBehaviour
    {
        private static readonly Color BackdropColor = new(0f, 0f, 0f, 0.55f);
        private static readonly Color PanelColor = new(0.07f, 0.08f, 0.07f, 0.94f);
        private static readonly Color DisabledButtonColor = new(0.12f, 0.13f, 0.11f, 0.62f);
        private static readonly Color MutedTextColor = new(0.92f, 0.90f, 0.85f, 0.55f);
        private static readonly Color SliderTrackColor = new(0.16f, 0.17f, 0.15f, 1f);

        private Entity owner;
        private PlayerLook look;
        private PlayerMovement movement;
        private PlayerWeaponHandler weapons;
        private InventoryWindow inventoryWindow;
        private CraftingWindow craftingWindow;

        private TMP_FontAsset uiFont;
        private TMP_FontAsset headerFont;
        private TMP_FontAsset bodyFont;
        private Sprite panelSprite;
        private Sprite buttonSprite;
        private Sprite dividerSprite;
        private string mainMenuSceneName = "MainMenu";

        private GameObject canvasRoot;
        private GameObject mainPanel;
        private GameObject settingsPanel;
        private TMP_Text survivalTimeLabel;
        private Button saveButton;
        private Button resumeButton;
        private Button settingsButton;
        private TMP_Text saveBadgeText;
        private TMP_Text saveLabel;
        private Slider volumeSlider;
        private TMP_Text volumeValueLabel;
        private Toggle fullscreenToggle;
        private TMP_Text fullscreenValueLabel;

        private bool isLoading;
        private bool uiBuilt;
        private bool craftingWasOpen;
        private bool inventoryWasOpen;

        public static bool IsGamePaused { get; private set; }
        public bool IsPaused { get; private set; }

        private bool IsCraftingOpen => craftingWindow != null && craftingWindow.IsOpen;
        private bool IsInventoryOpen => inventoryWindow != null && inventoryWindow.IsOpen;

        public static string FormatSurvivalTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int mins = total / 60;
            int secs = total % 60;
            return $"{mins:00}:{secs:00}";
        }

        public void Initialize(Entity targetEntity, TMP_FontAsset fontAsset, string menuSceneName)
        {
            if (targetEntity != null)
                owner = targetEntity;

            if (fontAsset != null)
                uiFont = fontAsset;

            if (!string.IsNullOrEmpty(menuSceneName))
                mainMenuSceneName = menuSceneName;

            CacheReferences();
        }

        private void Awake()
        {
            CacheReferences();
        }

        private void OnEnable()
        {
            if (owner != null)
                owner.Died += HandleOwnerDied;
        }

        private void OnDisable()
        {
            if (owner != null)
                owner.Died -= HandleOwnerDied;

            ClosePauseMenu();
        }

        private void OnDestroy()
        {
            ClosePauseMenu();

            if (canvasRoot != null)
                Destroy(canvasRoot);
        }

        private void Update()
        {
            if (isLoading)
                return;

            bool escapePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
            bool gamepadStartPressed = Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
            bool gamepadBackPressed = Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;

            if (!escapePressed && !gamepadStartPressed && !(IsPaused && gamepadBackPressed))
                return;

            if (owner != null && owner.IsDead)
                return;

            if (IsCraftingOpen || craftingWasOpen)
                return;

            if (IsPaused)
                StepBack();
            else if (IsInventoryOpen)
                inventoryWindow.SetOpen(false);
            else if (!inventoryWasOpen)
                Pause();
        }

        private void LateUpdate()
        {
            craftingWasOpen = IsCraftingOpen;
            inventoryWasOpen = IsInventoryOpen;
        }

        private void StepBack()
        {
            if (settingsPanel != null && settingsPanel.activeSelf)
                ShowMainPausePanel();
            else
                Resume();
        }

        public void Pause()
        {
            if (IsPaused || isLoading || (owner != null && owner.IsDead))
                return;

            CacheReferences();
            EnsureUI();

            SetPaused(true);
            SetInputBlocked(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (survivalTimeLabel != null)
                survivalTimeLabel.text = $"ВРЕМЯ ВЫЖИВАНИЯ  {FormatSurvivalTime(StageSave.ElapsedTime)}";

            RefreshSaveButtonState();
            canvasRoot.SetActive(true);
            resumeButton.Select();
        }

        public void Resume()
        {
            if (!IsPaused)
                return;

            ClosePauseMenu();
            if (owner == null || !owner.IsDead)
                SetInputBlocked(false);
        }

        private void ClosePauseMenu()
        {
            if (!IsPaused)
                return;

            SetPaused(false);
            if (canvasRoot != null)
                canvasRoot.SetActive(false);
        }

        private void SetPaused(bool paused)
        {
            IsPaused = paused;
            IsGamePaused = paused;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;
        }

        private void SetInputBlocked(bool blocked)
        {
            if (movement != null)
                movement.InputBlocked = blocked;

            if (weapons != null)
                weapons.InputBlocked = blocked;

            if (look != null)
                look.InputBlocked = blocked;
        }

        private static bool CanSave()
        {
            return StageSave.Current != null && StageSave.Current.CanSave;
        }

        private void HandleSaveClicked()
        {
            if (!CanSave())
                return;

            ShowSaveBadge(StageSave.Current.Save() ? "СОХРАНЕНО" : "ОШИБКА");
        }

        private void ShowSaveBadge(string text)
        {
            if (saveBadgeText == null)
                return;

            saveBadgeText.text = text;
            saveBadgeText.gameObject.SetActive(true);
        }

        private void HandleSettingsClicked()
        {
            SyncSettingsControls();

            if (mainPanel != null)
                mainPanel.SetActive(false);

            if (settingsPanel != null)
                settingsPanel.SetActive(true);

            volumeSlider.Select();
        }

        private void ShowMainPausePanel()
        {
            if (settingsPanel != null)
                settingsPanel.SetActive(false);

            if (mainPanel != null)
                mainPanel.SetActive(true);

            settingsButton.Select();
        }

        private void HandleMainMenuClicked()
        {
            if (isLoading)
                return;

            if (!Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                Debug.LogError($"[PauseMenuView] Scene '{mainMenuSceneName}' is not in Build Settings.");
                return;
            }

            isLoading = true;
            SetPaused(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            SceneManager.LoadScene(mainMenuSceneName, LoadSceneMode.Single);
        }

        private void HandleOwnerDied(Entity entity) => ClosePauseMenu();

        private void CacheReferences()
        {
            Player player = GetComponentInParent<Player>();
            if (player == null)
                return;

            if (owner == null)
                owner = player;

            if (look == null)
                look = player.GetComponent<PlayerLook>();

            if (movement == null)
                movement = player.GetComponent<PlayerMovement>();

            if (weapons == null)
                weapons = player.GetComponent<PlayerWeaponHandler>();

            if (inventoryWindow == null)
                inventoryWindow = player.GetComponentInChildren<InventoryWindow>(true);

            if (craftingWindow == null)
                craftingWindow = player.GetComponentInChildren<CraftingWindow>(true);
        }

        private void RefreshSaveButtonState()
        {
            if (saveButton == null)
                return;

            bool canSave = CanSave();
            saveButton.interactable = canSave;

            Image bg = saveButton.GetComponent<Image>();
            if (bg != null)
                bg.color = canSave ? MenuUi.ButtonColor : DisabledButtonColor;

            if (saveLabel != null)
                saveLabel.color = canSave ? MenuUi.TextColor : MutedTextColor;

            if (canSave && saveBadgeText != null)
                saveBadgeText.gameObject.SetActive(false);
            else
                ShowSaveBadge("НЕДОСТУПНО");
        }

        private void SyncSettingsControls()
        {
            float volume = MenuSettingsPanel.CurrentVolume;
            if (volumeSlider != null)
                volumeSlider.SetValueWithoutNotify(volume);
            if (volumeValueLabel != null)
                volumeValueLabel.text = MenuSettingsPanel.FormatVolume(volume);

            bool isFullscreen = MenuSettingsPanel.CurrentFullscreen;
            if (fullscreenToggle != null)
                fullscreenToggle.SetIsOnWithoutNotify(isFullscreen);
            if (fullscreenValueLabel != null)
                fullscreenValueLabel.text = MenuSettingsPanel.FormatFullscreen(isFullscreen);
        }

        private void HandleVolumeChanged(float value)
        {
            MenuSettingsPanel.SetVolume(value);
            if (volumeValueLabel != null)
                volumeValueLabel.text = MenuSettingsPanel.FormatVolume(value);
        }

        private void HandleFullscreenChanged(bool isFullscreen)
        {
            MenuSettingsPanel.SetFullscreen(isFullscreen);
            if (fullscreenValueLabel != null)
                fullscreenValueLabel.text = MenuSettingsPanel.FormatFullscreen(isFullscreen);
        }

        private void EnsureUI()
        {
            if (uiBuilt)
                return;

            uiBuilt = true;
            CacheInventoryStyle();

            canvasRoot = new GameObject("PauseMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasRoot.layer = gameObject.layer;

            Canvas canvas = canvasRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 500;

            CanvasScaler scaler = canvasRoot.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform backdrop = MenuUi.CreateImage("Backdrop", canvasRoot.transform, BackdropColor).rectTransform;
            MenuUi.Stretch(backdrop);

            BuildMainPausePanel(backdrop);
            BuildSettingsPanel(backdrop);
            canvasRoot.SetActive(false);
        }

        private void CacheInventoryStyle()
        {
            headerFont = uiFont;
            bodyFont = uiFont;

            if (inventoryWindow == null)
                return;

            Transform invPanel = inventoryWindow.transform.Find("Panel");
            if (invPanel == null)
                return;

            panelSprite = SpriteOf(invPanel);
            dividerSprite = SpriteOf(invPanel.Find("Divider"));
            buttonSprite = SpriteOf(invPanel.Find("Backpack/Cell_00"));
            bodyFont = FontOf(invPanel.Find("BackpackLabel"), uiFont);
            headerFont = FontOf(invPanel.Find("Title"), uiFont != null ? uiFont : bodyFont);
        }

        private static Sprite SpriteOf(Transform source)
        {
            return source != null && source.TryGetComponent(out Image image) ? image.sprite : null;
        }

        private static TMP_FontAsset FontOf(Transform source, TMP_FontAsset fallback)
        {
            return source != null && source.TryGetComponent(out TMP_Text text) && text.font != null ? text.font : fallback;
        }

        private void BuildMainPausePanel(Transform parent)
        {
            RectTransform panel = CreateCard("PausePanel", parent, new Vector2(640f, 476f));
            mainPanel = panel.gameObject;

            CreateLeftText("Title", "ПАУЗА", panel, headerFont, 48f, 0.45f, new Vector2(48f, -28f), 56f);
            survivalTimeLabel = CreateRightText("SurvivalTime", "ВРЕМЯ ВЫЖИВАНИЯ  00:00", panel, 28f, 0.35f,
                new Vector2(-48f, -40f), 40f);
            CreateDivider(panel, -96f);

            RectTransform buttons = MenuUi.CreateRect("Buttons", panel);
            MenuUi.Stretch(buttons, new Vector2(48f, 38f), new Vector2(-48f, -124f));
            MenuUi.AddVerticalLayout(buttons, 14f);

            resumeButton = CreateButton("ResumeButton", "ПРОДОЛЖИТЬ", buttons, true, out _);
            resumeButton.onClick.AddListener(Resume);

            saveButton = CreateButton("SaveButton", "СОХРАНИТЬ", buttons, false, out saveLabel);
            saveLabel.color = MutedTextColor;
            saveBadgeText = CreateBadge(saveButton.transform, "НЕДОСТУПНО");
            saveButton.onClick.AddListener(HandleSaveClicked);

            settingsButton = CreateButton("SettingsButton", "НАСТРОЙКИ", buttons, false, out _);
            settingsButton.onClick.AddListener(HandleSettingsClicked);

            Button menuButton = CreateButton("MainMenuButton", "В ГЛАВНОЕ МЕНЮ", buttons, false, out _);
            menuButton.onClick.AddListener(HandleMainMenuClicked);
        }

        private void BuildSettingsPanel(Transform parent)
        {
            RectTransform panel = CreateCard("PauseSettingsPanel", parent, new Vector2(640f, 430f));
            settingsPanel = panel.gameObject;

            TMP_Text title = CreateLeftText("Title", "НАСТРОЙКИ", panel, headerFont, 48f, 1f, new Vector2(48f, -28f), 56f);
            title.rectTransform.sizeDelta = new Vector2(-96f, 56f);
            CreateDivider(panel, -96f);

            CreateLeftText("VolumeLabel", "ГРОМКОСТЬ", panel, bodyFont, 26f, 0.7f, new Vector2(48f, -126f), 36f);
            volumeValueLabel = CreateRightText("VolumeValue", "100%", panel, 26f, 0.7f, new Vector2(-48f, -126f), 36f);
            volumeSlider = CreateSlider(panel, -174f);
            volumeSlider.onValueChanged.AddListener(HandleVolumeChanged);

            CreateLeftText("FullscreenLabel", "ПОЛНЫЙ ЭКРАН", panel, bodyFont, 26f, 0.65f, new Vector2(48f, -242f), 40f);
            fullscreenValueLabel = CreateRightText("FullscreenValue", "Вкл", panel, 24f, 0.55f, new Vector2(-104f, -242f), 40f);
            fullscreenToggle = CreateToggle(panel, -242f);
            fullscreenToggle.onValueChanged.AddListener(HandleFullscreenChanged);

            RectTransform backHolder = MenuUi.CreateRect("BackHolder", panel);
            MenuUi.Place(backHolder, Vector2.zero, Vector2.right, new Vector2(0.5f, 0f), new Vector2(0f, 36f),
                new Vector2(-96f, 64f));
            MenuUi.AddVerticalLayout(backHolder, 0f).childForceExpandHeight = true;

            Button backButton = CreateButton("BackButton", "НАЗАД", backHolder, true, out _);
            backButton.onClick.AddListener(ShowMainPausePanel);

            settingsPanel.SetActive(false);
        }

        private RectTransform CreateCard(string name, Transform parent, Vector2 size)
        {
            RectTransform card = MenuUi.CreateImage(name, parent, PanelColor, panelSprite, 2f).rectTransform;
            MenuUi.Place(card, MenuUi.Center, MenuUi.Center, MenuUi.Center, Vector2.zero, size);
            return card;
        }

        private void CreateDivider(Transform parent, float top)
        {
            Image line = MenuUi.CreateImage("Divider", parent, MenuUi.AccentColor, dividerSprite);
            PlaceRow(line.rectTransform, top, 6f);
            line.raycastTarget = false;
        }

        private static void PlaceRow(RectTransform rect, float top, float height)
        {
            MenuUi.Place(rect, Vector2.up, Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, top), new Vector2(-96f, height));
        }

        private static TMP_Text CreateLeftText(string name, string content, Transform parent, TMP_FontAsset font,
            float fontSize, float rightAnchor, Vector2 position, float height)
        {
            TMP_Text text = MenuUi.CreateText(name, parent, content, font, fontSize, MenuUi.TextColor, TextAlignmentOptions.Left);
            MenuUi.Place(text.rectTransform, Vector2.up, new Vector2(rightAnchor, 1f), Vector2.up, position,
                new Vector2(0f, height));
            return text;
        }

        private TMP_Text CreateRightText(string name, string content, Transform parent, float fontSize, float leftAnchor,
            Vector2 position, float height)
        {
            TMP_Text text = MenuUi.CreateText(name, parent, content, bodyFont, fontSize, MenuUi.AccentColor,
                TextAlignmentOptions.Right);
            MenuUi.Place(text.rectTransform, new Vector2(leftAnchor, 1f), Vector2.one, Vector2.one, position,
                new Vector2(0f, height));
            return text;
        }

        private Button CreateButton(string name, string text, Transform parent, bool isPrimary, out TMP_Text label)
        {
            Button button = MenuUi.CreateButton(name, parent, isPrimary, 0.08f, buttonSprite, 2.2f);
            ColorBlock colors = button.colors;
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.8f);
            button.colors = colors;

            Image accentBar = MenuUi.CreateAccentBar(button.transform, 8f, 18f);
            label = MenuUi.CreateText("Label", button.transform, text, bodyFont, 28f,
                isPrimary ? MenuUi.AccentColor : MenuUi.TextColor, TextAlignmentOptions.MidlineLeft);
            MenuUi.Stretch(label.rectTransform, new Vector2(28f, 0f), new Vector2(-24f, 0f));

            button.gameObject.AddComponent<MenuButtonHover>().Configure(label.rectTransform, accentBar, isPrimary);
            return button;
        }

        private TMP_Text CreateBadge(Transform button, string text)
        {
            TMP_Text badge = MenuUi.CreateText("Badge", button, text, bodyFont, 20f, MutedTextColor,
                TextAlignmentOptions.MidlineRight);
            RectTransform rect = badge.rectTransform;
            MenuUi.Place(rect, new Vector2(0.6f, 0f), Vector2.one, new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            rect.offsetMax = new Vector2(-24f, 0f);
            return badge;
        }

        private static Slider CreateSlider(Transform parent, float top)
        {
            Slider slider = MenuUi.CreateRect("VolumeSlider", parent).gameObject.AddComponent<Slider>();
            RectTransform root = (RectTransform)slider.transform;
            PlaceRow(root, top, 30f);

            Vector2 trackMin = new(0f, 0.3f);
            Vector2 trackMax = new(1f, 0.7f);
            Image track = MenuUi.CreateImage("Background", root, SliderTrackColor);
            MenuUi.Place(track.rectTransform, trackMin, trackMax, MenuUi.Center, Vector2.zero, Vector2.zero);

            RectTransform fillArea = MenuUi.CreateRect("FillArea", root);
            MenuUi.Place(fillArea, trackMin, trackMax, MenuUi.Center, Vector2.zero, Vector2.zero);
            Image fill = MenuUi.CreateImage("Fill", fillArea, MenuUi.AccentColor);
            MenuUi.Stretch(fill.rectTransform);

            RectTransform handleArea = MenuUi.CreateRect("HandleSlideArea", root);
            MenuUi.Stretch(handleArea, new Vector2(10f, 0f), new Vector2(-10f, 0f));
            Image handle = MenuUi.CreateImage("Handle", handleArea, MenuUi.TextColor);
            handle.rectTransform.sizeDelta = new Vector2(20f, 30f);

            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        private static Toggle CreateToggle(Transform parent, float top)
        {
            Toggle toggle = MenuUi.CreateRect("FullscreenToggle", parent).gameObject.AddComponent<Toggle>();
            MenuUi.Place((RectTransform)toggle.transform, Vector2.one, Vector2.one, Vector2.one, new Vector2(-48f, top),
                new Vector2(40f, 40f));

            Image box = MenuUi.CreateImage("Background", toggle.transform, MenuUi.ButtonColor);
            MenuUi.Stretch(box.rectTransform);

            Image checkmark = MenuUi.CreateImage("Checkmark", box.transform, MenuUi.AccentColor);
            MenuUi.Stretch(checkmark.rectTransform, new Vector2(7f, 7f), new Vector2(-7f, -7f));

            toggle.targetGraphic = box;
            toggle.graphic = checkmark;
            return toggle;
        }
    }
}
