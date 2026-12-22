using RUSH.Core.Combat;
using RUSH.Players;
using RUSH.Players.Interaction;
using RUSH.Players.Movement;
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
        private static readonly Color ButtonColor = new(0.16f, 0.17f, 0.15f, 0.95f);
        private static readonly Color PrimaryButtonColor = new(0.22f, 0.23f, 0.19f, 0.98f);
        private static readonly Color DisabledButtonColor = new(0.12f, 0.13f, 0.11f, 0.62f);
        private static readonly Color AccentColor = new(0.96f, 0.78f, 0.25f, 1f);
        private static readonly Color TextColor = new(0.92f, 0.90f, 0.85f, 1f);
        private static readonly Color MutedTextColor = new(0.92f, 0.90f, 0.85f, 0.55f);
        private static readonly Color SliderTrackColor = new(0.16f, 0.17f, 0.15f, 1f);

        private Entity owner;
        private PlayerInputReader inputReader;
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

            ForceRestoreRuntimeState();
        }

        private void OnDestroy()
        {
            ForceRestoreRuntimeState();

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

            bool craftingOpenNow = craftingWindow != null && craftingWindow.IsOpen;
            if (craftingOpenNow || craftingWasOpen)
                return;

            bool inventoryOpenNow = inventoryWindow != null && inventoryWindow.IsOpen;
            if (!IsPaused && (inventoryOpenNow || inventoryWasOpen))
            {
                if (inventoryOpenNow)
                    inventoryWindow.SetOpen(false);
                return;
            }

            if (IsPaused)
            {
                if (settingsPanel != null && settingsPanel.activeSelf)
                    ShowMainPausePanel();
                else
                    Resume();
            }
            else if (escapePressed || gamepadStartPressed)
            {
                Pause();
            }
        }

        private void LateUpdate()
        {
            craftingWasOpen = craftingWindow != null && craftingWindow.IsOpen;
            inventoryWasOpen = inventoryWindow != null && inventoryWindow.IsOpen;
        }

        public void Pause()
        {
            if (IsPaused || isLoading || (owner != null && owner.IsDead))
                return;

            CacheReferences();
            EnsureUI();

            IsPaused = true;
            IsGamePaused = true;

            Time.timeScale = 0f;
            AudioListener.pause = true;

            if (inputReader != null)
                inputReader.enabled = false;

            if (movement != null)
                movement.InputBlocked = true;

            if (weapons != null)
                weapons.InputBlocked = true;

            if (look != null)
                look.InputBlocked = true;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (survivalTimeLabel != null)
                survivalTimeLabel.text = $"ВРЕМЯ ВЫЖИВАНИЯ  {FormatSurvivalTime(Time.timeSinceLevelLoad)}";

            RefreshSaveButtonState();
            canvasRoot.SetActive(true);
            resumeButton.Select();
        }

        public void Resume()
        {
            if (!IsPaused)
                return;

            IsPaused = false;
            IsGamePaused = false;

            if (canvasRoot != null)
                canvasRoot.SetActive(false);

            Time.timeScale = 1f;
            AudioListener.pause = false;

            bool alive = owner == null || !owner.IsDead;
            if (alive)
            {
                if (movement != null)
                    movement.InputBlocked = false;

                if (weapons != null)
                    weapons.InputBlocked = false;

                if (look != null)
                    look.InputBlocked = false;

                if (inputReader != null)
                    inputReader.enabled = true;
            }
        }

        /// <summary>
        /// Hook for the upcoming Save System. Return true once saving is wired up.
        /// </summary>
        private bool CanSave()
        {
            return false;
        }

        /// <summary>
        /// Hook for the upcoming Save System. Trigger game save here once implemented.
        /// </summary>
        private void HandleSaveClicked()
        {
            if (!CanSave())
                return;

            // TODO: Call SaveSystem.Save() here when the Save System is added.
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
            IsPaused = false;
            IsGamePaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            SceneManager.LoadScene(mainMenuSceneName, LoadSceneMode.Single);
        }

        private void HandleOwnerDied(Entity entity)
        {
            if (!IsPaused)
                return;

            IsPaused = false;
            IsGamePaused = false;

            if (canvasRoot != null)
                canvasRoot.SetActive(false);

            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        private void ForceRestoreRuntimeState()
        {
            if (!IsPaused)
                return;

            IsPaused = false;
            IsGamePaused = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;

            if (canvasRoot != null)
                canvasRoot.SetActive(false);
        }

        private void CacheReferences()
        {
            Player player = GetComponentInParent<Player>();
            if (player != null)
            {
                if (owner == null)
                    owner = player;

                if (inputReader == null)
                    inputReader = player.GetComponent<PlayerInputReader>();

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
        }

        private void RefreshSaveButtonState()
        {
            if (saveButton == null)
                return;

            bool canSave = CanSave();
            saveButton.interactable = canSave;

            Image bg = saveButton.GetComponent<Image>();
            if (bg != null)
                bg.color = canSave ? ButtonColor : DisabledButtonColor;

            if (saveBadgeText != null)
                saveBadgeText.gameObject.SetActive(!canSave);
        }

        private void SyncSettingsControls()
        {
            float volume = MenuSettingsPanel.CurrentVolume;
            if (volumeSlider != null)
                volumeSlider.SetValueWithoutNotify(volume);
            if (volumeValueLabel != null)
                volumeValueLabel.text = $"{Mathf.RoundToInt(volume * 100f)}%";

            bool isFullscreen = MenuSettingsPanel.CurrentFullscreen;
            if (fullscreenToggle != null)
                fullscreenToggle.SetIsOnWithoutNotify(isFullscreen);
            if (fullscreenValueLabel != null)
                fullscreenValueLabel.text = isFullscreen ? "Вкл" : "Выкл";
        }

        private void HandleVolumeChanged(float value)
        {
            MenuSettingsPanel.SetVolume(value);
            if (volumeValueLabel != null)
                volumeValueLabel.text = $"{Mathf.RoundToInt(Mathf.Clamp01(value) * 100f)}%";
        }

        private void HandleFullscreenChanged(bool isFullscreen)
        {
            MenuSettingsPanel.SetFullscreen(isFullscreen);
            if (fullscreenValueLabel != null)
                fullscreenValueLabel.text = isFullscreen ? "Вкл" : "Выкл";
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

            // Dark backdrop covering the screen
            GameObject backdrop = new("Backdrop", typeof(RectTransform), typeof(Image));
            backdrop.layer = canvasRoot.layer;
            RectTransform backdropRect = (RectTransform)backdrop.transform;
            backdropRect.SetParent(canvasRoot.transform, false);
            backdropRect.anchorMin = Vector2.zero;
            backdropRect.anchorMax = Vector2.one;
            backdropRect.offsetMin = Vector2.zero;
            backdropRect.offsetMax = Vector2.zero;
            backdrop.GetComponent<Image>().color = BackdropColor;

            BuildMainPausePanel(backdropRect);
            BuildSettingsPanel(backdropRect);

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

            Image invPanelImg = invPanel.GetComponent<Image>();
            if (invPanelImg != null)
                panelSprite = invPanelImg.sprite;

            Transform invDivider = invPanel.Find("Divider");
            if (invDivider != null && invDivider.TryGetComponent(out Image dividerImg))
                dividerSprite = dividerImg.sprite;

            Transform invCell = invPanel.Find("Backpack/Cell_00");
            if (invCell != null && invCell.TryGetComponent(out Image cellImg))
                buttonSprite = cellImg.sprite;

            Transform invTitle = invPanel.Find("Title");
            if (invTitle != null && invTitle.TryGetComponent(out TMP_Text titleTmp) && titleTmp.font != null)
                headerFont = titleTmp.font;

            Transform invLabel = invPanel.Find("BackpackLabel");
            if (invLabel != null && invLabel.TryGetComponent(out TMP_Text labelTmp) && labelTmp.font != null)
                bodyFont = labelTmp.font;
        }

        private void BuildMainPausePanel(Transform parent)
        {
            mainPanel = CreateCard("PausePanel", parent, new Vector2(640f, 476f));
            RectTransform panelRect = (RectTransform)mainPanel.transform;

            CreateText("Title", "ПАУЗА", panelRect, 48f, TextColor, TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(0f, 1f), new Vector2(48f, -28f),
                new Vector2(0f, 56f), headerFont);

            survivalTimeLabel = CreateText("SurvivalTime", "ВРЕМЯ ВЫЖИВАНИЯ  00:00", panelRect, 28f, AccentColor,
                TextAlignmentOptions.Right, new Vector2(0.35f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-48f, -40f), new Vector2(0f, 40f), bodyFont);

            CreateDivider(panelRect, -96f);

            GameObject listObj = new("Buttons", typeof(RectTransform), typeof(VerticalLayoutGroup));
            listObj.layer = mainPanel.layer;
            RectTransform listRect = (RectTransform)listObj.transform;
            listRect.SetParent(panelRect, false);
            listRect.anchorMin = new Vector2(0f, 0f);
            listRect.anchorMax = new Vector2(1f, 1f);
            listRect.offsetMin = new Vector2(48f, 38f);
            listRect.offsetMax = new Vector2(-48f, -124f);

            VerticalLayoutGroup layout = listObj.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 14f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            resumeButton = CreateButton("ResumeButton", "ПРОДОЛЖИТЬ", listRect, true, null, out _);
            resumeButton.onClick.AddListener(Resume);

            saveButton = CreateButton("SaveButton", "СОХРАНИТЬ", listRect, false, "СКОРО", out saveBadgeText);
            saveButton.onClick.AddListener(HandleSaveClicked);

            settingsButton = CreateButton("SettingsButton", "НАСТРОЙКИ", listRect, false, null, out _);
            settingsButton.onClick.AddListener(HandleSettingsClicked);

            Button menuButton = CreateButton("MainMenuButton", "В ГЛАВНОЕ МЕНЮ", listRect, false, null, out _);
            menuButton.onClick.AddListener(HandleMainMenuClicked);
        }

        private void BuildSettingsPanel(Transform parent)
        {
            settingsPanel = CreateCard("PauseSettingsPanel", parent, new Vector2(640f, 430f));
            RectTransform panelRect = (RectTransform)settingsPanel.transform;

            CreateText("Title", "НАСТРОЙКИ", panelRect, 48f, TextColor, TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(48f, -28f),
                new Vector2(-96f, 56f), headerFont);

            CreateDivider(panelRect, -96f);

            // Volume row
            CreateText("VolumeLabel", "ГРОМКОСТЬ", panelRect, 26f, TextColor, TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0.7f, 1f), new Vector2(0f, 1f), new Vector2(48f, -126f),
                new Vector2(0f, 36f), bodyFont);

            volumeValueLabel = CreateText("VolumeValue", "100%", panelRect, 26f, AccentColor, TextAlignmentOptions.Right,
                new Vector2(0.7f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-48f, -126f),
                new Vector2(0f, 36f), bodyFont);

            volumeSlider = CreateSlider(panelRect, -174f);
            volumeSlider.onValueChanged.AddListener(HandleVolumeChanged);

            // Fullscreen row
            CreateText("FullscreenLabel", "ПОЛНЫЙ ЭКРАН", panelRect, 26f, TextColor, TextAlignmentOptions.Left,
                new Vector2(0f, 1f), new Vector2(0.65f, 1f), new Vector2(0f, 1f), new Vector2(48f, -242f),
                new Vector2(0f, 40f), bodyFont);

            fullscreenValueLabel = CreateText("FullscreenValue", "Вкл", panelRect, 24f, AccentColor,
                TextAlignmentOptions.Right, new Vector2(0.55f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-104f, -242f), new Vector2(0f, 40f), bodyFont);

            fullscreenToggle = CreateToggle(panelRect, -242f);
            fullscreenToggle.onValueChanged.AddListener(HandleFullscreenChanged);

            // Back button
            GameObject backHolder = new("BackHolder", typeof(RectTransform), typeof(VerticalLayoutGroup));
            backHolder.layer = settingsPanel.layer;
            RectTransform backRect = (RectTransform)backHolder.transform;
            backRect.SetParent(panelRect, false);
            backRect.anchorMin = new Vector2(0f, 0f);
            backRect.anchorMax = new Vector2(1f, 0f);
            backRect.pivot = new Vector2(0.5f, 0f);
            backRect.anchoredPosition = new Vector2(0f, 36f);
            backRect.sizeDelta = new Vector2(-96f, 64f);

            VerticalLayoutGroup backLayout = backHolder.GetComponent<VerticalLayoutGroup>();
            backLayout.childControlWidth = true;
            backLayout.childControlHeight = true;
            backLayout.childForceExpandWidth = true;
            backLayout.childForceExpandHeight = true;

            Button backButton = CreateButton("BackButton", "НАЗАД", backRect, true, null, out _);
            backButton.onClick.AddListener(ShowMainPausePanel);

            settingsPanel.SetActive(false);
        }

        private GameObject CreateCard(string name, Transform parent, Vector2 size)
        {
            GameObject card = new(name, typeof(RectTransform), typeof(Image));
            card.layer = parent.gameObject.layer;
            RectTransform rect = (RectTransform)card.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;

            Image bg = card.GetComponent<Image>();
            bg.sprite = panelSprite;
            bg.color = PanelColor;
            bg.type = panelSprite != null && panelSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 2f;

            return card;
        }

        private void CreateDivider(Transform parent, float yOffset)
        {
            GameObject line = new("Divider", typeof(RectTransform), typeof(Image));
            line.layer = parent.gameObject.layer;
            RectTransform rect = (RectTransform)line.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, yOffset);
            rect.sizeDelta = new Vector2(-96f, 6f);

            Image img = line.GetComponent<Image>();
            img.sprite = dividerSprite;
            img.color = AccentColor;
            img.type = dividerSprite != null && dividerSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            img.raycastTarget = false;
        }

        private TMP_Text CreateText(string name, string content, Transform parent, float fontSize, Color color,
            TextAlignmentOptions alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPos, Vector2 sizeDelta, TMP_FontAsset font = null)
        {
            GameObject obj = new(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.layer = parent.gameObject.layer;
            RectTransform rect = (RectTransform)obj.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPos;
            rect.sizeDelta = sizeDelta;

            TextMeshProUGUI tmp = obj.GetComponent<TextMeshProUGUI>();
            TMP_FontAsset chosenFont = font != null ? font : bodyFont;
            if (chosenFont != null)
                tmp.font = chosenFont;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private Button CreateButton(string name, string text, Transform parent, bool isPrimary, string badgeText,
            out TMP_Text badgeLabel)
        {
            badgeLabel = null;

            GameObject btnObj = new(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            btnObj.layer = parent.gameObject.layer;
            btnObj.transform.SetParent(parent, false);

            btnObj.GetComponent<LayoutElement>().preferredHeight = 66f;

            Image bg = btnObj.GetComponent<Image>();
            bg.sprite = buttonSprite;
            bg.color = isPrimary ? PrimaryButtonColor : ButtonColor;
            bg.type = buttonSprite != null && buttonSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            bg.pixelsPerUnitMultiplier = 2.2f;

            GameObject barObj = new("AccentBar", typeof(RectTransform), typeof(Image));
            barObj.layer = btnObj.layer;
            RectTransform barRect = (RectTransform)barObj.transform;
            barRect.SetParent(btnObj.transform, false);
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(0f, 1f);
            barRect.pivot = new Vector2(0f, 0.5f);
            barRect.anchoredPosition = new Vector2(8f, 0f);
            barRect.sizeDelta = new Vector2(6f, -18f);

            Image barImage = barObj.GetComponent<Image>();
            barImage.color = AccentColor;
            barImage.raycastTarget = false;

            Button button = btnObj.GetComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.highlightedColor = new Color(1.1f, 1.06f, 0.96f, 1f);
            colors.pressedColor = new Color(0.74f, 0.71f, 0.64f, 1f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.8f);
            colors.colorMultiplier = 1.1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;

            TMP_Text label = CreateText("Label", text, btnObj.transform, 28f, isPrimary ? AccentColor : TextColor,
                TextAlignmentOptions.MidlineLeft, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero,
                Vector2.zero, bodyFont);
            label.rectTransform.offsetMin = new Vector2(28f, 0f);
            label.rectTransform.offsetMax = new Vector2(-24f, 0f);

            if (!string.IsNullOrEmpty(badgeText))
            {
                label.color = MutedTextColor;
                badgeLabel = CreateText("Badge", badgeText, btnObj.transform, 20f, MutedTextColor,
                    TextAlignmentOptions.MidlineRight, new Vector2(0.6f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f),
                    Vector2.zero, Vector2.zero, bodyFont);
                badgeLabel.rectTransform.offsetMax = new Vector2(-24f, 0f);
            }

            MenuButtonHover hover = btnObj.AddComponent<MenuButtonHover>();
            hover.Configure(label.rectTransform, barImage, isPrimary, 8f);

            return button;
        }

        private Slider CreateSlider(Transform parent, float yOffset)
        {
            GameObject sliderObj = new("VolumeSlider", typeof(RectTransform), typeof(Slider));
            sliderObj.layer = parent.gameObject.layer;
            RectTransform sliderRect = (RectTransform)sliderObj.transform;
            sliderRect.SetParent(parent, false);
            sliderRect.anchorMin = new Vector2(0f, 1f);
            sliderRect.anchorMax = new Vector2(1f, 1f);
            sliderRect.pivot = new Vector2(0.5f, 1f);
            sliderRect.anchoredPosition = new Vector2(0f, yOffset);
            sliderRect.sizeDelta = new Vector2(-96f, 30f);

            GameObject bgObj = new("Background", typeof(RectTransform), typeof(Image));
            bgObj.layer = sliderObj.layer;
            RectTransform bgRect = (RectTransform)bgObj.transform;
            bgRect.SetParent(sliderRect, false);
            bgRect.anchorMin = new Vector2(0f, 0.3f);
            bgRect.anchorMax = new Vector2(1f, 0.7f);
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            bgObj.GetComponent<Image>().color = SliderTrackColor;

            GameObject fillArea = new("FillArea", typeof(RectTransform));
            fillArea.layer = sliderObj.layer;
            RectTransform fillAreaRect = (RectTransform)fillArea.transform;
            fillAreaRect.SetParent(sliderRect, false);
            fillAreaRect.anchorMin = new Vector2(0f, 0.3f);
            fillAreaRect.anchorMax = new Vector2(1f, 0.7f);
            fillAreaRect.offsetMin = Vector2.zero;
            fillAreaRect.offsetMax = Vector2.zero;

            GameObject fillObj = new("Fill", typeof(RectTransform), typeof(Image));
            fillObj.layer = sliderObj.layer;
            RectTransform fillRect = (RectTransform)fillObj.transform;
            fillRect.SetParent(fillAreaRect, false);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;
            fillObj.GetComponent<Image>().color = AccentColor;

            GameObject handleArea = new("HandleSlideArea", typeof(RectTransform));
            handleArea.layer = sliderObj.layer;
            RectTransform handleAreaRect = (RectTransform)handleArea.transform;
            handleAreaRect.SetParent(sliderRect, false);
            handleAreaRect.anchorMin = Vector2.zero;
            handleAreaRect.anchorMax = Vector2.one;
            handleAreaRect.offsetMin = new Vector2(10f, 0f);
            handleAreaRect.offsetMax = new Vector2(-10f, 0f);

            GameObject handleObj = new("Handle", typeof(RectTransform), typeof(Image));
            handleObj.layer = sliderObj.layer;
            RectTransform handleRect = (RectTransform)handleObj.transform;
            handleRect.SetParent(handleAreaRect, false);
            handleRect.sizeDelta = new Vector2(20f, 30f);
            Image handleImage = handleObj.GetComponent<Image>();
            handleImage.color = TextColor;

            Slider slider = sliderObj.GetComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        private Toggle CreateToggle(Transform parent, float yOffset)
        {
            GameObject toggleObj = new("FullscreenToggle", typeof(RectTransform), typeof(Toggle));
            toggleObj.layer = parent.gameObject.layer;
            RectTransform toggleRect = (RectTransform)toggleObj.transform;
            toggleRect.SetParent(parent, false);
            toggleRect.anchorMin = new Vector2(1f, 1f);
            toggleRect.anchorMax = new Vector2(1f, 1f);
            toggleRect.pivot = new Vector2(1f, 1f);
            toggleRect.anchoredPosition = new Vector2(-48f, yOffset);
            toggleRect.sizeDelta = new Vector2(40f, 40f);

            GameObject bgObj = new("Background", typeof(RectTransform), typeof(Image));
            bgObj.layer = toggleObj.layer;
            RectTransform bgRect = (RectTransform)bgObj.transform;
            bgRect.SetParent(toggleRect, false);
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.offsetMin = Vector2.zero;
            bgRect.offsetMax = Vector2.zero;
            Image bgImage = bgObj.GetComponent<Image>();
            bgImage.color = ButtonColor;

            GameObject checkObj = new("Checkmark", typeof(RectTransform), typeof(Image));
            checkObj.layer = toggleObj.layer;
            RectTransform checkRect = (RectTransform)checkObj.transform;
            checkRect.SetParent(bgRect, false);
            checkRect.anchorMin = Vector2.zero;
            checkRect.anchorMax = Vector2.one;
            checkRect.offsetMin = new Vector2(7f, 7f);
            checkRect.offsetMax = new Vector2(-7f, -7f);
            Image checkImage = checkObj.GetComponent<Image>();
            checkImage.color = AccentColor;

            Toggle toggle = toggleObj.GetComponent<Toggle>();
            toggle.targetGraphic = bgImage;
            toggle.graphic = checkImage;
            return toggle;
        }
    }
}
