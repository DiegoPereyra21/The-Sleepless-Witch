using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Mailbox : Interactable
{
    private const string SaveKey = "Mailbox_Data";

    [SerializeField] private QuestManager questManager;
    [SerializeField] private float interactRadius = 2f;

    private List<QuestData> pendingLetters = new List<QuestData>();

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

    // Paquetes que corresponden a algún pedido activo
    public int DeliverableCount => FindDeliverable().Count;

    public int RemainingCount
    {
        get
        {
            if (GameProgressManager.Instance.SleepIngredientObtained) return 0;

            int currentDay = GameProgressManager.Instance.CurrentDay;
            int count = 0;
            foreach (QuestData letter in pendingLetters)
                if (letter.AvailableDay <= currentDay) count++;
            return count;
        }
    }

    private void Awake() => Load();

    protected override void OnEnable()
    {
        base.OnEnable();
        GameProgressManager.Instance.OnNightStarted += DiscardExpiredLetters;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        GameProgressManager.Instance.OnNightStarted -= DiscardExpiredLetters;
    }

    private void DiscardExpiredLetters()
    {
        int currentDay = GameProgressManager.Instance.CurrentDay;
        int before = pendingLetters.Count;
        pendingLetters.RemoveAll(letter => letter.AvailableDay < currentDay);
        if (pendingLetters.Count != before) Save();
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

        // Cartas que ya están activas (tomadas en una sesión anterior) no tienen que seguir bloqueando la lista
        pendingLetters.RemoveAll(q => questManager.IsQuestActive(q));

        int currentDay = GameProgressManager.Instance.CurrentDay;
        QuestData letter = pendingLetters.Find(q => q.AvailableDay <= currentDay);

        if (letter == null)
        {
            DialogueUI.Instance.ShowMessage("Ofelia", HomeStorage.Instance.Packages.Count > 0
                ? "No hay cartas, y ningún paquete mío coincide con un pedido."
                : "No tengo más cartas por ahora.");
            return;
        }

        if (questManager.AddQuest(letter))
        {
            pendingLetters.Remove(letter);
            Save();
        }
        else
        {
            DialogueUI.Instance.ShowMessage("Ofelia", "Ya tengo demasiados pedidos, no puedo aceptar más por ahora.");
        }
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

        SaveData data = new SaveData();
        foreach (QuestData letter in pendingLetters)
            data.letterIds.Add(letter.Id);

        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private void Load()
    {
        if (TutorialModeFlag.IsActive || !PlayerPrefs.HasKey(SaveKey))
        {
            pendingLetters = BuildCatalog();
            return;
        }

        SaveData data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
        pendingLetters = new List<QuestData>();
        List<QuestData> catalog = BuildCatalog();
        foreach (string id in data.letterIds)
        {
            QuestData letter = catalog.Find(q => q.Id == id);
            if (letter != null) pendingLetters.Add(letter);
        }
    }

    [System.Serializable]
    private class SaveData
    {
        public List<string> letterIds = new List<string>();
    }
}