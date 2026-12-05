using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Lista de pedidos activos (hasta QuestManager.MaxActiveQuests). Se abre y se cierra con J.
[RequireComponent(typeof(UIDocument))]
public class ActiveOrdersUI : MonoBehaviour
{
    private static bool noteDismissed;

    private QuestManager questManager;
    [Tooltip("UI/HUD/ActiveOrders.uxml: de acá sale cada tarjeta")]
    [SerializeField] private VisualTreeAsset orderTemplate;

    public static ActiveOrdersUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.isOpen;

    private readonly GamePauseScope pauseScope = new GamePauseScope();

    private VisualElement overlay;
    private VisualElement orderList;
    private Label screenTitle;
    private VisualElement initialNote;
    private VisualElement deletePopup;
    private Button confirmDeleteButton;
    private Button cancelDeleteButton;
    private Button dismissNoteButton;

    private QuestData questToDelete;
    private bool isOpen;

    private void OnEnable()
    {
        Instance = this;

        if (questManager == null) questManager = FindFirstObjectByType<QuestManager>();

        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        overlay = root.Q<VisualElement>("OrdersScreen");
        orderList = root.Q<VisualElement>("OrderList");
        screenTitle = root.Q<Label>("ScreenTitle");
        initialNote = root.Q<VisualElement>("InitialNote");
        deletePopup = root.Q<VisualElement>("DeleteOrderPopup");
        confirmDeleteButton = root.Q<Button>("ConfirmDeleteButton");
        cancelDeleteButton = root.Q<Button>("CancelDeleteButton");
        dismissNoteButton = root.Q<Button>("DismissInitialNoteButton");

        root.Q<Label>("InitialNoteText").text = GameText.Pick(
            $"¡Solo puedes tener {QuestManager.MaxActiveQuests} pedidos activos a la vez!",
            $"You can only have {QuestManager.MaxActiveQuests} active orders at a time!");

        confirmDeleteButton.clicked += ConfirmDelete;
        cancelDeleteButton.clicked += HideDeletePopup;
        dismissNoteButton.clicked += DismissNote;
        questManager.OnQuestsChanged += OnQuestsChanged;

        overlay.style.display = DisplayStyle.None;
        isOpen = false;
    }

    private void OnDisable()
    {
        if (isOpen) Close();

        confirmDeleteButton.clicked -= ConfirmDelete;
        cancelDeleteButton.clicked -= HideDeletePopup;
        dismissNoteButton.clicked -= DismissNote;
        if (questManager != null) questManager.OnQuestsChanged -= OnQuestsChanged;
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.jKey.wasPressedThisFrame) return;

        // Con una carta abierta encima, J no hace nada: primero se cierra la carta
        if (isOpen && OrderScreenUI.IsOpen) return;

        if (isOpen) Close();
        else if (Time.timeScale > 0f && !OrderScreenUI.IsOpen) Open();
    }

    public static bool CloseIfOpen()
    {
        if (!IsOpen) return false;
        Instance.Close();
        return true;
    }

    public void Open()
    {
        if (isOpen) return;

        isOpen = true;
        HideDeletePopup();
        initialNote.style.display = noteDismissed ? DisplayStyle.None : DisplayStyle.Flex;
        Refresh();
        overlay.style.display = DisplayStyle.Flex;
        pauseScope.Begin();
    }

    public void Close()
    {
        if (!isOpen) return;

        OrderScreenUI.CloseReadOnly();

        isOpen = false;
        HideDeletePopup();
        overlay.style.display = DisplayStyle.None;
        pauseScope.End();
    }

    private void OnQuestsChanged()
    {
        if (isOpen) Refresh();
    }

    private void Refresh()
    {
        orderList.Clear();

        int count = 0;
        foreach (QuestData quest in questManager.ActiveQuests)
        {
            if (quest == null) continue;

            orderList.Add(BuildCard(quest));
            count++;
        }

        screenTitle.text = GameText.Pick("Pedidos", "Orders") + $" ({count}/{QuestManager.MaxActiveQuests})";

        if (count > 0) return;

        Label empty = new Label(GameText.Pick(
            "No tienes pedidos activos. Revisa el buzón.",
            "You have no active orders. Check the mailbox."));
        empty.style.fontSize = 40;
        empty.style.color = new Color(1f, 0.93f, 0.78f);
        empty.style.unityTextAlign = TextAnchor.MiddleCenter;
        empty.style.marginTop = 60;
        orderList.Add(empty);
    }

    private VisualElement BuildCard(QuestData quest)
    {
        VisualElement card = orderTemplate.Instantiate().Q<VisualElement>("OrderCard_01");
        card.RemoveFromHierarchy();

        bool delivered = questManager.DeliveredQuests.Contains(quest);
        string summary = BuildSummary(quest, delivered);
        string recipe = BuildRecipe(quest);

        Label title = card.Q<Label>("OrderTitle");
        Label description = card.Q<Label>("OrderDescription");
        title.text = quest.MissionName;
        description.text = summary;

        card.Q<Label>("GoldAmount").text = quest.MoneyReward.ToString();
        ClientData.ApplyPortrait(card.Q<VisualElement>("ClientPortrait"), quest.Client);

        // La receta abre el grimorio en la hoja de la poción; si no tiene hoja, alterna con el resumen del pedido
        Button recipeButton = card.Q<Button>("OpenRecipeButton");
        recipeButton.text = GameText.Pick("Receta", "Recipe");
        recipeButton.SetEnabled(!string.IsNullOrEmpty(recipe));
        bool showingRecipe = false;
        recipeButton.clicked += () =>
        {
            if (OpenGrimoirePage(quest)) return;

            showingRecipe = !showingRecipe;
            description.text = showingRecipe ? recipe : summary;
            recipeButton.text = showingRecipe ? GameText.Pick("Pedido", "Order") : GameText.Pick("Receta", "Recipe");
        };

        // Tocar la tarjeta abre la carta del pedido
        card.RegisterCallback<ClickEvent>(evt =>
        {
            if (evt.target is VisualElement target && (target is Button || target.GetFirstAncestorOfType<Button>() != null)) return;
            OpenLetter(quest);
        });

        // Lo ya dejado en el buzón no se puede descartar
        Button removeButton = card.Q<Button>("RemoveOrderButton");
        removeButton.style.display = delivered ? DisplayStyle.None : DisplayStyle.Flex;
        removeButton.clicked += () => ShowDeletePopup(quest);

        return card;
    }

    // La carta se ve encima de la lista: esta se esconde y vuelve al cerrarla
    private void OpenLetter(QuestData quest)
    {
        if (OrderScreenUI.Instance == null) return;

        overlay.style.display = DisplayStyle.None;
        OrderScreenUI.Instance.ShowLetter(quest, () =>
        {
            if (isOpen) overlay.style.display = DisplayStyle.Flex;
        });
    }

    private bool OpenGrimoirePage(QuestData quest)
    {
        GrimoireController grimoire = GrimoireController.Instance;
        if (grimoire == null || quest.Potion == null) return false;

        // El libro pausa por su cuenta: primero se suelta la pausa de la lista
        Close();
        if (grimoire.OpenAtPotion(quest.Potion)) return true;

        Open();
        return false;
    }

    private string BuildSummary(QuestData quest, bool delivered)
    {
        string potion = quest.Potion != null ? quest.Potion.DisplayName : "";
        string text = string.IsNullOrEmpty(quest.ClientName)
            ? potion
            : GameText.Pick($"Para {quest.ClientName}: {potion}", $"For {quest.ClientName}: {potion}");

        // La descripción de la misión reemplaza al estado; lo entregado avisa que ya se cobró
        string status;
        if (delivered)
            status = GameText.Pick($"Entregado: cobraste {quest.MoneyReward} de oro", $"Delivered: you earned {quest.MoneyReward} gold");
        else if (quest.HasSummary)
            status = quest.Summary;
        else if (QuestRequirements.GetUncoveredQuests(questManager).Contains(quest))
            status = GameText.Pick("Falta prepararlo", "Still to brew");
        else
            status = GameText.Pick("Poción lista", "Potion ready");

        return $"{text}\n{status}";
    }

    private static string BuildRecipe(QuestData quest)
    {
        if (quest.Potion == null) return "";

        List<string> lines = new List<string>();
        foreach (PotionIngredient ingredient in quest.Potion.Ingredients)
        {
            if (ingredient != null && ingredient.Item != null)
                lines.Add($"{ingredient.Amount} x {ingredient.Key.DisplayName}");
        }

        return string.Join("\n", lines);
    }

    private void ShowDeletePopup(QuestData quest)
    {
        questToDelete = quest;
        deletePopup.style.display = DisplayStyle.Flex;
    }

    private void HideDeletePopup()
    {
        questToDelete = null;
        deletePopup.style.display = DisplayStyle.None;
    }

    private void ConfirmDelete()
    {
        QuestData quest = questToDelete;
        HideDeletePopup();

        if (quest != null && questManager.AbandonQuest(quest))
            questManager.Save();
    }

    private void DismissNote()
    {
        noteDismissed = true;
        initialNote.style.display = DisplayStyle.None;
    }
}
