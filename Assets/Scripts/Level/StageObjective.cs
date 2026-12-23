using System.Collections.Generic;
using RUSH.Items;
using RUSH.Items.Crafting;
using RUSH.Players.Interaction;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RUSH.Level
{
    [DisallowMultipleComponent]
    public sealed class StageObjective : MonoBehaviour
    {
        public bool Completed { get; private set; }
        public CraftingTable Workbench { get; private set; }
        public IReadOnlyList<LargeItem> Fuel => fuel;
        public float HoldTime { get; private set; }

        private readonly List<LargeItem> fuel = new();
        private readonly List<LargeItem> generatedFuel = new();
        private PlayerWeaponHandler hands;
        private PlayerInputReader input;
        private StageSupplies supplies;
        private TMP_Text prompt;
        private Collider focus;
        private string pickupHint;
        private string holdHint;

        internal void Initialize(StageSupplies settings, CraftingTable bench, CharacterController player)
        {
            supplies = settings;
            Workbench = bench;
            if (!Application.isPlaying || !player)
                return;

            hands = player.GetComponent<PlayerWeaponHandler>();
            input = player.GetComponent<PlayerInputReader>();
            holdHint = $"Удерживайте E · Заправить машину ({settings.refuelSeconds:0.#} с)";
            var hud = player.GetComponentInChildren<Canvas>();
            if (hud)
                prompt = CreatePrompt(hud, settings.promptFont);
        }

        internal void AddFuel(LargeItem can)
        {
            fuel.Add(can);
            generatedFuel.Add(can);
        }

        internal int FuelIndex(LargeItem can) => generatedFuel.IndexOf(can);

        internal void RemoveFuel(LargeItem can) => fuel.Remove(can);

        internal void RestoreCompleted(bool completed) => Completed = completed;

        private static TMP_Text CreatePrompt(Canvas hud, TMP_FontAsset font)
        {
            var panel = new GameObject("Interaction hint", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)panel.transform;
            rect.SetParent(hud.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.38f);
            rect.sizeDelta = new Vector2(480, 44);
            var background = panel.GetComponent<Image>();
            background.raycastTarget = false;
            background.color = new Color(0.025f, 0.035f, 0.04f, 0.84f);

            var text = new GameObject("Label", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(rect, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(12, 3);
            text.rectTransform.offsetMax = new Vector2(-12, -3);
            text.raycastTarget = false;
            text.font = font;
            text.alignment = TextAlignmentOptions.Center;
            text.fontSize = 22;
            text.enableAutoSizing = true;
            text.fontSizeMin = 14;
            text.fontSizeMax = 22;
            text.color = new Color(1f, 0.94f, 0.78f);
            panel.SetActive(false);
            return text;
        }

        private void OnDisable()
        {
            HoldTime = 0;
            if (prompt)
                prompt.transform.parent.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (prompt && prompt.transform.parent)
                Destroy(prompt.transform.parent.gameObject);
        }

        private void Update()
        {
            if (Time.timeScale == 0f)
                return;

            string hint = Evaluate();
            if (!prompt)
                return;

            GameObject panel = prompt.transform.parent.gameObject;
            if (panel.activeSelf != (hint != null))
                panel.SetActive(hint != null);
            if (hint != null && prompt.text != hint)
            {
                prompt.text = hint;
                ((RectTransform)panel.transform).sizeDelta = new Vector2(Mathf.Min(480, prompt.preferredWidth + 40), 44);
            }
        }

        private string Evaluate()
        {
            Collider target = hands && input && input.isActiveAndEnabled ? hands.InteractionTarget() : null;
            LargeItem carried = hands ? hands.CarriedItem : null;
            bool atCar = target && target.gameObject == gameObject;
            bool canRefuel = !Completed && atCar && carried && fuel.Contains(carried);
            UpdateRefuel(canRefuel, carried);

            if (atCar)
                return CarHint(canRefuel);

            return target && !carried ? TargetHint(target) : null;
        }

        private void UpdateRefuel(bool canRefuel, LargeItem carried)
        {
            if (!canRefuel || !input.InteractHeld || input.DropPressed)
            {
                HoldTime = 0;
                return;
            }

            HoldTime += Time.deltaTime;
            if (HoldTime < supplies.refuelSeconds || !hands.TryConsumeCarried(carried))
                return;

            HoldTime = 0;
            fuel.Remove(carried);
            Completed = true;
            Debug.Log("Stage Clear");
        }

        private string CarHint(bool canRefuel)
        {
            if (Completed)
                return "Машина заправлена";

            if (!canRefuel)
                return "Для машины нужна канистра бензина";

            return HoldTime > 0 ? "Заправка · Удерживайте E" : holdHint;
        }

        private string TargetHint(Collider target)
        {
            if (target.GetComponentInParent<CraftingTable>() == Workbench)
                return "[E] Верстак";

            if (target.TryGetComponent(out LargeItem item) && fuel.Contains(item))
                return "[E] Взять канистру бензина";

            if (target != focus)
            {
                focus = target;
                pickupHint = target.TryGetComponent(out ItemPickup pickup) && pickup.Definition
                    ? $"[E] Подобрать · {pickup.Definition.DisplayName} ×{pickup.Count}"
                    : null;
            }

            return pickupHint;
        }
    }
}
