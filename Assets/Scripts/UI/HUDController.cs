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
        CheckMailbox, Gather, GoHome, Brew, Pack, Deliver, BrewSleepPotion, BuySpecial, CollectParcel, Rest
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
        shortcutButtons = null;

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

        UpdateShortcutsVisibility();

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

    // Mientras se está en la mesa de crafteo los íconos de atajos de los costados se esconden
    private VisualElement shortcutButtons;
    private CraftingRoom craftingRoom;
    private bool shortcutsHidden;

    private void UpdateShortcutsVisibility()
    {
        if (shortcutButtons == null)
        {
            shortcutButtons = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("ClockButtons");
            shortcutsHidden = false;
        }
        if (shortcutButtons == null) return;

        if (craftingRoom == null) craftingRoom = FindFirstObjectByType<CraftingRoom>();

        bool hide = craftingRoom != null && craftingRoom.IsInside;
        if (hide == shortcutsHidden) return;

        shortcutsHidden = hide;
        shortcutButtons.style.display = hide ? DisplayStyle.None : DisplayStyle.Flex;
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

        // Pagado el ingrediente, lo primero es ir al buzón por él
        if (progress.SleepIngredientPending) return Objective.CollectParcel;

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

        // Con el oro justo, comprar el ingrediente especial va antes que buscar más pedidos
        if (!progress.SleepIngredientObtained && progress.Money >= (sleepBox != null ? sleepBox.Cost : SleepPotionBox.DefaultCost))
            return Objective.BuySpecial;

        if (mailbox != null && mailbox.RemainingCount > 0 && !questManager.IsAtCapacity())
            return Objective.CheckMailbox;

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
            case Objective.CollectParcel:
                return isOutside
                    ? GameText.Pick("Recoger el paquete de Faelim en el buzón", "Pick up Faelim's parcel at the mailbox")
                    : GameText.Pick("Salir a recoger el paquete de Faelim", "Go pick up Faelim's parcel");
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
            autoSelectPending = true;
            // Un objetivo nuevo trae una lista nueva: si se había cerrado con C, vuelve a mostrarse
            ingredientListOpen = true;
            bool first = shownObjective == null;
            shownObjective = objective;
            shownOutside = isOutside;
            if (!first && objectiveIcon != null) PlayObjectiveChange();
        }

        ingredientItems.Clear();
        if (ingredientHint != null) ingredientHint.style.display = DisplayStyle.None;

        if (isOutside && objective == Objective.Gather)
            BuildIngredientList(uncovered);

        ApplyIngredientListVisibility();
    }

    // Cada pestaña (1, 2, 3) muestra lo que pide el pedido de ese número; una cuarta sería la poción del sueño pesado
    private const int MaxIngredientTabs = QuestManager.MaxActiveQuests + 1;

    private int selectedOrder;
    private VisualElement[] ingredientTabs;
    private Label ingredientHint;
    private int shownTabCount = -1;

    // Al terminar el pedido que se está viendo, la lista pasa sola al siguiente que falta; con 1, 2, 3 se puede volver
    private bool autoSelectPending;
    private readonly HashSet<string> doneOrders = new HashSet<string>();

    // Las pestañas (IngredientTab1, 2, 3...) y el recordatorio de teclas están en HUD.uxml; acá solo se enganchan
    private void BuildIngredientTabs()
    {
        List<VisualElement> found = new List<VisualElement>();
        for (int i = 0; i < MaxIngredientTabs; i++)
        {
            VisualElement tab = ingredientPanel.Q<VisualElement>("IngredientTab" + (i + 1));
            if (tab == null) break;

            int index = i;
            tab.RegisterCallback<ClickEvent>(_ => SetSelectedOrder(index));
            found.Add(tab);
        }

        ingredientTabs = found.ToArray();
        ingredientHint = ingredientPanel.Q<Label>("IngredientHint");
        shownTabCount = -1;
        UpdateIngredientTabs(0);
    }

    private void UpdateIngredientTabs(int count, List<bool> done = null)
    {
        if (ingredientTabs == null) return;

        count = Mathf.Min(count, ingredientTabs.Length);
        shownTabCount = count;
        for (int i = 0; i < ingredientTabs.Length; i++)
        {
            ingredientTabs[i].style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
            ingredientTabs[i].EnableInClassList("ingredient-tab--active", i == selectedOrder);
            ingredientTabs[i].EnableInClassList("ingredient-tab--done", done != null && i < done.Count && done[i]);
        }
    }

    // Un golpecito en la pestaña a la que pasó la lista, para que se note el cambio
    private void PopTab(int index)
    {
        VisualElement tab = ingredientTabs[index];

        SetTransition(tab, 0f, "scale");
        tab.style.scale = new Scale(new Vector3(1.35f, 1.35f, 1f));

        tab.schedule.Execute(() =>
        {
            SetTransition(tab, 0.5f, "scale");
            tab.style.scale = new Scale(Vector3.one);
        }).ExecuteLater(40);
    }

    private void SetSelectedOrder(int index)
    {
        if (selectedOrder == index) return;
        selectedOrder = index;
        RefreshQuests();
    }

    private void HandleIngredientViewKeys()
    {
        if (Time.timeScale <= 0f || Keyboard.current == null) return;
        if (ingredientPanel.resolvedStyle.display == DisplayStyle.None) return;

        Key[] keys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
        Key[] padKeys = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4 };

        for (int i = 0; i < shownTabCount && i < keys.Length; i++)
        {
            if (Keyboard.current[keys[i]].wasPressedThisFrame || Keyboard.current[padKeys[i]].wasPressedThisFrame)
            {
                SetSelectedOrder(i);
                return;
            }
        }
    }

    // Los pedidos activos en el orden de la lista de pedidos y, al final, la poción del sueño profundo
    private void BuildIngredientList(List<QuestData> uncovered)
    {
        List<KeyValuePair<string, PotionData>> orders = new List<KeyValuePair<string, PotionData>>();

        List<bool> covered = new List<bool>();
        foreach (QuestData quest in questManager.ActiveQuests)
        {
            if (quest == null || quest.Potion == null) continue;
            orders.Add(new KeyValuePair<string, PotionData>(quest.MissionName, quest.Potion));
            covered.Add(!uncovered.Contains(quest));
        }

        PotionData sleepPotion = QuestRequirements.GetSleepPotionToBrew();
        if (sleepPotion != null)
        {
            orders.Add(new KeyValuePair<string, PotionData>(sleepPotion.DisplayName, sleepPotion));
            covered.Add(false);
        }

        if (orders.Count == 0) return;

        selectedOrder = Mathf.Clamp(selectedOrder, 0, orders.Count - 1);

        // Lo que tiene el jugador se reparte en orden: el pedido 1 se queda con lo suyo y el 2 solo con lo que sobra.
        // Así dos pedidos que piden el mismo ingrediente no muestran los dos 3/3 con un solo juego de 3 en el canasto
        List<Dictionary<ItemData, int>> missingByOrder = SplitMissingByOrder(orders, covered);

        // Terminado = ya preparado o con todos sus ingredientes en el canasto
        List<bool> done = new List<bool>();
        for (int i = 0; i < orders.Count; i++)
            done.Add(covered[i] || missingByOrder[i].Count == 0);

        bool selectedJustFinished = done[selectedOrder] && !doneOrders.Contains(orders[selectedOrder].Key);
        int popped = -1;

        if ((autoSelectPending || selectedJustFinished) && done[selectedOrder])
        {
            int next = done.IndexOf(false);
            if (next >= 0)
            {
                selectedOrder = next;
                popped = next;
            }
        }

        autoSelectPending = false;
        doneOrders.Clear();
        for (int i = 0; i < orders.Count; i++)
            if (done[i]) doneOrders.Add(orders[i].Key);

        UpdateIngredientTabs(orders.Count, done);
        if (popped >= 0) PopTab(popped);

        Label title = new Label(orders[selectedOrder].Key);
        title.AddToClassList("ingredient-mission");
        ingredientItems.Add(title);

        if (covered[selectedOrder])
        {
            Label ready = new Label(GameText.Pick("Ya está preparado", "Already prepared"));
            ready.AddToClassList(EntryClass);
            ready.AddToClassList(EntryDoneClass);
            ingredientItems.Add(ready);
        }
        else
        {
            // Lo ya procesado de más (ej. molido cuando iba entero) no cuenta: hay que juntar otro
            Dictionary<ItemData, int> missing = missingByOrder[selectedOrder];

            foreach (KeyValuePair<ItemData, int> pair in QuestRequirements.GetItemTotals(orders[selectedOrder].Value))
            {
                missing.TryGetValue(pair.Key, out int missingAmount);
                int have = pair.Value - missingAmount;
                ingredientItems.Add(BuildIngredientLine(pair.Key, Mathf.Clamp(have, 0, pair.Value), pair.Value, true));
            }
        }

        if (ingredientHint != null && orders.Count > 1)
        {
            string numbers = string.Join(" · ", System.Linq.Enumerable.Range(1, Mathf.Min(orders.Count, ingredientTabs.Length)));
            ingredientHint.text = numbers + GameText.Pick(": cambiar de pedido", ": switch order");
            ingredientHint.style.display = DisplayStyle.Flex;
        }
    }

    private readonly List<QuestRequirements.Shortfall> shortfallBuffer = new List<QuestRequirements.Shortfall>();

    // Lo que le falta a cada pedido, contando que los anteriores ya se llevaron lo que había
    private List<Dictionary<ItemData, int>> SplitMissingByOrder(List<KeyValuePair<string, PotionData>> orders, List<bool> covered)
    {
        List<Dictionary<ItemData, int>> result = new List<Dictionary<ItemData, int>>();
        List<PotionData> claimed = new List<PotionData>();
        Dictionary<ItemData, int> previous = new Dictionary<ItemData, int>();

        for (int i = 0; i < orders.Count; i++)
        {
            Dictionary<ItemData, int> own = new Dictionary<ItemData, int>();
            result.Add(own);
            if (covered[i]) continue;

            claimed.Add(orders[i].Value);
            QuestRequirements.FillShortfall(claimed, inventory, shortfallBuffer);

            Dictionary<ItemData, int> current = new Dictionary<ItemData, int>();
            foreach (QuestRequirements.Shortfall entry in shortfallBuffer)
            {
                current[entry.Item] = entry.Missing;
                previous.TryGetValue(entry.Item, out int before);
                if (entry.Missing > before) own[entry.Item] = entry.Missing - before;
            }

            previous = current;
        }

        return result;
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
            int size = compact ? 36 : 40;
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
