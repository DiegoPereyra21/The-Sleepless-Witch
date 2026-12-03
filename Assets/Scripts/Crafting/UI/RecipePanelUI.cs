using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Receta del pedido pendiente: va tildando lo que ya está en el caldero.
[RequireComponent(typeof(UIDocument))]
public class RecipePanelUI : MonoBehaviour, ICraftingPart
{
    [SerializeField] private CraftingRoom room;
    [SerializeField] private CraftingPointer pointer;
    [Tooltip("Si se deja vacío se busca en la escena")]
    [SerializeField] private QuestManager questManager;
    [Tooltip("UI/Crafting/RecipeRow.uxml: una fila de ingrediente")]
    [SerializeField] private VisualTreeAsset rowTemplate;

    private CraftingService service;
    private VisualElement panel;
    private Label header;
    private Label title;
    private VisualElement rows;
    private Button previous;
    private Button next;
    private int index;

    private void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        panel = root.Q<VisualElement>("RecipePanel");
        header = root.Q<Label>("RecipeHeader");
        title = root.Q<Label>("RecipeTitle");
        rows = root.Q<VisualElement>("RecipeRows");
        previous = root.Q<Button>("RecipePrevious");
        next = root.Q<Button>("RecipeNext");

        previous.clicked += ShowPrevious;
        next.clicked += ShowNext;
        panel.RegisterCallback<PointerEnterEvent>(HandlePointerEnter);
        panel.RegisterCallback<PointerLeaveEvent>(HandlePointerLeave);

        room.OnEntered += Open;
        room.OnExited += Close;

        Close();
    }

    private void OnDisable()
    {
        previous.clicked -= ShowPrevious;
        next.clicked -= ShowNext;
        panel.UnregisterCallback<PointerEnterEvent>(HandlePointerEnter);
        panel.UnregisterCallback<PointerLeaveEvent>(HandlePointerLeave);

        room.OnEntered -= Open;
        room.OnExited -= Close;
    }

    public void Bind(CraftingService craftingService)
    {
        service = craftingService;
        service.Pantry.OnChanged += Refresh;
        service.Cauldron.OnChanged += Refresh;
        service.PotionBrewed += HandlePotionBrewed;
    }

    private void OnDestroy()
    {
        if (service == null) return;

        service.Pantry.OnChanged -= Refresh;
        service.Cauldron.OnChanged -= Refresh;
        service.PotionBrewed -= HandlePotionBrewed;
    }

    private void Open()
    {
        if (questManager == null)
            questManager = FindFirstObjectByType<QuestManager>();

        index = 0;
        panel.style.display = DisplayStyle.Flex;
        Refresh();
    }

    private void Close()
    {
        panel.style.display = DisplayStyle.None;
        pointer.IsOverUI = false;
    }

    private void HandlePointerEnter(PointerEnterEvent evt) => pointer.IsOverUI = true;
    private void HandlePointerLeave(PointerLeaveEvent evt) => pointer.IsOverUI = false;

    private void HandlePotionBrewed(PotionData potion) => Refresh();

    private void ShowPrevious()
    {
        index--;
        Refresh();
    }

    private void ShowNext()
    {
        index++;
        Refresh();
    }

    private void Refresh()
    {
        if (service == null || questManager == null || !room.IsInside) return;

        // Pedidos pendientes y, una vez recibido el ingrediente especial, la poción del sueño pesado
        List<QuestData> pending = QuestRequirements.GetUncoveredQuests(questManager);
        List<PotionData> potions = new List<PotionData>();
        List<string> owners = new List<string>();

        foreach (QuestData quest in pending)
        {
            potions.Add(quest.Potion);
            owners.Add(quest.VillagerName);
        }

        PotionData sleepPotion = SleepPotionToBrew();
        if (sleepPotion != null)
        {
            potions.Add(sleepPotion);
            owners.Add(GameText.Pick("Para mí", "For me"));
        }

        rows.Clear();

        bool several = potions.Count > 1;
        previous.style.display = several ? DisplayStyle.Flex : DisplayStyle.None;
        next.style.display = several ? DisplayStyle.Flex : DisplayStyle.None;

        if (potions.Count == 0)
        {
            header.text = GameText.Pick("Pedidos", "Orders");
            title.text = GameText.Pick("No quedan pociones por preparar", "No potions left to brew");
            return;
        }

        index = (index % potions.Count + potions.Count) % potions.Count;

        string order = GameText.Pick("Pedido", "Order");
        header.text = several ? $"{order} {index + 1}/{potions.Count}" : order;
        if (!string.IsNullOrWhiteSpace(owners[index]))
            header.text += $" - {owners[index]}";

        title.text = potions[index].DisplayName;
        AddIngredients(potions[index]);
    }

    // La del sueño pesado no es un pedido: aparece cuando Ofelia ya tiene el ojo de leprechaun
    private static PotionData SleepPotionToBrew()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        GameDatabase database = GameDatabase.Instance;
        HomeStorage storage = HomeStorage.Instance;

        if (progress == null || database == null || storage == null) return null;
        if (!progress.SleepIngredientObtained || database.SleepPotion == null) return null;

        return storage.HasCraftedPotion(database.SleepPotion) ? null : database.SleepPotion;
    }

    private void AddIngredients(PotionData potion)
    {
        Dictionary<ItemKey, int> required = potion.GetRequirements();

        foreach (KeyValuePair<ItemKey, int> pair in required)
        {
            ItemKey key = pair.Key;
            int inCauldron = service.Cauldron.Count(key);
            int missing = pair.Value - inCauldron;
            string text = $"{key.DisplayName}  {inCauldron}/{pair.Value}";

            if (missing == 0)
                AddRow("[x]", text, "row--done", key);
            else if (missing < 0)
                AddRow("!", $"{text}  {GameText.Pick("(sobra)", "(too many)")}", "row--wrong", key);
            else if (service.Pantry.Count(key) > 0)
                AddRow("[ ]", text, null, key);
            else if (key.State == ItemState.Processed && service.Pantry.Count(ItemKey.Raw(key.Item)) > 0)
                AddRow("[ ]", $"{text}  {ProcessHint(key.Item.Table)}", null, key);
            else
                AddRow("[ ]", $"{text}  (0)", "row--missing", key);
        }

        // Lo que está en el caldero y esta receta no lleva
        foreach (KeyValuePair<ItemKey, int> pair in service.Cauldron.Contents)
        {
            if (!required.ContainsKey(pair.Key))
                AddRow("!", $"{pair.Key.DisplayName}  {GameText.Pick("no va", "doesn't belong")}", "row--wrong", pair.Key);
        }
    }

    private static string ProcessHint(TableType table) => table == TableType.Mortar
        ? GameText.Pick("(moler)", "(grind)")
        : GameText.Pick("(cortar)", "(chop)");

    private void AddRow(string mark, string text, string modifier, ItemKey key)
    {
        VisualElement row = rowTemplate.Instantiate().Q<VisualElement>("RecipeRow");
        if (modifier != null) row.AddToClassList(modifier);

        row.Q<Label>("RowMark").text = mark;
        row.Q<Label>("RowText").text = text;

        Sprite icon = key.Item != null ? key.Item.GetIcon(key.State) ?? key.Item.GetIcon(ItemState.Raw) : null;
        if (icon != null)
        {
            Image image = new Image { sprite = icon, scaleMode = ScaleMode.ScaleToFit };
            image.style.width = 28;
            image.style.height = 28;
            image.style.flexShrink = 0;
            image.style.marginRight = 6;
            row.Insert(1, image);
        }

        rows.Add(row);
    }
}
