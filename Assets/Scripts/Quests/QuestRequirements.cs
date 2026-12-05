using System.Collections.Generic;
using System.Linq;

// Cálculos compartidos sobre qué piden las quests y qué tiene el jugador.
public static class QuestRequirements
{
    // Quests activas que todavía necesitan ingredientes:
    // no están entregadas y no hay una poción ya hecha o empaquetada que las cubra.
    public static List<QuestData> GetUncoveredQuests(QuestManager questManager)
    {
        List<QuestData> result = new List<QuestData>();
        List<PotionData> crafted = new List<PotionData>(HomeStorage.Instance.CraftedPotions);
        crafted.AddRange(HomeStorage.Instance.Packages);

        foreach (QuestData quest in questManager.ActiveQuests)
        {
            if (quest == null || quest.Potion == null) continue;
            if (questManager.DeliveredQuests.Contains(quest)) continue;
            if (crafted.Remove(quest.Potion)) continue;

            result.Add(quest);
        }

        return result;
    }

    // La del sueño pesado no es un pedido: cuenta una vez que Ofelia tiene el ojo de leprechaun y hasta que la prepara
    public static PotionData GetSleepPotionToBrew()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        GameDatabase database = GameDatabase.Instance;
        HomeStorage storage = HomeStorage.Instance;

        if (progress == null || database == null || storage == null) return null;
        if (!progress.SleepIngredientObtained || progress.SleepIngredientPending || database.SleepPotion == null) return null;

        return storage.HasCraftedPotion(database.SleepPotion) ? null : database.SleepPotion;
    }

    // Total por ítem que pide una poción, sumando crudo y procesado, en el orden de la receta.
    public static List<KeyValuePair<ItemData, int>> GetItemTotals(PotionData potion)
    {
        List<ItemData> order = new List<ItemData>();
        Dictionary<ItemData, int> totals = new Dictionary<ItemData, int>();

        if (potion != null)
        {
            foreach (PotionIngredient ingredient in potion.Ingredients)
            {
                if (ingredient == null || ingredient.Item == null || ingredient.Amount <= 0) continue;

                if (!totals.ContainsKey(ingredient.Item))
                {
                    totals[ingredient.Item] = 0;
                    order.Add(ingredient.Item);
                }

                totals[ingredient.Item] += ingredient.Amount;
            }
        }

        List<KeyValuePair<ItemData, int>> result = new List<KeyValuePair<ItemData, int>>(order.Count);
        foreach (ItemData item in order)
            result.Add(new KeyValuePair<ItemData, int>(item, totals[item]));

        return result;
    }

    // Cuánto tiene el jugador de un ítem, en cualquier estado: canasto + despensa + caldero.
    public static int GetOwned(ItemData item, PlayerInventory inventory)
    {
        int total = inventory != null ? inventory.GetCount(item) : 0;

        HomeStorage storage = HomeStorage.Instance;
        if (storage != null)
            total += storage.Pantry.CountAllStates(item) + storage.Cauldron.CountAllStates(item);

        return total;
    }

    public static bool HasAllMaterials(QuestManager questManager, PlayerInventory inventory)
    {
        List<PotionData> potions = new List<PotionData>();
        foreach (QuestData quest in GetUncoveredQuests(questManager))
            potions.Add(quest.Potion);

        PotionData sleepPotion = GetSleepPotionToBrew();
        if (sleepPotion != null) potions.Add(sleepPotion);

        List<Shortfall> missing = new List<Shortfall>();
        FillShortfall(potions, inventory, missing);
        return missing.Count == 0;
    }

    // Lo que le falta a un ítem para las pociones pedidas. Wasted: se procesó de más algo que tenía que ir entero.
    public struct Shortfall
    {
        public ItemData Item;
        public int Missing;
        public bool Wasted;
    }

    // Cuánto falta de cada ítem mirando también el estado: lo crudo puede molerse o cortarse,
    // pero lo procesado no vuelve a ser crudo. Canasto, despensa y caldero cuentan.
    public static void FillShortfall(IEnumerable<PotionData> potions, PlayerInventory inventory, List<Shortfall> result)
    {
        result.Clear();

        HomeStorage storage = HomeStorage.Instance;
        if (storage == null || potions == null) return;

        Dictionary<ItemData, int> rawNeeded = new Dictionary<ItemData, int>();
        Dictionary<ItemData, int> processedNeeded = new Dictionary<ItemData, int>();
        List<ItemData> items = new List<ItemData>();

        foreach (PotionData potion in potions)
        {
            if (potion == null) continue;

            foreach (KeyValuePair<ItemKey, int> pair in potion.GetRequirements())
            {
                ItemData item = pair.Key.Item;
                if (item == null) continue;

                Dictionary<ItemData, int> target = pair.Key.State == ItemState.Raw ? rawNeeded : processedNeeded;
                target.TryGetValue(item, out int current);
                target[item] = current + pair.Value;

                if (!items.Contains(item)) items.Add(item);
            }
        }

        foreach (ItemData item in items)
        {
            rawNeeded.TryGetValue(item, out int rawRequired);
            processedNeeded.TryGetValue(item, out int processedRequired);

            ItemKey rawKey = ItemKey.Raw(item);
            ItemKey processedKey = ItemKey.Processed(item);
            int raw = (inventory != null ? inventory.GetCount(item) : 0) + storage.Pantry.Count(rawKey) + storage.Cauldron.Count(rawKey);
            int processed = storage.Pantry.Count(processedKey) + storage.Cauldron.Count(processedKey);

            int missingRaw = System.Math.Max(0, rawRequired - raw);
            int spareRaw = System.Math.Max(0, raw - rawRequired);
            int missingProcessed = System.Math.Max(0, processedRequired - processed - spareRaw);
            int missing = missingRaw + missingProcessed;
            if (missing <= 0) continue;

            result.Add(new Shortfall
            {
                Item = item,
                Missing = missing,
                Wasted = missingRaw > 0 && processed > processedRequired
            });
        }
    }
}
