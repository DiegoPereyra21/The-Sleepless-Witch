using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Llena los paneles de HUD.uxml: objetivo, ingredientes por recoger, estado (canasto, sanidad, oro) y día del reloj.
[RequireComponent(typeof(UIDocument))]
public class HUDController : MonoBehaviour
{
    private const string EntryClass = "ingredient-entry";
    private const string EntryDoneClass = "ingredient-entry--done";

    private VisualElement objectivePanel;
    private Label objectiveText;
    private VisualElement ingredientPanel;
    private VisualElement ingredientItems;
    private Label[] statusNames;
    private Label[] statusAmounts;
    private Label dayLabel;

    private PlayerInventory inventory;
    private QuestManager questManager;
    private DayTransition dayTransition;

    // Los números cambian desde muchos lugares: se leen cada cuadro y solo se escribe lo que cambió
    private int shownCount = -1;
    private int shownCapacity = -1;
    private int shownSanity = -1;
    private int shownMoney = -1;
    private int shownDay = -1;

    private void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;

        objectivePanel = root.Q<VisualElement>("QuestJournalRoot");
        objectiveText = root.Q<Label>("ObjectiveText");
        ingredientPanel = root.Q<VisualElement>("IngredientPickupList");
        ingredientItems = root.Q<VisualElement>("IngredientListItems");
        dayLabel = root.Q<Label>("DayLabel");

        statusNames = new[] { root.Q<Label>("StatusName1"), root.Q<Label>("StatusName2"), root.Q<Label>("StatusName3") };
        statusAmounts = new[] { root.Q<Label>("StatusAmount1"), root.Q<Label>("StatusAmount2"), root.Q<Label>("StatusAmount3") };

        statusNames[0].text = GameText.Pick("Inventario", "Basket");
        statusNames[1].text = GameText.Pick("Sanidad", "Sanity");
        statusNames[2].text = GameText.Pick("Oro", "Gold");

        shownCount = shownCapacity = shownSanity = shownMoney = shownDay = -1;

        FindSources();
        Subscribe();
        RefreshQuests();
    }

    private void OnDisable() => Unsubscribe();

    // Estos objetos viven en la escena, no en el prefab del HUD
    private void FindSources()
    {
        if (inventory == null) inventory = FindFirstObjectByType<PlayerInventory>();
        if (questManager == null) questManager = FindFirstObjectByType<QuestManager>();
        if (dayTransition == null) dayTransition = FindFirstObjectByType<DayTransition>();
    }

    private void Subscribe()
    {
        if (inventory != null) inventory.OnInventoryChanged += RefreshQuests;
        if (questManager != null) questManager.OnQuestsChanged += RefreshQuests;
        if (HomeStorage.Instance != null) HomeStorage.Instance.OnStorageChanged += RefreshQuests;

        GameProgressManager progress = GameProgressManager.Instance;
        if (progress == null) return;
        progress.OnWentOutside += RefreshQuests;
        progress.OnWentInside += RefreshQuests;
        progress.OnDayStarted += RefreshQuests;
        progress.OnNightStarted += RefreshQuests;
    }

    private void Unsubscribe()
    {
        if (inventory != null) inventory.OnInventoryChanged -= RefreshQuests;
        if (questManager != null) questManager.OnQuestsChanged -= RefreshQuests;
        if (HomeStorage.Instance != null) HomeStorage.Instance.OnStorageChanged -= RefreshQuests;

        GameProgressManager progress = GameProgressManager.Instance;
        if (progress == null) return;
        progress.OnWentOutside -= RefreshQuests;
        progress.OnWentInside -= RefreshQuests;
        progress.OnDayStarted -= RefreshQuests;
        progress.OnNightStarted -= RefreshQuests;
    }

    private void Update()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (progress == null) return;

        if (inventory == null || questManager == null)
        {
            FindSources();
            if (inventory != null || questManager != null)
            {
                Unsubscribe();
                Subscribe();
                RefreshQuests();
            }
        }

        if (inventory != null)
        {
            int count = inventory.TotalCount;
            int capacity = inventory.Container.Capacity;
            if (count != shownCount || capacity != shownCapacity)
            {
                shownCount = count;
                shownCapacity = capacity;
                statusAmounts[0].text = capacity > 0 ? count + "/" + capacity : count.ToString();
            }
        }

        if (dayTransition == null) dayTransition = FindFirstObjectByType<DayTransition>();
        if (dayTransition != null && dayTransition.SanityPercent != shownSanity)
        {
            shownSanity = dayTransition.SanityPercent;
            statusAmounts[1].text = shownSanity + "%";
        }

        if (progress.Money != shownMoney)
        {
            shownMoney = progress.Money;
            statusAmounts[2].text = shownMoney.ToString();
        }

        if (progress.CurrentDay != shownDay)
        {
            shownDay = progress.CurrentDay;
            dayLabel.text = GameText.Pick("Día ", "Day ") + shownDay;
        }
    }

    // Objetivo actual y qué falta recolectar (misma cuenta que el diario de misiones)
    private void RefreshQuests()
    {
        if (objectivePanel == null || questManager == null || HomeStorage.Instance == null || GameProgressManager.Instance == null) return;

        bool isOutside = GameProgressManager.Instance.IsOutside;
        List<QuestData> uncovered = QuestRequirements.GetUncoveredQuests(questManager);

        // Adentro solo hay objetivo mientras falte preparar alguna poción
        bool hasObjective = isOutside || uncovered.Count > 0;
        objectivePanel.style.display = hasObjective ? DisplayStyle.Flex : DisplayStyle.None;
        objectiveText.text = isOutside
            ? GameText.Pick("Recolectar ingredientes", "Gather ingredients")
            : GameText.Pick("Preparar pociones", "Brew potions");

        ingredientItems.Clear();

        if (isOutside)
        {
            // Lo ya recolectado se reparte entre las quests en orden, como en el diario
            Dictionary<ItemData, int> remaining = new Dictionary<ItemData, int>();

            foreach (QuestData quest in uncovered)
            {
                foreach (KeyValuePair<ItemData, int> pair in QuestRequirements.GetItemTotals(quest.Potion))
                {
                    if (!remaining.ContainsKey(pair.Key))
                        remaining[pair.Key] = QuestRequirements.GetOwned(pair.Key, inventory);

                    int have = Mathf.Min(remaining[pair.Key], pair.Value);
                    remaining[pair.Key] -= have;

                    Label entry = new Label(pair.Key.DisplayName + "  " + have + "/" + pair.Value);
                    entry.AddToClassList(EntryClass);
                    entry.EnableInClassList(EntryDoneClass, have >= pair.Value);
                    ingredientItems.Add(entry);
                }
            }
        }

        ingredientPanel.style.display = ingredientItems.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
