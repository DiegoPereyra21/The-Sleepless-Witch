using System;

public enum ProcessCheck
{
    Ok,
    WrongStation,
    NotProcessable,
    Unavailable
}

public enum BrewFailure
{
    EmptyCauldron,
    NoRecipe,
    PotionToPack
}

// Reglas del crafteo sobre lo guardado en la casa. No conoce nada de la escena ni de la interfaz.
// Es el único que modifica la despensa y el caldero desde la mesa, y guarda después de cada cambio.
public class CraftingService
{
    // Ingredientes distintos que entran a la vez en el caldero (ninguna receta lleva más)
    public const int MaxIngredientKinds = 5;

    private readonly HomeStorage storage;
    private readonly RecipeBook recipes;
    private int busyCount;

    // Preparar una mezcla que no es receta arruina los ingredientes. En false no deja prepararla
    public bool SpoilsWrongMix { get; set; } = true;

    public CraftingService(HomeStorage storage, RecipeBook recipes)
    {
        this.storage = storage;
        this.recipes = recipes;
    }

    public event Action<ProcessCheck, TableType> ProcessRejected;
    public event Action<BrewFailure> BrewFailed;
    public event Action<PotionData> PotionBrewed;
    public event Action CauldronFull;

    public ItemContainer Pantry => storage.Pantry;
    public ItemContainer Cauldron => storage.Cauldron;

    // Mientras hay una animación en curso la mesa no acepta otra acción
    public bool IsBusy => busyCount > 0;
    public void BeginBusy() => busyCount++;
    public void EndBusy() => busyCount = Math.Max(0, busyCount - 1);

    // ---------- Caldero ----------

    public bool AddToCauldron(ItemKey key)
    {
        if (Pantry.Has(key) && !Cauldron.Has(key) && Cauldron.Contents.Count >= MaxIngredientKinds)
        {
            CauldronFull?.Invoke();
            return false;
        }

        return Move(key, Pantry, Cauldron);
    }

    public bool RemoveFromCauldron(ItemKey key) => Move(key, Cauldron, Pantry);

    // ---------- Mortero y tabla ----------

    public ProcessCheck CheckProcess(ItemKey key, TableType station)
    {
        if (!key.IsValid || key.State != ItemState.Raw) return ProcessCheck.Unavailable;
        if (key.Item.Table != station) return ProcessCheck.WrongStation;
        if (!key.Item.Processable) return ProcessCheck.NotProcessable;

        return Pantry.Has(key) ? ProcessCheck.Ok : ProcessCheck.Unavailable;
    }

    // Saca el crudo de la despensa. Hay que cerrar con FinishProcessing o CancelProcessing.
    public bool TryStartProcessing(ItemKey key, TableType station)
    {
        ProcessCheck check = CheckProcess(key, station);

        if (check != ProcessCheck.Ok)
        {
            ProcessRejected?.Invoke(check, station);
            return false;
        }

        return Pantry.TryRemove(key);
    }

    public void FinishProcessing(ItemData item)
    {
        Pantry.TryAdd(ItemKey.Processed(item));
        storage.Save();
    }

    public void CancelProcessing(ItemData item) => Pantry.TryAdd(ItemKey.Raw(item));

    // ---------- Preparar ----------

    public bool CanBrew()
    {
        if (Cauldron.IsEmpty)
        {
            BrewFailed?.Invoke(BrewFailure.EmptyCauldron);
            return false;
        }

        // De a una: la anterior tiene que quedar empaquetada
        PotionData next = recipes.Match(Cauldron.Contents);
        if (storage.PotionToPack != null && (next == null || HomeStorage.IsPackable(next)))
        {
            BrewFailed?.Invoke(BrewFailure.PotionToPack);
            return false;
        }

        if (SpoilsWrongMix || next != null) return true;

        BrewFailed?.Invoke(BrewFailure.NoRecipe);
        return false;
    }

    public bool HasRecipe() => recipes.Match(Cauldron.Contents) != null;

    // Devuelve la poción creada. Si no coincide ninguna receta devuelve null y se pierden los ingredientes.
    public PotionData Brew()
    {
        if (!CanBrew()) return null;

        PotionData potion = recipes.Match(Cauldron.Contents);

        if (potion == null)
        {
            Cauldron.Clear();
            storage.Save();
            BrewFailed?.Invoke(BrewFailure.NoRecipe);
            return null;
        }

        Cauldron.Clear();
        storage.AddCraftedPotion(potion);
        storage.Save();
        PotionBrewed?.Invoke(potion);
        return potion;
    }

    private bool Move(ItemKey key, ItemContainer from, ItemContainer to)
    {
        if (!from.TryRemove(key)) return false;

        to.TryAdd(key);
        storage.Save();
        return true;
    }
}
