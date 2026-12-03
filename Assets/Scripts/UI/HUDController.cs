using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Llena los paneles de HUD.uxml: objetivo, ingredientes por recoger, estado (canasto, sanidad, oro) y día del reloj.
[RequireComponent(typeof(UIDocument))]
public class HUDController : MonoBehaviour
{
    private const string EntryClass = "ingredient-entry";
    private const string EntryDoneClass = "ingredient-entry--done";

    private enum Objective
    {
        CheckMailbox, Gather, GoHome, Brew, Pack, Deliver, BrewSleepPotion, BuySpecial, Rest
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
        BuildIngredientTabs();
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

    // C abre y cierra el listado de ingredientes por recolectar
    private bool ingredientListOpen = true;

    private void ToggleIngredientList()
    {
        ingredientListOpen = !ingredientListOpen;
        ApplyIngredientListVisibility();
    }

    private void ApplyIngredientListVisibility()
    {
        bool show = ingredientListOpen && ingredientItems.childCount > 0;
        ingredientPanel.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
    }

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

        if (Time.timeScale > 0f && Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame)
            ToggleIngredientList();

        HandleIngredientViewKeys();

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

        if (!progress.SleepIngredientObtained && progress.Money >= (sleepBox != null ? sleepBox.Cost : SleepPotionBox.DefaultCost))
            return Objective.BuySpecial;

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
            BuildIngredientList(uncovered);

        ApplyIngredientListVisibility();
    }

    // El listado se puede ver unificado (1) o separado por misión (2)
    private enum IngredientView { Unified, ByMission }

    private IngredientView ingredientView = IngredientView.Unified;
    private VisualElement[] ingredientTabs;

    private void BuildIngredientTabs()
    {
        ingredientPanel.Q<VisualElement>("IngredientTabs")?.RemoveFromHierarchy();

        VisualElement strip = new VisualElement { name = "IngredientTabs" };
        ingredientTabs = new VisualElement[2];

        for (int i = 0; i < ingredientTabs.Length; i++)
        {
            IngredientView view = (IngredientView)i;
            Label number = new Label((i + 1).ToString());
            number.pickingMode = PickingMode.Ignore;

            VisualElement tab = new VisualElement();
            tab.AddToClassList("ingredient-tab");
            tab.Add(number);
            tab.RegisterCallback<ClickEvent>(_ => SetIngredientView(view));

            strip.Add(tab);
            ingredientTabs[i] = tab;
        }

        ingredientPanel.Add(strip);
        UpdateIngredientTabs();
    }

    private void UpdateIngredientTabs()
    {
        if (ingredientTabs == null) return;
        for (int i = 0; i < ingredientTabs.Length; i++)
            ingredientTabs[i].EnableInClassList("ingredient-tab--active", i == (int)ingredientView);
    }

    private void SetIngredientView(IngredientView view)
    {
        if (ingredientView == view) return;
        ingredientView = view;
        UpdateIngredientTabs();
        RefreshQuests();
    }

    private void HandleIngredientViewKeys()
    {
        if (Time.timeScale <= 0f || Keyboard.current == null) return;
        if (ingredientPanel.resolvedStyle.display == DisplayStyle.None) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame)
            SetIngredientView(IngredientView.Unified);
        else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame)
            SetIngredientView(IngredientView.ByMission);
    }

    // Una entrada por pedido pendiente (las misiones y, al final, la poción del sueño profundo)
    private void BuildIngredientList(List<QuestData> uncovered)
    {
        List<KeyValuePair<string, PotionData>> orders = new List<KeyValuePair<string, PotionData>>();
        foreach (QuestData quest in uncovered)
            orders.Add(new KeyValuePair<string, PotionData>(quest.MissionName, quest.Potion));

        PotionData sleepPotion = QuestRequirements.GetSleepPotionToBrew();
        if (sleepPotion != null)
            orders.Add(new KeyValuePair<string, PotionData>(sleepPotion.DisplayName, sleepPotion));

        if (ingredientView == IngredientView.ByMission)
            BuildMissionList(orders);
        else
            BuildUnifiedList(orders);
    }

    // Un solo renglon por ingrediente, sumando lo que piden todas las pociones pendientes
    private void BuildUnifiedList(List<KeyValuePair<string, PotionData>> orders)
    {
        List<ItemData> order = new List<ItemData>();
        Dictionary<ItemData, int> needed = new Dictionary<ItemData, int>();

        foreach (KeyValuePair<string, PotionData> entry in orders)
        {
            foreach (KeyValuePair<ItemData, int> pair in QuestRequirements.GetItemTotals(entry.Value))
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
            ingredientItems.Add(BuildIngredientLine(item, have, total, false));
        }
    }

    // Lo que se tiene se reparte entre las misiones en orden, para no contarlo dos veces
    private void BuildMissionList(List<KeyValuePair<string, PotionData>> orders)
    {
        Dictionary<ItemData, int> remaining = new Dictionary<ItemData, int>();
        bool first = true;

        foreach (KeyValuePair<string, PotionData> entry in orders)
        {
            List<KeyValuePair<ItemData, int>> totals = QuestRequirements.GetItemTotals(entry.Value);
            if (totals.Count == 0) continue;

            if (!first)
            {
                VisualElement divider = new VisualElement();
                divider.AddToClassList("ingredient-divider");
                ingredientItems.Add(divider);
            }
            first = false;

            Label title = new Label(entry.Key);
            title.AddToClassList("ingredient-mission");
            ingredientItems.Add(title);

            foreach (KeyValuePair<ItemData, int> pair in totals)
            {
                if (!remaining.ContainsKey(pair.Key))
                    remaining[pair.Key] = QuestRequirements.GetOwned(pair.Key, inventory);

                int have = Mathf.Min(remaining[pair.Key], pair.Value);
                remaining[pair.Key] -= have;
                ingredientItems.Add(BuildIngredientLine(pair.Key, have, pair.Value, true));
            }
        }
    }

    private static VisualElement BuildIngredientLine(ItemData item, int have, int total, bool compact)
    {
        Label entry = new Label(item.DisplayName + "  " + have + "/" + total);
        entry.AddToClassList(EntryClass);
        entry.EnableInClassList(EntryDoneClass, have >= total);
        entry.EnableInClassList("ingredient-entry--compact", compact);

        VisualElement line = new VisualElement();
        line.AddToClassList("ingredient-line");
        line.style.flexDirection = FlexDirection.Row;
        line.style.alignItems = Align.Center;

        Sprite icon = item.GetIcon(ItemState.Raw);
        if (icon != null)
        {
            int size = compact ? 26 : 30;
            Image image = new Image { sprite = icon, scaleMode = ScaleMode.ScaleToFit };
            image.style.width = size;
            image.style.height = size;
            image.style.flexShrink = 0;
            image.style.marginRight = 6;
            line.Add(image);
        }

        line.Add(entry);
        return line;
    }
}
