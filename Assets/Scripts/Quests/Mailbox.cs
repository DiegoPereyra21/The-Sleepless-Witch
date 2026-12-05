using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class Mailbox : Interactable
{
    private const string SaveKey = "Mailbox_Data";
    private const int SaveVersion = 2;

    // Tutorial: cartas que el buzón guarda sin leer, hasta este tope
    public const int MaxStoredLetters = 6;

    // Partida: cada día llega una carta por carril (el primer día, solo los dos primeros)
    public const int LaneCount = 3;
    private const int FirstDayLanes = 2;

    [SerializeField] private QuestManager questManager;
    [SerializeField] private float interactRadius = 2f;

    // Cartas en el buzón, de la más antigua a la más nueva
    private List<QuestData> inbox = new List<QuestData>();

    // Pedidos ya aceptados o rechazados: no vuelven a llegar
    private readonly HashSet<string> resolvedIds = new HashSet<string>();

    // Carriles: última carta que llegó por cada uno y último día ya repartido
    private string[] laneQuestIds = new string[LaneCount];
    private int dealtDay;
    private int seed;

    // Cartas sin pedido (una historia que se cortó o que terminó): se leen y se guardan
    public readonly struct StoryNote
    {
        public readonly QuestData Quest;
        public readonly bool Ending;

        public StoryNote(QuestData quest, bool ending)
        {
            Quest = quest;
            Ending = ending;
        }

        public string Text => Ending ? Quest.EndingLetter : Quest.BrokenLetter;
        public string SaveId => (Ending ? "fin:" : "corte:") + Quest.Id;
    }

    private readonly List<StoryNote> notes = new List<StoryNote>();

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
    public IReadOnlyList<StoryNote> Notes => notes;
    public bool HasMail => inbox.Count > 0 || notes.Count > 0;

    // El ingrediente especial ya pagado espera en el buzón hasta que Ofelia lo recoja
    public bool HasSleepParcel => GameProgressManager.Instance.SleepIngredientPending;

    public int RemainingCount => GameProgressManager.Instance.SleepIngredientObtained ? notes.Count : inbox.Count + notes.Count;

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

    private void ReceiveNewLetters()
    {
        if (TutorialModeFlag.IsActive) ReceiveTutorialLetters();
        else DealDailyLetters();
    }

    // Partida: al empezar cada día llega una carta por carril. Si la historia del carril sigue
    // (la misión anterior se entregó antes de dormir) llega la siguiente; si no, arranca otra
    // historia de ese carril que alcance a terminarse, y si no hay, una carta suelta
    private void DealDailyLetters()
    {
        int day = GameProgressManager.Instance.CurrentDay;
        if (day <= dealtDay) return;

        // Lo que no se contestó ayer se pierde
        foreach (QuestData letter in inbox)
            resolvedIds.Add(letter.Id);
        inbox.Clear();

        if (seed == 0) seed = Random.Range(1, int.MaxValue);
        System.Random random = new System.Random(seed + day * 7919);

        List<QuestData> catalog = BuildCatalog();
        // Como la paga es inmediata, el último día también llegan pedidos: sirven para juntar el oro justo.
        // Las historias tienen que alcanzar a terminarse dentro de la partida
        int lanes = day == 1 ? FirstDayLanes : LaneCount;
        int daysLeft = GameProgressManager.TotalDays - day + 1;

        for (int lane = 0; lane < LaneCount; lane++)
        {
            QuestData next = null;
            QuestData previous = catalog.Find(q => q.Id == laneQuestIds[lane]);

            if (lane < lanes && previous != null && questManager.HasCompleted(previous))
                next = catalog.Find(q => q.Requires == previous && IsUnused(q));

            AddStoryNote(previous, next, catalog);

            if (lane < lanes)
            {
                if (next == null)
                    next = PickStoryStart(catalog, lane + 1, day, daysLeft, random);

                if (next == null)
                    next = PickRandom(catalog.Where(q => q.IsStandalone && q.AvailableDay <= day && IsUnused(q)).ToList(), random);
            }

            laneQuestIds[lane] = next != null ? next.Id : "";
            if (next != null) inbox.Add(next);
        }

        dealtDay = day;
        Save();
    }

    // La historia del carril se cortó (la carta de ayer no se entregó) o terminó (no hay misión siguiente)
    private void AddStoryNote(QuestData previous, QuestData next, List<QuestData> catalog)
    {
        if (previous == null || previous.IsStandalone || next != null) return;

        bool completed = questManager.HasCompleted(previous);
        if (completed && previous.HasEndingLetter && !catalog.Any(q => q.Requires == previous))
            notes.Add(new StoryNote(previous, true));
        else if (!completed && previous.HasBrokenLetter)
            notes.Add(new StoryNote(previous, false));
    }

    // Se leyó: no vuelve a salir
    public void ReadNote(StoryNote note)
    {
        int index = notes.FindIndex(n => n.SaveId == note.SaveId);
        if (index < 0) return;

        notes.RemoveAt(index);
        Save();
    }

    // Primeras misiones del carril que ya pueden salir y llegan a terminarse; entre las más tempranas, una al azar
    private QuestData PickStoryStart(List<QuestData> catalog, int lane, int day, int daysLeft, System.Random random)
    {
        List<QuestData> fitting = catalog
            .Where(q => q.Lane > 0 && q.Requires == null && q.AvailableDay <= day && IsUnused(q))
            .Where(q => StoryLength(q, catalog) <= daysLeft)
            .ToList();

        // Primero las historias de este carril; si no queda ninguna, cualquier otra que todavía no salió
        List<QuestData> starts = fitting.Where(q => q.Lane == lane).ToList();
        if (starts.Count == 0) starts = fitting;

        if (starts.Count == 0) return null;

        int earliest = starts.Min(q => q.AvailableDay);
        return PickRandom(starts.Where(q => q.AvailableDay == earliest).ToList(), random);
    }

    private static int StoryLength(QuestData first, List<QuestData> catalog)
    {
        int length = 0;
        for (QuestData step = first; step != null && length < 32; step = catalog.Find(q => q.Requires == step))
            length++;
        return length;
    }

    private bool IsUnused(QuestData quest) =>
        !resolvedIds.Contains(quest.Id) && !inbox.Contains(quest) && !laneQuestIds.Contains(quest.Id);

    private static QuestData PickRandom(List<QuestData> options, System.Random random) =>
        options.Count == 0 ? null : options[random.Next(options.Count)];

    // Tutorial: llegan los pedidos que ya corresponden, hasta llenar el buzón
    private void ReceiveTutorialLetters()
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
            if (HasSleepParcel) return Localized("Recoger el paquete de Faelim", "Pick up Faelim's parcel");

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
        if (HasSleepParcel)
        {
            CollectSleepParcel();
            return;
        }

        List<QuestData> deliverable = FindDeliverable();
        if (deliverable.Count > 0)
        {
            Deliver(deliverable);
            return;
        }

        ReceiveNewLetters();

        // Con el ingrediente especial ya no se toman pedidos, pero las cartas de las historias se pueden leer igual
        if (GameProgressManager.Instance.SleepIngredientObtained && inbox.Count > 0)
        {
            foreach (QuestData letter in inbox) resolvedIds.Add(letter.Id);
            inbox.Clear();
            Save();
        }

        if (!HasMail)
        {
            string message;
            if (GameProgressManager.Instance.SleepIngredientObtained)
                message = "Ya no tengo cabeza para más pedidos. Ahora solo importa la poción del sueño pesado.";
            else
                message = HomeStorage.Instance.Packages.Count > 0
                    ? "No hay cartas, y ningún paquete mío coincide con un pedido."
                    : "No tengo más cartas por ahora.";

            DialogueUI.Instance.ShowMessage("Ofelia", message);
            return;
        }

        if (OrderScreenUI.Instance == null)
        {
            Debug.LogWarning("[Mailbox] Falta OrderScreenUI en la escena.");
            return;
        }

        OrderScreenUI.Instance.Open(this);
    }

    private void CollectSleepParcel()
    {
        PlayerInventory inventory = FindFirstObjectByType<PlayerInventory>();
        ItemData ingredient = GameDatabase.Instance.SleepIngredient;

        if (inventory == null || ingredient == null) return;

        if (!inventory.TryAdd(ingredient))
        {
            DialogueUI.Instance.ShowMessage("Ofelia", GameText.Pick(
                "Tengo el canasto lleno, no puedo llevarme el paquete todavía.",
                "My basket is full, I can't take the parcel yet."));
            return;
        }

        BasketDisplay basket = FindFirstObjectByType<BasketDisplay>();
        if (basket != null) basket.Drop(ingredient, transform.position + Vector3.up * 1.5f);

        GameProgressManager.Instance.MarkSleepIngredientCollected();
        GameProgressManager.Instance.Save();

        DialogueUI.Instance.ShowMessage("Ofelia", GameText.Pick(
            "Faelim dejó el paquete en el buzón. ¡El ojo de leprechaun! Ahora a preparar la poción del sueño pesado.",
            "Faelim left the parcel in the mailbox. The leprechaun's eye! Now to brew the deep sleep potion."));
    }

    private List<QuestData> FindDeliverable()
    {
        List<QuestData> result = new List<QuestData>();
        List<PotionData> parcels = new List<PotionData>(HomeStorage.Instance.Packages);

        foreach (QuestData quest in questManager.ActiveQuests)
        {
            if (quest == null || questManager.DeliveredQuests.Contains(quest)) continue;
            if (parcels.Remove(quest.Potion)) result.Add(quest);
        }

        return result;
    }

    // La paga se cobra en el momento
    private void Deliver(List<QuestData> quests)
    {
        foreach (QuestData quest in quests)
        {
            HomeStorage.Instance.RemovePackage(quest.Potion);
            questManager.MarkDelivered(quest);
        }

        GameSaveSystem.SaveAll(questManager);

        int reward = 0;
        foreach (QuestData quest in quests) reward += quest.MoneyReward;

        DialogueUI.Instance.ShowMessage("Ofelia", quests.Count == 1
            ? $"Dejé el paquete en el buzón. Cobré {reward} de oro."
            : $"Dejé {quests.Count} paquetes en el buzón. Cobré {reward} de oro.");

        OnDelivered?.Invoke();
    }

    private void Save()
    {
        if (TutorialModeFlag.IsActive) return;

        SaveData data = new SaveData { version = SaveVersion };
        foreach (QuestData letter in inbox)
            data.inboxIds.Add(letter.Id);
        data.resolvedIds.AddRange(resolvedIds);
        data.laneQuestIds.AddRange(laneQuestIds);
        data.dealtDay = dealtDay;
        foreach (StoryNote note in notes)
            data.noteIds.Add(note.SaveId);
        data.seed = seed;

        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
    }

    private void Load()
    {
        inbox = new List<QuestData>();
        resolvedIds.Clear();
        laneQuestIds = new string[LaneCount];
        dealtDay = 0;
        seed = 0;
        notes.Clear();

        if (TutorialModeFlag.IsActive || !PlayerPrefs.HasKey(SaveKey)) return;

        SaveData data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
        List<QuestData> catalog = BuildCatalog();

        // Primer formato: guardaba las cartas sin tomar; todo lo que falta ya se había aceptado
        if (data.version < 1)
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

        // Antes de los carriles no había reparto diario: el día actual se reparte de nuevo
        if (data.version < 2) return;

        dealtDay = data.dealtDay;
        seed = data.seed;
        for (int i = 0; i < LaneCount && i < data.laneQuestIds.Count; i++)
            laneQuestIds[i] = data.laneQuestIds[i];

        foreach (string noteId in data.noteIds)
        {
            int colon = noteId.IndexOf(':');
            if (colon < 0) continue;

            QuestData quest = catalog.Find(q => q.Id == noteId.Substring(colon + 1));
            if (quest != null) notes.Add(new StoryNote(quest, noteId.StartsWith("fin:")));
        }
    }

    [System.Serializable]
    private class SaveData
    {
        public int version;
        public List<string> letterIds = new List<string>(); // formato anterior
        public List<string> inboxIds = new List<string>();
        public List<string> resolvedIds = new List<string>();
        public List<string> laneQuestIds = new List<string>();
        public int dealtDay;
        public List<string> noteIds = new List<string>();
        public int seed;
    }
}
