using UnityEngine;

public class SleepPotionBox : TriggerInteractable
{
    public const int DefaultCost = 100;

    [SerializeField] private int potionCost = DefaultCost;
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private BasketDisplay basketDisplay;

    private static string Seller => GameText.Pick("El gato", "The cat");

    public int Cost => potionCost;

    public override string Prompt => Localized("Comerciar", "Trade");
    public override bool IsAvailable => base.IsAvailable && !GameProgressManager.Instance.SleepIngredientObtained;


    public override void Interact(PlayerInteractor player)
    {
        GameProgressManager progress = GameProgressManager.Instance;

        if (progress.SleepIngredientObtained) return;

        if (progress.Money < potionCost)
        {
            int missing = potionCost - progress.Money;
            DialogueUI.Instance.ShowMessage(Seller, $"Todavía te faltan {missing} monedas, no te lo daré gratis.");
            return;
        }

        ItemData sleepIngredient = GameDatabase.Instance.SleepIngredient;

        if (!inventory.TryAdd(sleepIngredient))
        {
            DialogueUI.Instance.ShowMessage(Seller, "No te puedo dar el ojo, tenés el canasto lleno.");
            return;
        }

        progress.TrySpendMoney(potionCost);
        basketDisplay.Drop(sleepIngredient, transform.position + Vector3.up * 2f);

        progress.MarkSleepIngredientObtained();
        progress.Save();

        // Desde ahora la única receta que importa es la de la poción de sueño
        QuestManager quests = FindFirstObjectByType<QuestManager>();
        if (quests != null)
        {
            quests.DropUnfinishedQuests();
            quests.Save();
        }

        DialogueUI.Instance.ShowMessage(Seller, "Tomá el ingrediente especial y creá la poción del sueño pesado con él.");
    }
}
