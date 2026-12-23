using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RUSH.UI.Menus
{
    internal static class MenuUi
    {
        public static readonly Color ButtonColor = new(0.16f, 0.17f, 0.15f, 0.95f);
        public static readonly Color PrimaryButtonColor = new(0.22f, 0.23f, 0.19f, 0.98f);
        public static readonly Color AccentColor = new(0.96f, 0.78f, 0.25f, 1f);
        public static readonly Color TextColor = new(0.92f, 0.90f, 0.85f, 1f);

        public static readonly Vector2 Center = new(0.5f, 0.5f);

        private const float ButtonHeight = 66f;

        public static RectTransform CreateRect(string name, Transform parent)
        {
            GameObject go = new(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        public static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        public static void Stretch(RectTransform rect)
        {
            Stretch(rect, Vector2.zero, Vector2.zero);
        }

        public static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        public static Image CreateImage(string name, Transform parent, Color color, Sprite sprite = null,
            float pixelsPerUnitMultiplier = 1f)
        {
            Image image = CreateRect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
            return image;
        }

        public static TMP_Text CreateText(string name, Transform parent, string content, TMP_FontAsset font,
            float fontSize, Color color, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI text = CreateRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.text = content;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            return text;
        }

        public static VerticalLayoutGroup AddVerticalLayout(RectTransform rect, float spacing)
        {
            VerticalLayoutGroup layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return layout;
        }

        public static Button CreateButton(string name, Transform parent, bool isPrimary, float fadeDuration,
            Sprite sprite = null, float pixelsPerUnitMultiplier = 1f)
        {
            Image background = CreateImage(name, parent, isPrimary ? PrimaryButtonColor : ButtonColor, sprite,
                pixelsPerUnitMultiplier);

            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            ColorBlock colors = button.colors;
            colors.normalColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.highlightedColor = new Color(1.1f, 1.06f, 0.96f, 1f);
            colors.pressedColor = new Color(0.74f, 0.71f, 0.64f, 1f);
            colors.colorMultiplier = 1.1f;
            colors.fadeDuration = fadeDuration;
            button.colors = colors;

            button.gameObject.AddComponent<LayoutElement>().preferredHeight = ButtonHeight;
            return button;
        }

        public static Image CreateAccentBar(Transform button, float left, float heightInset)
        {
            Image bar = CreateImage("AccentBar", button, AccentColor);
            Place(bar.rectTransform, Vector2.zero, Vector2.up, new Vector2(0f, 0.5f), new Vector2(left, 0f),
                new Vector2(6f, -heightInset));
            bar.raycastTarget = false;
            return bar;
        }
    }
}
