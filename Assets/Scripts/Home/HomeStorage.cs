using System;
using System.Collections.Generic;
using UnityEngine;

// Todo lo que está guardado en la casa: despensa (crudos y procesados), caldero, pociones hechas y paquetes.
// Las operaciones no guardan solas: quien las llama decide cuándo hacer Save() o GameSaveSystem.SaveAll().
public class HomeStorage : MonoBehaviour
{
    private const string SaveKey = "HomeStorage_v2";
    private const string LegacySaveKey = "HomeStorage_Data";

    public static HomeStorage Instance { get; private set; }

    public event Action OnStorageChanged; // cualquier cambio: despensa, caldero, pociones o paquetes
    public event Action OnPotionsChanged;

    public ItemContainer Pantry { get; } = new ItemContainer();
    public ItemContainer Cauldron { get; } = new ItemContainer();

    private readonly List<PotionData> craftedPotions = new List<PotionData>();
    public IReadOnlyList<PotionData> CraftedPotions => craftedPotions;

    private readonly List<PotionData> packages = new List<PotionData>();
    public IReadOnlyList<PotionData> Packages => packages;

    // La poción hecha que espera ir a la mesita
    public PotionData PotionToPack => craftedPotions.Find(IsPackable);

    // La del sueño pesado es para Ofelia: no se empaqueta ni se entrega
    public static bool IsPackable(PotionData potion) =>
        potion != null && potion != GameDatabase.Instance.SleepPotion;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        Pantry.OnChanged += RaiseStorageChanged;
        Cauldron.OnChanged += RaiseStorageChanged;

        Load();
    }

    private void RaiseStorageChanged() => OnStorageChanged?.Invoke();

    private void RaisePotionsChanged()
    {
        OnPotionsChanged?.Invoke();
        OnStorageChanged?.Invoke();
    }

    // ---------- Recolección ----------

    public void Deposit(PlayerInventory inventory)
    {
        inventory.Container.MoveAllTo(Pantry);
    }

    // ---------- Crafteo ----------

    // Las reglas de la mesa están en CraftingService; acá solo queda lo que usan otros sistemas
    public void ReturnCauldronToPantry() => Cauldron.MoveAllTo(Pantry);

    // ---------- Pociones ----------

    public bool HasCraftedPotion(PotionData potion) => craftedPotions.Contains(potion);

    public void AddCraftedPotion(PotionData potion)
    {
        if (potion == null) return;

        craftedPotions.Add(potion);
        RaisePotionsChanged();
    }

    public bool RemoveCraftedPotion(PotionData potion)
    {
        if (!craftedPotions.Remove(potion)) return false;

        RaisePotionsChanged();
        return true;
    }

    // ---------- Paquetes ----------

    public bool Pack(PotionData potion)
    {
        if (!IsPackable(potion) || !craftedPotions.Remove(potion)) return false;

        packages.Add(potion);
        RaisePotionsChanged();
        return true;
    }

    public bool RemovePackage(PotionData potion)
    {
        if (!packages.Remove(potion)) return false;

        RaisePotionsChanged();
        return true;
    }

    // ---------- Save ----------

    public void Save()
    {
        if (TutorialModeFlag.IsActive) return;

        SaveData data = new SaveData
        {
            pantry = Pantry.ToEntries(),
            cauldron = Cauldron.ToEntries()
        };

        foreach (PotionData potion in craftedPotions)
            data.potionIds.Add(potion.Id);

        foreach (PotionData potion in packages)
            data.packageIds.Add(potion.Id);

        string json = JsonUtility.ToJson(data);
        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();

        Debug.Log($"[HomeStorage] Guardado: {json}");
    }

    public void Load()
    {
        if (PlayerPrefs.HasKey(LegacySaveKey))
            PlayerPrefs.DeleteKey(LegacySaveKey); // formato viejo, incompatible

        SaveData data = null;
        if (PlayerPrefs.HasKey(SaveKey))
            data = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
        if (data == null)
            data = new SaveData();

        GameDatabase database = GameDatabase.Instance;

        Pantry.LoadEntries(data.pantry, database);
        Cauldron.LoadEntries(data.cauldron, database);

        LoadPotions(data.potionIds, craftedPotions, database);
        LoadPotions(data.packageIds, packages, database);

        RaisePotionsChanged();
    }

    private static void LoadPotions(List<string> ids, List<PotionData> target, GameDatabase database)
    {
        target.Clear();
        if (database == null) return;

        foreach (string potionId in ids)
        {
            PotionData potion = database.FindPotion(potionId);
            if (potion != null) target.Add(potion);
            else Debug.LogWarning($"[HomeStorage] Poción guardada desconocida: '{potionId}'.");
        }
    }

    public void ResetInMemory()
    {
        Pantry.Clear();
        Cauldron.Clear();
        craftedPotions.Clear();
        packages.Clear();
        RaisePotionsChanged();
    }

    [Serializable]
    private class SaveData
    {
        public List<ItemEntry> pantry = new List<ItemEntry>();
        public List<ItemEntry> cauldron = new List<ItemEntry>();
        public List<string> potionIds = new List<string>();
        public List<string> packageIds = new List<string>();
    }
}