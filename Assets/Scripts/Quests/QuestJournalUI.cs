using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using System.Linq;

[RequireComponent(typeof(UIDocument))]
public class QuestJournalUI : MonoBehaviour
{
    [SerializeField] private QuestManager questManager;
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private VisualTreeAsset questCardTemplate;
    [SerializeField] private VisualTreeAsset questRowTemplate;

    private static readonly Color CraftedColor = new Color(1f, 0.5f, 0f, 0.25f);   //naranja, poca transparencia
    private static readonly Color DeliveredColor = new Color(0f, 0.8f, 0.2f, 0.25f); //verde, poca transparencia
    private static readonly Color PackedColor = new Color(0.62f, 0.4f, 0.9f, 0.3f); //violeta


    private VisualElement journalRoot;
    private List<PotionData> unassignedParcels; // paquetes que todavía no se anotaron en una tarjeta
    private Label titleLabel;
    private bool isCollapsed;
    private ScrollView scrollView;

    private void Awake()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        scrollView = root.Q<ScrollView>("QuestScrollView");

        journalRoot = root.Q<VisualElement>("QuestJournalRoot");
        titleLabel = root.Q<Label>("JournalTitle");
        journalRoot.style.transformOrigin = new TransformOrigin(Length.Percent(100), Length.Percent(0));
        journalRoot.style.width = 380;
        journalRoot.style.scale = new Scale(new Vector3(1.15f, 1.15f, 1f));
    }

    // Lo oculta, por ejemplo, la mesa de crafteo, que muestra su propio panel de receta
    public void SetVisible(bool visible)
    {
        if (journalRoot != null)
            journalRoot.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void Update()
    {
        if (Keyboard.current.qKey.wasPressedThisFrame)
        {
            isCollapsed = !isCollapsed;
            scrollView.style.display = isCollapsed ? DisplayStyle.None : DisplayStyle.Flex;
        }
    }

    private void OnEnable()
    {
        inventory.OnInventoryChanged += Refresh;
        questManager.OnQuestsChanged += Refresh;
        HomeStorage.Instance.OnStorageChanged += Refresh;
        GameProgressManager.Instance.OnDayStarted += Refresh;
        GameProgressManager.Instance.OnNightStarted += Refresh;
        GameProgressManager.Instance.OnWentOutside += Refresh;
        GameProgressManager.Instance.OnWentInside += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        inventory.OnInventoryChanged -= Refresh;
        questManager.OnQuestsChanged -= Refresh;
        HomeStorage.Instance.OnStorageChanged -= Refresh;
        GameProgressManager.Instance.OnDayStarted -= Refresh;
        GameProgressManager.Instance.OnNightStarted -= Refresh;
        GameProgressManager.Instance.OnWentOutside -= Refresh;
        GameProgressManager.Instance.OnWentInside -= Refresh;
    }

    private void Refresh()
    {
        scrollView.Clear();

        bool isOutside = GameProgressManager.Instance.IsOutside;
        PotionData sleepPotion = GameDatabase.Instance.SleepPotion;
        bool showSleepPotion = sleepPotion != null && QuestRequirements.GetSleepPotionToBrew() != null;

        List<QuestData> uncovered = QuestRequirements.GetUncoveredQuests(questManager);
        Dictionary<ItemData, int> remaining = new Dictionary<ItemData, int>();
        unassignedParcels = new List<PotionData>(HomeStorage.Instance.Packages);
        CalculateUsable(uncovered, showSleepPotion ? sleepPotion : null);

        foreach (QuestData quest in questManager.ActiveQuests)
        {
            if (quest == null) continue;

            bool covered = !uncovered.Contains(quest);

            scrollView.Add(isOutside
                ? BuildGatherCard(quest, covered, remaining)
                : BuildRecipeCard(quest, covered));
        }

        if (showSleepPotion)
            scrollView.Add(BuildSleepPotionCard(sleepPotion, isOutside, remaining));

        int totalCount = questManager.ActiveQuests.Count + (showSleepPotion ? 1 : 0);
        titleLabel.text = totalCount > 0 ? $"Diario de objetivos ({totalCount})" : "Diario de objetivos";
    }

    // Cuánto de cada ítem sirve de verdad para lo que falta preparar: lo procesado de más (ej. molido
    // cuando iba entero) ya no cuenta, igual que en la lista del HUD
    private readonly Dictionary<ItemData, int> usableByItem = new Dictionary<ItemData, int>();
    private readonly List<QuestRequirements.Shortfall> shortfallBuffer = new List<QuestRequirements.Shortfall>();

    private void CalculateUsable(List<QuestData> uncovered, PotionData sleepPotion)
    {
        usableByItem.Clear();

        List<PotionData> pending = new List<PotionData>();
        foreach (QuestData quest in uncovered)
            pending.Add(quest.Potion);
        if (sleepPotion != null) pending.Add(sleepPotion);

        QuestRequirements.FillShortfall(pending, inventory, shortfallBuffer);

        foreach (PotionData potion in pending)
        {
            foreach (KeyValuePair<ItemData, int> pair in QuestRequirements.GetItemTotals(potion))
            {
                usableByItem.TryGetValue(pair.Key, out int total);
                usableByItem[pair.Key] = total + pair.Value;
            }
        }

        foreach (QuestRequirements.Shortfall entry in shortfallBuffer)
            usableByItem[entry.Item] = Mathf.Max(0, usableByItem[entry.Item] - entry.Missing);
    }

    // Adentro muestra la receta; afuera, lo que falta juntar, igual que en los pedidos
    private VisualElement BuildSleepPotionCard(PotionData sleepPotion, bool isOutside, Dictionary<ItemData, int> remaining)
    {
        VisualElement card = questCardTemplate.Instantiate();

        card.Q<Label>("VillagerName").text = "Para mí";
        card.Q<Label>("MissionName").text = sleepPotion.DisplayName;

        VisualElement rowsContainer = card.Q<VisualElement>("RowsContainer");

        if (isOutside)
        {
            foreach (KeyValuePair<ItemData, int> pair in QuestRequirements.GetItemTotals(sleepPotion))
                rowsContainer.Add(BuildGatherRow(pair.Key, pair.Value, false, remaining));

            return card;
        }

        foreach (PotionIngredient ingredient in sleepPotion.Ingredients)
        {
            if (ingredient != null && ingredient.Item != null)
                rowsContainer.Add(BuildRecipeRow(ingredient));
        }

        return card;
    }

    // Afuera: qué ir a recolectar, por ítem (lo crudo puede procesarse después, lo procesado no vuelve atrás).
    // Las quests ya cubiertas (poción hecha o entregada) se muestran completas y no consumen lo recolectado.
    private VisualElement BuildGatherCard(QuestData quest, bool covered, Dictionary<ItemData, int> remaining)
    {
        VisualElement card = questCardTemplate.Instantiate();

        card.Q<Label>("VillagerName").text = quest.ClientName;
        card.Q<Label>("MissionName").text = quest.MissionName;

        VisualElement rowsContainer = card.Q<VisualElement>("RowsContainer");
        foreach (KeyValuePair<ItemData, int> pair in QuestRequirements.GetItemTotals(quest.Potion))
            rowsContainer.Add(BuildGatherRow(pair.Key, pair.Value, covered, remaining));

        ApplyQuestStatus(card, quest, covered);
        return card;
    }

    private VisualElement BuildGatherRow(ItemData item, int needed, bool covered, Dictionary<ItemData, int> remaining)
    {
        VisualElement row = questRowTemplate.Instantiate();

        int allocated = needed;

        if (!covered)
        {
            if (!remaining.ContainsKey(item))
                remaining[item] = usableByItem.TryGetValue(item, out int usable) ? usable : QuestRequirements.GetOwned(item, inventory);

            allocated = Mathf.Min(remaining[item], needed);
            remaining[item] -= allocated;
        }

        row.Q<Label>("IngredientLabel").text = item.DisplayName;
        AddIcon(row, item.GetIcon(ItemState.Raw));
        row.Q<Label>("ProgressLabel").text = $"{allocated}/{needed}";
        row.Q<Label>("ProgressLabel").style.color = allocated >= needed ? Color.green : Color.red;

        return row;
    }

    // Adentro: la receta real de la poción, con el estado de cada ingrediente tal como va al caldero.
    private VisualElement BuildRecipeCard(QuestData quest, bool covered)
    {
        VisualElement card = questCardTemplate.Instantiate();

        card.Q<Label>("VillagerName").text = quest.ClientName;
        card.Q<Label>("MissionName").text = quest.MissionName;

        VisualElement rowsContainer = card.Q<VisualElement>("RowsContainer");

        if (quest.Potion != null)
        {
            foreach (PotionIngredient ingredient in quest.Potion.Ingredients)
            {
                if (ingredient != null && ingredient.Item != null)
                    rowsContainer.Add(BuildRecipeRow(ingredient));
            }
        }

        ApplyQuestStatus(card, quest, covered);
        return card;
    }

    private VisualElement BuildRecipeRow(PotionIngredient ingredient)
    {
        VisualElement row = questRowTemplate.Instantiate();

        Label ingredientLabel = row.Q<Label>("IngredientLabel");
        ingredientLabel.text = $"{ingredient.Amount} x {ingredient.Key.DisplayName}";
        ingredientLabel.style.letterSpacing = 1;
        ingredientLabel.style.flexGrow = 1;
        ingredientLabel.style.whiteSpace = WhiteSpace.NoWrap;

        row.Q<Label>("ProgressLabel").style.display = DisplayStyle.None;
        AddIcon(row, ingredient.Item.GetIcon(ingredient.State) ?? ingredient.Item.GetIcon(ItemState.Raw));

        return row;
    }

    // Ícono del ingrediente al comienzo de la fila; el texto ocupa el resto
    private static void AddIcon(VisualElement row, Sprite icon)
    {
        if (icon == null) return;

        VisualElement line = row.Q<VisualElement>("Fila") ?? row;
        Label label = row.Q<Label>("IngredientLabel");
        label.style.flexGrow = 1;
        label.style.paddingLeft = 10;

        Image image = new Image { sprite = icon, scaleMode = ScaleMode.ScaleToFit };
        image.style.width = 34;
        image.style.height = 34;
        image.style.flexShrink = 0;
        image.style.alignSelf = Align.Center;
        image.style.marginLeft = 12;
        line.Insert(0, image);
    }

    // covered = la quest ya no necesita ingredientes (poción hecha, empaquetada o entregada).
    private void ApplyQuestStatus(VisualElement card, QuestData quest, bool covered)
    {
        bool delivered = questManager.PendingDeliveries.Contains(quest);
        bool packed = !delivered && covered && unassignedParcels.Remove(quest.Potion);

        if (!delivered && !covered) return;

        card.style.backgroundColor = delivered ? DeliveredColor : packed ? PackedColor : CraftedColor;

        Label statusLabel = new Label(delivered ? "Entregada" : packed ? "Empaquetada" : "Crafteada");
        statusLabel.style.position = Position.Absolute;
        statusLabel.style.top = 4;
        statusLabel.style.right = 4;
        statusLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
        statusLabel.style.color = Color.white;
        card.Add(statusLabel);
    }
}
