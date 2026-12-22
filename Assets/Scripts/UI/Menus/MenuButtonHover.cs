using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RUSH.UI.Menus
{
    [DisallowMultipleComponent]
    public sealed class MenuButtonHover : MonoBehaviour,
        IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        [SerializeField] private RectTransform labelRect;
        [SerializeField] private Image accentBar;
        [SerializeField] private bool keepAccentVisible;
        [SerializeField] private float hoverShiftX = 8f;
        [SerializeField] private float speed = 14f;

        private Button button;
        private Vector2 baseOffsetMin;
        private Vector2 baseOffsetMax;
        private bool baseCaptured;
        private float progress;
        private float target;

        public void Configure(RectTransform label, Image bar, bool alwaysShowAccent, float shiftX = 8f)
        {
            labelRect = label;
            accentBar = bar;
            keepAccentVisible = alwaysShowAccent;
            hoverShiftX = shiftX;
            CaptureBase();
            ApplyVisual(0f);
            enabled = false;
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            CaptureBase();
            ApplyVisual(0f);
            enabled = false;
        }

        private void OnDisable()
        {
            progress = 0f;
            target = 0f;
            ApplyVisual(0f);
            enabled = false;
        }

        public void OnPointerEnter(PointerEventData eventData) => SetHovered(true);
        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);
        public void OnSelect(BaseEventData eventData) => SetHovered(true);
        public void OnDeselect(BaseEventData eventData) => SetHovered(false);

        private void SetHovered(bool hovered)
        {
            if (hovered && button != null && !button.interactable)
                return;

            target = hovered ? 1f : 0f;
            enabled = true;
        }

        private void Update()
        {
            progress = Mathf.MoveTowards(progress, target, speed * Time.unscaledDeltaTime);
            ApplyVisual(progress);

            if (Mathf.Approximately(progress, target))
                enabled = false;
        }

        private void CaptureBase()
        {
            if (baseCaptured || labelRect == null)
                return;

            baseCaptured = true;
            baseOffsetMin = labelRect.offsetMin;
            baseOffsetMax = labelRect.offsetMax;
        }

        private void ApplyVisual(float t)
        {
            if (labelRect != null && baseCaptured)
            {
                float dx = hoverShiftX * t;
                labelRect.offsetMin = new Vector2(baseOffsetMin.x + dx, baseOffsetMin.y);
                labelRect.offsetMax = new Vector2(baseOffsetMax.x + dx, baseOffsetMax.y);
            }

            if (accentBar != null)
            {
                Color c = accentBar.color;
                c.a = keepAccentVisible ? 1f : t;
                accentBar.color = c;
            }
        }
    }
}
