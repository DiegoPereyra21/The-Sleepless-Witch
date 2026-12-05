using System;
using System.Collections.Generic;
using UnityEngine;

public class QuestManager : MonoBehaviour
{
    private const string SaveKey = "QuestManager_Data";

    [SerializeField] private List<QuestData> activeQuests = new List<QuestData>();

    public event Action OnQuestsChanged;

    public IReadOnlyList<QuestData> ActiveQuests => activeQuests;

    // Pedidos ya entregados: se pagaron en el momento y siguen en la lista hasta que se duerme
    private readonly List<QuestData> deliveredQuests = new List<QuestData>();
    public IReadOnlyList<QuestData> DeliveredQuests => deliveredQuests;
    public const int MaxActiveQuests = 3;

    // Quests ya entregadas: algunas cartas esperan a que otra se haya entregado
    private readonly HashSet<string> completedIds = new HashSet<string>();

    public bool HasCompleted(QuestData quest) => quest != null && completedIds.Contains(quest.Id);

    public bool IsQuestActive(QuestData quest) => activeQuests.Contains(quest);
    public bool IsAtCapacity() => activeQuests.Count >= MaxActiveQuests;

    private void Awake()
    {
        Load();
    }


    public bool AddQuest(QuestData quest)
    {
        if (activeQuests.Contains(quest)) return false;
        if (activeQuests.Count >= MaxActiveQuests) return false;

        activeQuests.Add(quest);
        OnQuestsChanged?.Invoke();
        return true;
    }

    // El paquete llegó al buzón: la paga se cobra ahora
    public void MarkDelivered(QuestData quest)
    {
        if (deliveredQuests.Contains(quest)) return;
        deliveredQuests.Add(quest);
        GameProgressManager.Instance.AddMoney(quest.MoneyReward);
        OnQuestsChanged?.Invoke();
    }

    // Al dormir los pedidos entregados se dan por cumplidos (ya están pagos)
    public void CompleteDelivered()
    {
        foreach (QuestData quest in deliveredQuests)
            CompleteQuest(quest);

        deliveredQuests.Clear();
    }

    // El jugador desiste de un pedido activo; no vuelve a aparecer en el buzón
    public bool AbandonQuest(QuestData quest)
    {
        if (!activeQuests.Contains(quest) || deliveredQuests.Contains(quest)) return false;

        activeQuests.Remove(quest);
        OnQuestsChanged?.Invoke();
        return true;
    }

    public void CompleteQuest(QuestData quest)
    {
        if (quest != null) completedIds.Add(quest.Id);
        activeQuests.Remove(quest);
        OnQuestsChanged?.Invoke();
    }

    public void Save()
    {
        if (TutorialModeFlag.IsActive) return;

        SaveData data = new SaveData();

        foreach (QuestData quest in activeQuests)
            data.questIds.Add(quest.Id);

        foreach (QuestData quest in deliveredQuests)
            data.pendingDeliveryIds.Add(quest.Id);

        data.paidOnDelivery = true;
        data.completedIds.AddRange(completedIds);

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();

        Debug.Log($"[QuestManager] Guardado: {json}");
    }

    public void Load()
    {
        activeQuests.Clear();
        deliveredQuests.Clear();
        completedIds.Clear();

        if (TutorialModeFlag.IsActive)
        {
            Debug.Log("[QuestManager] Modo tutorial: arranca sin misiones guardadas.");
            return;
        }

        if (!PlayerPrefs.HasKey(SaveKey))
        {
            Debug.Log("[QuestManager] No hay datos guardados, arranca sin misiones activas.");
            return;
        }

        string json = PlayerPrefs.GetString(SaveKey);
        SaveData data = JsonUtility.FromJson<SaveData>(json);
        GameDatabase database = GameDatabase.Instance;

        foreach (string id in data.questIds)
        {
            QuestData quest = database.FindQuest(id);
            if (quest != null)
                activeQuests.Add(quest);
        }

        if (data.completedIds != null)
            completedIds.UnionWith(data.completedIds);

        bool migrated = false;
        foreach (string id in data.pendingDeliveryIds)
        {
            QuestData quest = database.FindQuest(id);
            if (quest == null) continue;

            deliveredQuests.Add(quest);
            // Las partidas viejas cobraban recién al dormir: lo entregado sin cobrar se paga ahora
            if (!data.paidOnDelivery && GameProgressManager.Instance != null)
            {
                GameProgressManager.Instance.AddMoney(quest.MoneyReward);
                migrated = true;
            }
        }

        // Se guarda ya, o cada carga volvería a pagar lo mismo
        if (migrated)
        {
            GameProgressManager.Instance.Save();
            Save();
        }

        OnQuestsChanged?.Invoke();
        Debug.Log($"[QuestManager] Cargado: {json}");
    }

    [Serializable]
    private class SaveData
    {
        public List<string> questIds = new List<string>();
        public List<string> pendingDeliveryIds = new List<string>();
        public List<string> completedIds = new List<string>();
        public bool paidOnDelivery;
    }

    // Con el ojo de leprechaun lo único que importa es la poción del sueño:
    // los pedidos que todavía no se prepararon se descartan. Los ya hechos o empaquetados se entregan igual
    public void DropUnfinishedQuests()
    {
        List<QuestData> unfinished = QuestRequirements.GetUncoveredQuests(this);
        if (unfinished.Count == 0) return;

        foreach (QuestData quest in unfinished)
            activeQuests.Remove(quest);

        OnQuestsChanged?.Invoke();
    }

    public void ClearAllActiveQuests()
    {
        if (activeQuests.Count == 0) return;
        activeQuests.Clear();
        OnQuestsChanged?.Invoke();
    }
}
