using RUSH.Items.Definitions;
using RUSH.Players.Movement;
using TMPro;
using UnityEngine;

namespace RUSH.UI.HUD
{
    public sealed class SprintBoostView : MonoBehaviour
    {
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private EnergyDrinkDefinition drink;
        [SerializeField] private GameObject panel;
        [SerializeField] private TMP_Text timer;
        [SerializeField] private TMP_Text bonus;
        [SerializeField] private RectTransform bar;

        private int shownSeconds = -1;
        private int shownBonus = -1;

        private void Update()
        {
            float remaining = movement.BoostRemaining;
            bool active = remaining > 0f;
            if (panel.activeSelf != active)
                panel.SetActive(active);
            if (!active)
                return;

            bar.anchorMax = new Vector2(Mathf.Clamp01(remaining / Mathf.Max(0.01f, drink.Duration)), 1f);
            int seconds = Mathf.CeilToInt(remaining);
            if (shownSeconds != seconds)
            {
                shownSeconds = seconds;
                timer.SetText("{0}:{1}{2}", seconds / 60, seconds % 60 / 10, seconds % 10);
                timer.color = seconds <= 5 ? new Color(1f, 0.65f, 0.21f) : Color.white;
            }

            int percent = Mathf.RoundToInt((movement.BoostMultiplier - 1f) * 100f);
            if (shownBonus != percent)
            {
                shownBonus = percent;
                bonus.SetText("+{0}%", percent);
            }
        }
    }
}
