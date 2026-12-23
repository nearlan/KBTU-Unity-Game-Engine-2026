using RUSH.Level;
using RUSH.UI.Menus;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace RUSH.Editor
{
    public static class MainMenuSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/MainMenu.unity";
        private const string HudSprites = HudPrefab.SyntyRoot + "Sprites/HUD/SPR_HUD_Apocalypse_";
        private const string FxSprites = HudPrefab.SyntyRoot + "Sprites/FX/SPR_FX_Apocalypse_";
        private const string Fonts = HudPrefab.SyntyRoot + "Fonts/SairaCondensed/Font_Apocalypse_";

        private static readonly Color BackgroundBaseColor = new(0.05f, 0.065f, 0.07f, 1f);
        private static readonly Color MistTintColor = new(0.24f, 0.34f, 0.36f, 0.36f);
        private static readonly Color VignetteColor = new(0f, 0f, 0f, 0.80f);
        private static readonly Color PanelColor = new(0.07f, 0.08f, 0.07f, 0.94f);
        private static readonly Color ButtonColor = new(0.16f, 0.17f, 0.15f, 0.95f);
        private static readonly Color PrimaryButtonColor = new(0.22f, 0.23f, 0.19f, 0.98f);
        private static readonly Color TrackColor = new(0.12f, 0.13f, 0.12f, 0.95f);
        private static readonly Color AccentColor = new(0.96f, 0.78f, 0.25f, 1f);
        private static readonly Color TextColor = new(0.92f, 0.90f, 0.85f, 1f);
        private static readonly Color MutedTextColor = new(0.92f, 0.90f, 0.85f, 0.50f);
        private static readonly Color SubtitleColor = new(0.62f, 0.70f, 0.72f, 0.85f);

        [MenuItem("Tools/RUSH/Build Main Menu Scene")]
        public static void BuildScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateCamera();
            CreateEventSystem();
            BuildCanvas(CreateAmbience());

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            Debug.Log("[MainMenuSceneBuilder] Main Menu scene built at " + ScenePath);
        }

        private static void CreateCamera()
        {
            GameObject camObj = new("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BackgroundBaseColor;
            cam.orthographic = true;
            camObj.AddComponent<AudioListener>();
        }

        private static void CreateEventSystem()
        {
            GameObject esObj = new("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();
        }

        private static AmbientAudio CreateAmbience()
        {
            AmbientAudio ambience = new GameObject("Ambient Audio").AddComponent<AmbientAudio>();
            SerializedObject so = new(ambience);
            so.FindProperty("music").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/Ambient/S_AMB_Music_Menu.ogg");
            so.FindProperty("musicVolume").floatValue = 0.35f;
            so.FindProperty("wind").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Sounds/Ambient/S_AMB_Loop_Wind.ogg");
            so.FindProperty("windVolume").floatValue = 0.08f;
            so.FindProperty("fadeInTime").floatValue = 2f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return ambience;
        }

        private static void BuildCanvas(AmbientAudio ambience)
        {
            GameObject canvasObj = new("MainMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            Canvas canvas = canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;

            CanvasScaler scaler = canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform root = canvasObj.GetComponent<RectTransform>();

            BuildBackground(root);

            MainMenuView menuView = canvasObj.AddComponent<MainMenuView>();

            RectTransform menuColumn = CreateRect("MenuColumn", root);
            Place(menuColumn, new Vector2(140f, -150f), new Vector2(460f, 760f));

            TMP_Text title = CreateText("Title", menuColumn, "RUSH", "Header", 118f, TextColor, TextAlignmentOptions.Left);
            Place(title.rectTransform, new Vector2(0f, 0f), new Vector2(460f, 126f));

            TMP_Text subtitle = CreateText("Subtitle", menuColumn, "ВЫЖИВАНИЕ", "Bold", 24f, SubtitleColor, TextAlignmentOptions.Left);
            Place(subtitle.rectTransform, new Vector2(4f, -124f), new Vector2(450f, 34f));

            Image divider = CreateImage("Divider", menuColumn, LoadHudSprite("Line_01"), AccentColor);
            Place(divider.rectTransform, new Vector2(0f, -172f), new Vector2(420f, 6f));

            RectTransform buttonsRoot = CreateRect("Buttons", menuColumn);
            Place(buttonsRoot, new Vector2(0f, -214f), new Vector2(420f, 360f));
            VerticalLayoutGroup buttonsLayout = buttonsRoot.gameObject.AddComponent<VerticalLayoutGroup>();
            buttonsLayout.spacing = 18f;
            buttonsLayout.childControlWidth = true;
            buttonsLayout.childControlHeight = true;
            buttonsLayout.childForceExpandWidth = true;
            buttonsLayout.childForceExpandHeight = false;

            (Button continueBtn, TMP_Text continueHint) = CreateMenuButton("ContinueButton", "ПРОДОЛЖИТЬ", buttonsRoot,
                false, "Нет сохранений");
            (Button newGameBtn, _) = CreateMenuButton("NewGameButton", "НОВАЯ ИГРА", buttonsRoot, true);
            (Button settingsBtn, _) = CreateMenuButton("SettingsButton", "НАСТРОЙКИ", buttonsRoot, false);
            (Button quitBtn, _) = CreateMenuButton("QuitButton", "ВЫХОД", buttonsRoot, false);

            MenuSettingsPanel settingsPanel = BuildSettingsPanel(root);

            TMP_Text version = CreateText("VersionLabel", root, "RUSH · v0.1", "Body", 22f, MutedTextColor,
                TextAlignmentOptions.BottomRight);
            version.rectTransform.anchorMin = version.rectTransform.anchorMax = new Vector2(1f, 0f);
            version.rectTransform.pivot = new Vector2(1f, 0f);
            version.rectTransform.anchoredPosition = new Vector2(-48f, 34f);
            version.rectTransform.sizeDelta = new Vector2(260f, 36f);

            Image fadeImg = CreateImage("FadeOverlay", root, null, Color.black);
            Stretch(fadeImg.rectTransform);
            CanvasGroup fadeGroup = fadeImg.gameObject.AddComponent<CanvasGroup>();
            fadeGroup.alpha = 0f;
            fadeGroup.blocksRaycasts = false;

            SerializedObject so = new(menuView);
            so.FindProperty("gameplaySceneName").stringValue = "Stage01_Village";
            so.FindProperty("continueButton").objectReferenceValue = continueBtn;
            so.FindProperty("continueHintLabel").objectReferenceValue = continueHint;
            so.FindProperty("newGameButton").objectReferenceValue = newGameBtn;
            so.FindProperty("settingsButton").objectReferenceValue = settingsBtn;
            so.FindProperty("quitButton").objectReferenceValue = quitBtn;
            so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
            so.FindProperty("fadeOverlay").objectReferenceValue = fadeGroup;
            so.FindProperty("ambience").objectReferenceValue = ambience;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildBackground(RectTransform root)
        {
            RectTransform bg = CreateRect("Background", root);
            Stretch(bg);

            Image baseFill = CreateImage("BaseFill", bg, null, BackgroundBaseColor);
            Stretch(baseFill.rectTransform);
            baseFill.raycastTarget = false;

            Image mistGlow = CreateImage("MistGradient", bg, LoadFxSprite("Gradient_Horizontal_01"), MistTintColor);
            mistGlow.type = Image.Type.Simple;
            Stretch(mistGlow.rectTransform);
            mistGlow.raycastTarget = false;

            Image vignette = CreateImage("Vignette", bg, LoadFxSprite("Vignette_01"), VignetteColor);
            vignette.type = Image.Type.Simple;
            Stretch(vignette.rectTransform);
            vignette.raycastTarget = false;
        }

        private static (Button button, TMP_Text hint) CreateMenuButton(string name, string label, Transform parent,
            bool isPrimary, string hintText = null)
        {
            Image bg = CreateImage(name, parent, LoadHudSprite("Box_Medium_02"), isPrimary ? PrimaryButtonColor : ButtonColor, 2.2f);
            bg.gameObject.AddComponent<LayoutElement>().preferredHeight = 68f;

            Image accentBar = CreateImage("AccentBar", bg.transform, LoadHudSprite("Square_White_01"), AccentColor);
            accentBar.rectTransform.anchorMin = new Vector2(0f, 0f);
            accentBar.rectTransform.anchorMax = new Vector2(0f, 1f);
            accentBar.rectTransform.pivot = new Vector2(0f, 0.5f);
            accentBar.rectTransform.anchoredPosition = new Vector2(8f, 0f);
            accentBar.rectTransform.sizeDelta = new Vector2(6f, -18f);
            accentBar.raycastTarget = false;
            if (!isPrimary)
                accentBar.color = new Color(AccentColor.r, AccentColor.g, AccentColor.b, 0f);

            Button button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.90f, 0.90f, 0.90f, 1f);
            colors.highlightedColor = new Color(1.08f, 1.05f, 0.96f, 1f);
            colors.pressedColor = new Color(0.75f, 0.72f, 0.65f, 1f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.45f);
            colors.colorMultiplier = 1.1f;
            colors.fadeDuration = 0.1f;
            button.colors = colors;

            TMP_Text text = CreateText("Label", bg.transform, label, "Bold", 30f, isPrimary ? AccentColor : TextColor,
                TextAlignmentOptions.MidlineLeft);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(28f, 0f);
            text.rectTransform.offsetMax = new Vector2(-24f, 0f);

            MenuButtonHover hover = bg.gameObject.AddComponent<MenuButtonHover>();
            SerializedObject hoverSo = new(hover);
            hoverSo.FindProperty("labelRect").objectReferenceValue = text.rectTransform;
            hoverSo.FindProperty("accentBar").objectReferenceValue = accentBar;
            hoverSo.FindProperty("keepAccentVisible").boolValue = isPrimary;
            hoverSo.FindProperty("hoverShiftX").floatValue = 8f;
            hoverSo.ApplyModifiedPropertiesWithoutUndo();

            TMP_Text hint = null;
            if (!string.IsNullOrEmpty(hintText))
            {
                hint = CreateText("Hint", bg.transform, hintText, "Body", 20f, MutedTextColor, TextAlignmentOptions.MidlineRight);
                hint.rectTransform.anchorMin = Vector2.zero;
                hint.rectTransform.anchorMax = Vector2.one;
                hint.rectTransform.offsetMin = new Vector2(24f, 0f);
                hint.rectTransform.offsetMax = new Vector2(-24f, 0f);
            }

            return (button, hint);
        }

        private static MenuSettingsPanel BuildSettingsPanel(RectTransform root)
        {
            Image panel = CreateImage("SettingsPanel", root, LoadHudSprite("Box_Large_02"), PanelColor, 2f);
            panel.rectTransform.anchorMin = panel.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            panel.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            panel.rectTransform.anchoredPosition = new Vector2(260f, 0f);
            panel.rectTransform.sizeDelta = new Vector2(560f, 410f);

            const float pad = 42f;
            float contentWidth = 560f - 2f * pad;

            TMP_Text header = CreateText("Header", panel.transform, "НАСТРОЙКИ", "Header", 46f, TextColor, TextAlignmentOptions.Left);
            Place(header.rectTransform, new Vector2(pad, -32f), new Vector2(contentWidth, 54f));

            Image divider = CreateImage("Divider", panel.transform, LoadHudSprite("Line_01"), AccentColor);
            Place(divider.rectTransform, new Vector2(pad, -92f), new Vector2(contentWidth, 5f));

            TMP_Text volLabel = CreateText("VolumeLabel", panel.transform, "ГРОМКОСТЬ", "Bold", 26f, TextColor, TextAlignmentOptions.Left);
            Place(volLabel.rectTransform, new Vector2(pad, -124f), new Vector2(300f, 36f));

            TMP_Text volValue = CreateText("VolumeValue", panel.transform, "100%", "Bold", 26f, AccentColor, TextAlignmentOptions.Right);
            Place(volValue.rectTransform, new Vector2(pad + contentWidth - 110f, -124f), new Vector2(110f, 36f));

            Slider volumeSlider = CreateSlider("VolumeSlider", panel.transform, new Vector2(pad, -168f), new Vector2(contentWidth, 32f));

            TMP_Text fsLabel = CreateText("FullscreenLabel", panel.transform, "ПОЛНЫЙ ЭКРАН", "Bold", 26f, TextColor,
                TextAlignmentOptions.Left);
            Place(fsLabel.rectTransform, new Vector2(pad, -234f), new Vector2(280f, 40f));

            TMP_Text fsValue = CreateText("FullscreenValue", panel.transform, "Вкл", "Bold", 24f, AccentColor, TextAlignmentOptions.Right);
            Place(fsValue.rectTransform, new Vector2(pad + contentWidth - 150f, -234f), new Vector2(90f, 40f));

            Toggle fsToggle = CreateToggle("FullscreenToggle", panel.transform, new Vector2(pad + contentWidth - 42f, -234f),
                new Vector2(40f, 40f));

            Image closeBg = CreateImage("CloseButton", panel.transform, LoadHudSprite("Box_Medium_02"), ButtonColor, 2.2f);
            Place(closeBg.rectTransform, new Vector2(pad, -314f), new Vector2(contentWidth, 58f));
            Button closeBtn = closeBg.gameObject.AddComponent<Button>();
            closeBtn.targetGraphic = closeBg;
            closeBg.gameObject.AddComponent<MenuButtonHover>();
            TMP_Text closeLabel = CreateText("Label", closeBg.transform, "ЗАКРЫТЬ", "Bold", 26f, TextColor, TextAlignmentOptions.Center);
            Stretch(closeLabel.rectTransform);

            MenuSettingsPanel settings = panel.gameObject.AddComponent<MenuSettingsPanel>();
            SerializedObject so = new(settings);
            so.FindProperty("volumeSlider").objectReferenceValue = volumeSlider;
            so.FindProperty("volumeValueLabel").objectReferenceValue = volValue;
            so.FindProperty("fullscreenToggle").objectReferenceValue = fsToggle;
            so.FindProperty("fullscreenValueLabel").objectReferenceValue = fsValue;
            so.FindProperty("closeButton").objectReferenceValue = closeBtn;
            so.ApplyModifiedPropertiesWithoutUndo();

            panel.gameObject.SetActive(false);
            return settings;
        }

        private static Slider CreateSlider(string name, Transform parent, Vector2 topLeft, Vector2 size)
        {
            RectTransform root = CreateRect(name, parent);
            Place(root, topLeft, size);

            Image track = CreateImage("Background", root, LoadHudSprite("Box_Small_01"), TrackColor, 2f);
            track.rectTransform.anchorMin = new Vector2(0f, 0.28f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.72f);
            track.rectTransform.offsetMin = Vector2.zero;
            track.rectTransform.offsetMax = Vector2.zero;

            RectTransform fillArea = CreateRect("Fill Area", root);
            fillArea.anchorMin = new Vector2(0f, 0.28f);
            fillArea.anchorMax = new Vector2(1f, 0.72f);
            fillArea.offsetMin = new Vector2(4f, 0f);
            fillArea.offsetMax = new Vector2(-4f, 0f);

            Image fill = CreateImage("Fill", fillArea, LoadHudSprite("Square_White_01"), AccentColor);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;

            RectTransform handleArea = CreateRect("Handle Slide Area", root);
            Stretch(handleArea, 10f);

            Image handle = CreateImage("Handle", handleArea, LoadHudSprite("Box_Small_01"), TextColor, 2f);
            handle.rectTransform.sizeDelta = new Vector2(22f, 32f);

            Slider slider = root.gameObject.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle.rectTransform;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            return slider;
        }

        private static Toggle CreateToggle(string name, Transform parent, Vector2 topLeft, Vector2 size)
        {
            Image box = CreateImage(name, parent, LoadHudSprite("Box_Small_01"), TrackColor, 2f);
            Place(box.rectTransform, topLeft, size);

            Image check = CreateImage("Checkmark", box.transform, LoadHudSprite("Square_White_01"), AccentColor);
            Stretch(check.rectTransform, 9f);
            check.raycastTarget = false;

            Toggle toggle = box.gameObject.AddComponent<Toggle>();
            toggle.targetGraphic = box;
            toggle.graphic = check;
            toggle.isOn = true;
            return toggle;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color, float pixelsPerUnitMultiplier = 1f)
        {
            RectTransform rect = CreateRect(name, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            return image;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, string font, float size, Color color,
            TextAlignmentOptions alignment)
        {
            RectTransform rect = CreateRect(name, parent);
            TextMeshProUGUI label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(Fonts + font + ".asset");
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static void Place(RectTransform rect, Vector2 topLeft, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = topLeft;
            rect.sizeDelta = size;
        }

        private static void Stretch(RectTransform rect, float padding = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(padding, padding);
            rect.offsetMax = new Vector2(-padding, -padding);
        }

        private static Sprite LoadHudSprite(string name) => LoadSpriteAtPath(HudSprites + name + ".png");
        private static Sprite LoadFxSprite(string name) => LoadSpriteAtPath(FxSprites + name + ".png");

        private static Sprite LoadSpriteAtPath(string path)
        {
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
            {
                if (asset is Sprite sprite)
                    return sprite;
            }

            throw new System.IO.FileNotFoundException("Sprite not found at " + path);
        }
    }
}
