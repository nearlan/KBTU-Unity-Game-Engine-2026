using System.Collections.Generic;
using System.Text;
using RUSH.Core;
using RUSH.Items;
using RUSH.Players;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace RUSH.UI
{
    [DisallowMultipleComponent]
    public sealed class CraftingWindow : MonoBehaviour
    {
        [SerializeField] private GameObject panel;
        [SerializeField] private RectTransform recipeList;
        [SerializeField] private Button recipeTemplate;
        [SerializeField] private ScrollRect recipeScroll;
        [SerializeField] private TMP_Text resultName;
        [SerializeField] private TMP_Text description;
        [SerializeField] private Image resultIcon;
        [SerializeField] private TMP_Text ingredientNames;
        [SerializeField] private TMP_Text ingredientCounts;
        [SerializeField] private TMP_Text feedback;
        [SerializeField] private Button craftButton;
        [SerializeField] private Button closeButton;

        [SerializeField] private Color selectedRecipeColor = new(0.34f, 0.3f, 0.17f);

        private readonly List<Button> recipeButtons = new();
        private readonly List<CraftingRecipe> recipes = new();
        private Player owner;
        private Inventory inventory;
        private PlayerLook look;
        private PlayerMovement movement;
        private PlayerWeaponHandler weapons;
        private CraftingTable table;
        private CraftingRecipe selected;

        public bool IsOpen => table != null;

        private void Awake()
        {
            owner = GetComponentInParent<Player>();
            if (owner != null)
            {
                inventory = owner.GetComponent<PlayerItemActions>().Inventory;
                look = owner.GetComponent<PlayerLook>();
                movement = owner.GetComponent<PlayerMovement>();
                weapons = owner.GetComponent<PlayerWeaponHandler>();
            }

            panel.SetActive(false);
            craftButton.onClick.AddListener(Craft);
            closeButton.onClick.AddListener(Close);
        }

        private void OnDisable()
        {
            Close();
        }

        private void Update()
        {
            if (IsOpen && (Keyboard.current?.escapeKey.wasPressedThisFrame == true ||
                           Gamepad.current?.buttonEast.wasPressedThisFrame == true))
                Close();
        }

        public bool TryOpen(CraftingTable station)
        {
            if (!isActiveAndEnabled || station == null || owner == null || inventory == null || owner.IsDead ||
                table != null || weapons.InputBlocked)
                return false;

            table = station;
            table.Disabled += Close;
            owner.Died += HandleOwnerDied;
            inventory.Changed += Refresh;
            weapons.InputBlocked = true;
            movement.InputBlocked = true;
            look.InputBlocked = true;

            panel.SetActive(true);
            BuildRecipeList();
            Select(recipes.Count > 0 ? 0 : -1);
            recipeScroll.verticalNormalizedPosition = 1f;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(recipes.Count > 0 ? recipeButtons[0].gameObject : closeButton.gameObject);
            return true;
        }

        public void Close()
        {
            if (table == null)
                return;

            table.Disabled -= Close;
            owner.Died -= HandleOwnerDied;
            inventory.Changed -= Refresh;
            table = null;
            selected = null;
            panel.SetActive(false);
            weapons.InputBlocked = false;
            movement.InputBlocked = false;
            look.InputBlocked = false;
        }

        private void HandleOwnerDied(Entity entity)
        {
            Close();
        }

        private void BuildRecipeList()
        {
            recipes.Clear();
            foreach (Button button in recipeButtons)
            {
                button.gameObject.SetActive(false);
                Destroy(button.gameObject);
            }
            recipeButtons.Clear();

            foreach (CraftingRecipe recipe in table.Recipes)
            {
                if (recipe == null || recipe.Result.IsEmpty)
                    continue;
                int index = recipes.Count;
                Button button = Instantiate(recipeTemplate, recipeList);
                button.GetComponentInChildren<TMP_Text>(true).text = recipe.Result.Definition.DisplayName;
                button.onClick.AddListener(() => Select(index));
                button.gameObject.SetActive(true);
                recipes.Add(recipe);
                recipeButtons.Add(button);
            }
        }

        private void Select(int index)
        {
            selected = index >= 0 ? recipes[index] : null;
            for (int i = 0; i < recipeButtons.Count; i++)
                recipeButtons[i].image.color = i == index ? selectedRecipeColor : recipeTemplate.image.color;
            Refresh();
        }

        private void Refresh()
        {
            if (selected == null)
            {
                resultName.text = "Нет рецептов";
                description.text = string.Empty;
                resultIcon.enabled = false;
                ingredientNames.text = string.Empty;
                ingredientCounts.text = string.Empty;
                feedback.text = string.Empty;
                craftButton.interactable = false;
                return;
            }

            ItemStack result = selected.Result;
            resultName.text = $"{result.Definition.DisplayName}  ×{result.Count}";
            description.text = result.Definition.Description;
            resultIcon.sprite = result.Definition.Icon;
            resultIcon.enabled = resultIcon.sprite != null;

            var required = new Dictionary<ItemDefinition, long>();
            foreach (ItemStack ingredient in selected.Ingredients)
            {
                if (ingredient.IsEmpty)
                    continue;
                required.TryGetValue(ingredient.Definition, out long amount);
                required[ingredient.Definition] = amount + ingredient.Count;
            }

            var names = new StringBuilder();
            var counts = new StringBuilder();
            foreach (var entry in required)
            {
                if (names.Length > 0)
                {
                    names.AppendLine();
                    counts.AppendLine();
                }
                names.Append(entry.Key.DisplayName);
                counts.Append(inventory.CountCraftingMaterial(entry.Key)).Append(" / ").Append(entry.Value);
            }
            ingredientNames.text = names.ToString();
            ingredientCounts.text = counts.ToString();
            CraftingStatus status = selected.Check(inventory);
            craftButton.interactable = status == CraftingStatus.Ready;
            feedback.text = StatusMessage(status);
        }

        private void Craft()
        {
            if (!IsOpen || selected == null)
                return;

            ItemStack result = selected.Result;
            CraftingStatus status = selected.TryCraft(inventory);
            if (status == CraftingStatus.Ready)
            {
                string nextStatus = feedback.text;
                feedback.text = $"Создано: {result.Definition.DisplayName} ×{result.Count}";
                if (!string.IsNullOrEmpty(nextStatus))
                    feedback.text += "\n" + nextStatus;
            }
            else
            {
                Refresh();
            }
        }

        private static string StatusMessage(CraftingStatus status)
        {
            return status switch
            {
                CraftingStatus.MissingMaterials => "Не хватает материалов",
                CraftingStatus.NoSpace => "В рюкзаке нет места",
                CraftingStatus.InvalidRecipe => "Рецепт недоступен",
                _ => string.Empty
            };
        }
    }
}
