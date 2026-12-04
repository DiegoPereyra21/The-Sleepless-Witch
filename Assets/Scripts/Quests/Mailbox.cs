using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Mailbox : Interactable
{
    private const string SaveKey = "Mailbox_Data";
    private const int SaveVersion = 1;

    // Cartas que el buzón guarda sin leer; las que se dejan sin decidir se acumulan hasta este tope
    public const int MaxStoredLetters = 6;

    [SerializeField] private QuestManager questManager;
    [SerializeField] private float interactRadius = 2f;

    // Cartas en el buzón, de la más antigua a la más nueva
    private List<QuestData> inbox = new List<QuestData>();

    // Pedidos ya aceptados o rechazados: no vuelven a llegar
    private readonly HashSet<string> resolvedIds = new HashSet<string>();

    // El catálogo sale del GameDatabase: partida y tutorial usan cada una sus propias quests, ordenadas por día
    private static List<QuestData> BuildCatalog()
    {
        List<QuestData> catalog = new List<QuestData>();
        GameDatabase database = GameDatabase.Instance;
        if (database == null) return catalog;

        foreach (QuestData quest in database.Quests)
            if (quest != null && quest.TutorialOnly == TutorialModeFlag.IsActive)
                catalog.Add(quest);

        return catalog.OrderBy(q => q.AvailableDay).ToList();
    }

    public event System.Action OnDelivered;

    // El tutorial deja entrar las cartas de a una: si hay filtro, solo pasan las que lo cumplen
    public System.Func<QuestData, bool> LetterGate;

    // Paquetes que corresponden a algún pedido activo
    public int DeliverableCount => FindDeliverable().Count;

    public IReadOnlyList<QuestData> Letters => inbox;

    public int RemainingCount => GameProgressManager.Instance.SleepIngredientObtained ? 0 : inbox.Count;

    private void Awake() => Load();

    private void Start() => ReceiveNewLetters();

    protected override void OnEnable()
    {
        base.OnEnable();
        GameProgressManager.Instance.OnNightStarted += ReceiveNewLetters;
        GameProgressManager.Instance.OnDayStarted += ReceiveNewLetters;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        GameProgressManager.Instance.OnNightStarted -= ReceiveNewLetters;
        GameProgressManager.Instance.OnDayStarted -= ReceiveNewLetters;
    }

    // Cada día llegan los pedidos que ya corresponden, hasta llenar el buzón
    private void ReceiveNewLetters()
    {
        int currentDay = GameProgressManager.Instance.CurrentDay;
        bool changed = false;

        foreach (QuestData quest in BuildCatalog())
        {
            if (inbox.Count >= MaxStoredLetters) break;
            if (quest.AvailableDay > currentDay || resolvedIds.Contains(quest.Id) || inbox.Contains(quest)) continue;
            if (LetterGate != null && !LetterGate(quest)) continue;
            if (quest.Requires != null && !questManager.HasCompleted(quest.Requires)) continue;

            inbox.Add(quest);
            changed = true;
        }

        if (changed) Save();
    }

    public void RefreshLetters() => ReceiveNewLetters();

    public bool CanAcceptLetter => !questManager.IsAtCapacity();

    // Acepta el pedido: pasa a las misiones activas y no vuelve a aparecer
    public bool AcceptLetter(QuestData letter)
    {
        if (!inbox.Contains(letter) || !questManager.AddQuest(letter)) return false;

        inbox.Remove(letter);
        resolvedIds.Add(letter.Id);
        Save();
        questManager.Save();
        return true;
    }

    // Rechazado: se descarta y no vuelve a aparecer
    public void RejectLetter(QuestData letter)
    {
        if (!inbox.Remove(letter)) return;

        resolvedIds.Add(letter.Id);
        Save();
    }

    public override string Prompt
    {
        get
        {
            int count = DeliverableCount;
            if (count == 0) return Localized("Revisar el buzón", "Check the mailbox");

            return count == 1
                ? Localized("Dejar el paquete", "Send the parcel")
                : Localized($"Dejar {count} paquetes", $"Send {count} parcels");
        }
    }

    public override bool IsInRange(Vector3 playerPosition) => IsWithin(playerPosition, interactRadius);

    // Primero se dejan los paquetes; sin nada para dejar, se leen las cartas
    public override void Interact(PlayerInteractor player)
    {
        List<QuestData> deliverable = FindDeliverable();
        if (deliverable.Count > 0)
        {
            Deliver(deliverable);
            return;
        }

        if (GameProgressManager.Instance.SleepIngredientObtained)
        {
            DialogueUI.Instance.ShowMessage("Ofelia", "Ya no tengo cabeza para más pedidos. Ahora solo importa la poción de sueño profundo.");
            return;
        }

        ReceiveNewLetters();

        if (inbox.Count == 0)
        {
            DialogueUI.Instance.ShowMessage("Ofelia", HomeStorage.Instance.Packages.Count > 0
                ? "No hay cartas, y ningún paquete mío coincide con un pedido."
                : "No tengo más cartas por ahora.");
            return;
        }

        if (OrderScreenUI.Instance == null)
        {
            Debug.LogWarning("[Mailbox] Falta OrderScreenUI en la escena.");
            return;
        }

        OrderScreenUI.Instance.Open(this);
    }

    private List<QuestData> FindDeliverable()
    {
        List<QuestData> result = new List<QuestData>();
        List<PotionData> parcels = new List<PotionData>(HomeStorage.Instance.Packages);

        foreach (QuestData quest in questManager.ActiveQuests)
        {
            if (quest == null || questManager.PendingDeliveries.Contains(quest)) continue;
            if (parcels.Remove(quest.Potion)) result.Add(quest);
        }

        return result;
    }

    // La paga llega al despertar
    private void Deliver(List<QuestData> quests)
    {
        foreach (QuestData quest in quests)
        {
            HomeStorage.Instance.RemovePackage(quest.Potion);
            questManager.MarkPendingDelivery(quest);
        }

        GameSaveSystem.SaveAll(questManager);

        DialogueUI.Instance.ShowMessage("Ofelia", quests.Count == 1
            ? "Dejé el paquete en el buzón. La paga llega cuando duerma."
            : $"Dejé {quests.Count} paquetes en el buzón. La paga llega cuando duerma.");

        OnDelivered?.Invoke();
    }

    private void Save()
    {
        if (TutorialModeFlag.IsActive) return;

        SaveData data = new SaveData { version = SaveVersion };
        foreach (QuestData letter in inbox)
            data.inboxIds.Add(letter.Id);
        data.resolvedIds.AddRange(resolvedIds);

        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private void Load()
    {
        inbox = new List<QuestData>();
        resolvedIds.Clear();

        if (TutorialModeFlag.IsActive || !PlayerPrefs.HasKey(SaveKey)) return;

        SaveData data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
        List<QuestData> catalog = BuildCatalog();

        // Guardado anterior: guardaba las cartas sin tomar; todo lo que falta ya se había aceptado
        if (data.version < SaveVersion)
        {
            foreach (QuestData quest in catalog)
                if (!data.letterIds.Contains(quest.Id)) resolvedIds.Add(quest.Id);
            return;
        }

        resolvedIds.UnionWith(data.resolvedIds);
        foreach (string id in data.inboxIds)
        {
            QuestData letter = catalog.Find(q => q.Id == id);
            if (letter != null && !resolvedIds.Contains(id)) inbox.Add(letter);
        }
    }

    [System.Serializable]
    private class SaveData
    {
        public int version;
        public List<string> letterIds = new List<string>(); // formato anterior
        public List<string> inboxIds = new List<string>();
        public List<string> resolvedIds = new List<string>();
    }
}
