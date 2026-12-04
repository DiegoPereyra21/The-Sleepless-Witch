using System;
using System.Collections.Generic;
using UnityEngine;

public class QuestManager : MonoBehaviour
{
    private const string SaveKey = "QuestManager_Data";

    [SerializeField] private List<QuestData> activeQuests = new List<QuestData>();

    public event Action OnQuestsChanged;

    public IReadOnlyList<QuestData> ActiveQuests => activeQuests;

    private readonly List<QuestData> pendingDeliveries = new List<QuestData>();
    public IReadOnlyList<QuestData> PendingDeliveries => pendingDeliveries;

    // Oro de los paquetes ya dejados en el buzón: se cobra al dormir
    public int PendingReward
    {
        get
        {
            int total = 0;
            foreach (QuestData quest in pendingDeliveries) total += quest.MoneyReward;
            return total;
        }
    }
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

    public void MarkPendingDelivery(QuestData quest)
    {
        if (pendingDeliveries.Contains(quest)) return;
        pendingDeliveries.Add(quest);
        OnQuestsChanged?.Invoke();
    }

    public void ProcessPendingDeliveries()
    {
        foreach (QuestData quest in pendingDeliveries)
        {
            GameProgressManager.Instance.AddMoney(quest.MoneyReward);
            CompleteQuest(quest);
        }

        pendingDeliveries.Clear();
    }

    // El jugador desiste de un pedido activo; no vuelve a aparecer en el buzón
    public bool AbandonQuest(QuestData quest)
    {
        if (!activeQuests.Contains(quest) || pendingDeliveries.Contains(quest)) return false;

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

        foreach (QuestData quest in pendingDeliveries)
            data.pendingDeliveryIds.Add(quest.Id);

        data.completedIds.AddRange(completedIds);

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();

        Debug.Log($"[QuestManager] Guardado: {json}");
    }

    public void Load()
    {
        activeQuests.Clear();
        pendingDeliveries.Clear();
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

        foreach (string id in data.pendingDeliveryIds)
        {
            QuestData quest = database.FindQuest(id);
            if (quest != null)
                pendingDeliveries.Add(quest);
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
