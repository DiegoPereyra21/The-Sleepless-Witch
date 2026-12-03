using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Llena los paneles de HUD.uxml: objetivo, ingredientes por recoger, estado (canasto, sanidad, oro) y día del reloj.
[RequireComponent(typeof(UIDocument))]
public class HUDController : MonoBehaviour
{
    private const string EntryClass = "ingredient-entry";
    private const string EntryDoneClass = "ingredient-entry--done";

    private enum Objective
    {
        CheckMailbox, Gather, GoHome, Brew, Pack, Deliver, BrewSleepPotion, BuySpecial, CollectSpecial, Rest
    }

    private const float ObjectivePollInterval = 0.5f;

    private VisualElement objectivePanel;
    private Label objectiveText;
    private VisualElement objectiveIcon;
    private VisualElement objectiveFlash;
    private Mailbox mailbox;
    private SleepPotionBox sleepBox;
    private Objective? shownObjective;
    private bool shownOutside;
    private float nextObjectivePoll;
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
        shownObjective = null;
        BuildObjectiveDecoration();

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
        if (mailbox == null) mailbox = FindFirstObjectByType<Mailbox>();
        if (sleepBox == null) sleepBox = FindFirstObjectByType<SleepPotionBox>();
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

        // Algunas condiciones (el oro, el ingrediente especial, el buzón) no avisan solas: se revisan seguido
        if (Time.unscaledTime >= nextObjectivePoll)
        {
            nextObjectivePoll = Time.unscaledTime + ObjectivePollInterval;
            if (CanEvaluate() && (shownObjective != EvaluateObjective(progress.IsOutside, QuestRequirements.GetUncoveredQuests(questManager)) || shownOutside != progress.IsOutside))
                RefreshQuests();
        }
    }

    private bool CanEvaluate() =>
        objectivePanel != null && questManager != null && HomeStorage.Instance != null && GameProgressManager.Instance != null;

    // Lo que Ofelia tiene que hacer ahora, según dónde está y cómo va el día
    private Objective EvaluateObjective(bool isOutside, List<QuestData> uncovered)
    {
        GameProgressManager progress = GameProgressManager.Instance;
        HomeStorage storage = HomeStorage.Instance;
        GameDatabase database = GameDatabase.Instance;

        if (database != null && database.SleepPotion != null && storage.HasCraftedPotion(database.SleepPotion))
            return Objective.Rest;

        // Con el ojo de leprechaun en la mano, la poción del sueño pesado también hay que juntarla y prepararla
        bool brewingSleep = QuestRequirements.GetSleepPotionToBrew() != null;
        bool anythingToBrew = uncovered.Count > 0 || brewingSleep;
        bool missingMaterials = anythingToBrew && !QuestRequirements.HasAllMaterials(questManager, inventory);

        if (isOutside && anythingToBrew)
            return missingMaterials ? Objective.Gather : Objective.GoHome;

        if (mailbox != null && mailbox.DeliverableCount > 0) return Objective.Deliver;
        if (uncovered.Count > 0 && !missingMaterials) return Objective.Brew;
        if (storage.PotionToPack != null) return Objective.Pack;
        if (uncovered.Count > 0) return Objective.Gather;

        if (brewingSleep) return missingMaterials ? Objective.Gather : Objective.BrewSleepPotion;

        if (mailbox != null && mailbox.RemainingCount > 0 && !questManager.IsAtCapacity())
            return Objective.CheckMailbox;

        if (progress.SleepIngredientPurchased)
        {
            if (progress.CurrentDay > progress.SleepIngredientPurchaseDay) return Objective.CollectSpecial;
        }
        else if (progress.Money >= (sleepBox != null ? sleepBox.Cost : SleepPotionBox.DefaultCost))
        {
            return Objective.BuySpecial;
        }

        return Objective.Rest;
    }

    private static string ObjectiveText(Objective objective, bool isOutside)
    {
        switch (objective)
        {
            case Objective.CheckMailbox:
                return isOutside
                    ? GameText.Pick("Revisar el buzón", "Check the mailbox")
                    : GameText.Pick("Salir a revisar el buzón", "Go check the mailbox");
            case Objective.Gather: return GameText.Pick("Recolectar ingredientes", "Gather ingredients");
            case Objective.GoHome: return GameText.Pick("Volver a la casa", "Head back home");
            case Objective.Brew: return GameText.Pick("Preparar pociones", "Brew potions");
            case Objective.Pack: return GameText.Pick("Empaquetar pedidos", "Pack the orders");
            case Objective.Deliver: return GameText.Pick("Entregar pedidos al buzón", "Deliver orders to the mailbox");
            case Objective.BrewSleepPotion: return GameText.Pick("Preparar poción de sueño pesado", "Brew the deep sleep potion");
            case Objective.BuySpecial: return GameText.Pick("Comprar ingrediente especial", "Buy the special ingredient");
            case Objective.CollectSpecial: return GameText.Pick("Recoger ingrediente especial", "Pick up the special ingredient");
            default: return GameText.Pick("Recostarse un rato", "Lie down for a while");
        }
    }

    // El ícono de misión y el destello dorado que marca los cambios están en HUD.uxml
    private void BuildObjectiveDecoration()
    {
        objectiveFlash = objectivePanel.Q<VisualElement>("ObjectiveFlash");
        objectiveIcon = objectivePanel.Q<VisualElement>("ObjectiveIcon");
    }

    // Texto nuevo: entra deslizándose, el panel hace un pulso y el borde destella
    private void PlayObjectiveChange()
    {
        SetTransition(objectiveText, 0f, "opacity", "translate");
        objectiveText.style.opacity = 0f;
        objectiveText.style.translate = new Translate(-16, 0);

        SetTransition(objectivePanel, 0f, "scale");
        objectivePanel.style.scale = new Scale(new Vector3(1.1f, 1.1f, 1f));

        SetTransition(objectiveIcon, 0f, "scale");
        objectiveIcon.style.scale = new Scale(new Vector3(1.5f, 1.5f, 1f));

        SetTransition(objectiveFlash, 0f, "background-color");
        objectiveFlash.style.backgroundColor = new Color(1f, 0.82f, 0.4f, 0.5f);

        objectivePanel.schedule.Execute(() =>
        {
            SetTransition(objectiveText, 0.45f, "opacity", "translate");
            objectiveText.style.opacity = 1f;
            objectiveText.style.translate = new Translate(0, 0);

            SetTransition(objectivePanel, 0.55f, "scale");
            objectivePanel.style.scale = new Scale(Vector3.one);

            SetTransition(objectiveIcon, 0.7f, "scale");
            objectiveIcon.style.scale = new Scale(Vector3.one);

            SetTransition(objectiveFlash, 0.9f, "background-color");
            objectiveFlash.style.backgroundColor = new Color(1f, 0.82f, 0.4f, 0f);
        }).ExecuteLater(40);
    }

    private static void SetTransition(VisualElement element, float seconds, params string[] properties)
    {
        List<StylePropertyName> names = new List<StylePropertyName>();
        foreach (string property in properties) names.Add(new StylePropertyName(property));
        element.style.transitionProperty = names;
        element.style.transitionDuration = new List<TimeValue> { new TimeValue(seconds, TimeUnit.Second) };
    }

    // Objetivo actual y qué falta recolectar (misma cuenta que el diario de misiones)
    private void RefreshQuests()
    {
        if (objectivePanel == null || questManager == null || HomeStorage.Instance == null || GameProgressManager.Instance == null) return;

        bool isOutside = GameProgressManager.Instance.IsOutside;
        List<QuestData> uncovered = QuestRequirements.GetUncoveredQuests(questManager);

        Objective objective = EvaluateObjective(isOutside, uncovered);
        objectivePanel.style.display = DisplayStyle.Flex;
        objectiveText.text = ObjectiveText(objective, isOutside);
        objectiveText.style.fontSize = objectiveText.text.Length > 24 ? 20 : 26;

        if (shownObjective != objective || shownOutside != isOutside)
        {
            bool first = shownObjective == null;
            shownObjective = objective;
            shownOutside = isOutside;
            if (!first && objectiveIcon != null) PlayObjectiveChange();
        }

        ingredientItems.Clear();

        if (isOutside && objective == Objective.Gather)
        {
            // Un solo renglon por ingrediente, sumando lo que piden todas las pociones pendientes
            List<ItemData> order = new List<ItemData>();
            Dictionary<ItemData, int> needed = new Dictionary<ItemData, int>();

            List<PotionData> potions = new List<PotionData>();
            foreach (QuestData quest in uncovered)
                potions.Add(quest.Potion);

            PotionData sleepPotion = QuestRequirements.GetSleepPotionToBrew();
            if (sleepPotion != null) potions.Add(sleepPotion);

            foreach (PotionData potion in potions)
            {
                foreach (KeyValuePair<ItemData, int> pair in QuestRequirements.GetItemTotals(potion))
                {
                    if (!needed.ContainsKey(pair.Key))
                    {
                        needed[pair.Key] = 0;
                        order.Add(pair.Key);
                    }
                    needed[pair.Key] += pair.Value;
                }
            }

            foreach (ItemData item in order)
            {
                int total = needed[item];
                int have = Mathf.Min(QuestRequirements.GetOwned(item, inventory), total);

                Label entry = new Label(item.DisplayName + "  " + have + "/" + total);
                entry.AddToClassList(EntryClass);
                entry.EnableInClassList(EntryDoneClass, have >= total);
                VisualElement line = new VisualElement();
                line.AddToClassList("ingredient-line");
                line.style.flexDirection = FlexDirection.Row;
                line.style.alignItems = Align.Center;

                Sprite icon = item.GetIcon(ItemState.Raw);
                if (icon != null)
                {
                    Image image = new Image { sprite = icon, scaleMode = ScaleMode.ScaleToFit };
                    image.style.width = 30;
                    image.style.height = 30;
                    image.style.flexShrink = 0;
                    image.style.marginRight = 6;
                    line.Add(image);
                }

                line.Add(entry);
                ingredientItems.Add(line);
            }
        }

        ingredientPanel.style.display = ingredientItems.childCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
    }
}
