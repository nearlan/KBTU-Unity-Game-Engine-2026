using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RUSH.UI.Menus
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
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
        private bool pointerInside;
        private bool selected;

        public void Configure(RectTransform label, Image bar, bool alwaysShowAccent, float shiftX = 8f)
        {
            labelRect = label;
            accentBar = bar;
            keepAccentVisible = alwaysShowAccent;
            hoverShiftX = shiftX;
            CaptureBase();
            ApplyVisual(0f);
        }

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(MenuSounds.PlayClick);
            CaptureBase();
            ApplyVisual(0f);
        }

        private void OnDisable()
        {
            progress = 0f;
            pointerInside = false;
            selected = false;
            ApplyVisual(0f);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            pointerInside = true;
            PlayHoverSound();
        }

        public void OnPointerExit(PointerEventData eventData) => pointerInside = false;

        public void OnSelect(BaseEventData eventData)
        {
            selected = true;
            if (eventData is AxisEventData)
                PlayHoverSound();
        }

        public void OnDeselect(BaseEventData eventData) => selected = false;

        private void PlayHoverSound()
        {
            if (button.IsInteractable())
                MenuSounds.PlayHover();
        }

        private void Update()
        {
            float target = (pointerInside || selected) && button.IsInteractable() ? 1f : 0f;
            if (Mathf.Approximately(progress, target))
                return;

            progress = Mathf.MoveTowards(progress, target, speed * Time.unscaledDeltaTime);
            ApplyVisual(progress);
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
