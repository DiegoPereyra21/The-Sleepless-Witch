using UnityEngine;

public class SleepPotionBox : TriggerInteractable
{
    public const int DefaultCost = 100;

    [SerializeField] private int potionCost = DefaultCost;

    private static string Seller => "Faelim";

    // Si falta oro, la primera vez va la queja por el pago; después se alternan las demás
    private static readonly string[][] Lines =
    {
        new[] { "Deberías completar más pedidos, veo que todavía no tienes suficiente para pagar el encargo",
                "You should fill more orders, I see you still don't have enough to pay for the order" },
        new[] { "Si tienes tiempo de molestar tienes tiempo de trabajar",
                "If you have time to bother me you have time to work" },
        new[] { "Después de caminar por todo el bosque todavía te quedan ganas de arruinar mi pelaje",
                "After walking all over the forest you still have the energy to ruin my fur" },
        new[] { "Sabes? Aunque no lo creas, no me gustaría verte colapsar sobre la alfombra",
                "You know? Believe it or not, I wouldn't like to see you collapse on the rug" },
        new[] { "Podrías hacer algún pedido extra y encargarme algo rico de comer, para variar",
                "You could take an extra order and get me something tasty to eat, for a change" },
        new[] { "La próxima vez que estés mirando con cariño un sombrero costoso voy a morderte, por tu propio bien",
                "Next time you're fondly eyeing an expensive hat I'll bite you, for your own good" }
    };

    private int nextLine;
    private int lastMoney = -1;

    public int Cost => potionCost;

    public override string Prompt => Localized("Comerciar", "Trade");
    public override bool IsAvailable => base.IsAvailable && !GameProgressManager.Instance.SleepIngredientObtained;


    public override void Interact(PlayerInteractor player)
    {
        GameProgressManager progress = GameProgressManager.Instance;

        if (progress.SleepIngredientObtained) return;

        if (progress.Money < potionCost)
        {
            // Con oro nuevo vuelve a empezar por la queja del pago
            if (progress.Money != lastMoney) nextLine = 0;
            lastMoney = progress.Money;

            string[] line = Lines[nextLine];
            DialogueUI.Instance.ShowMessage(Seller, GameText.Pick(line[0], line[1]));

            nextLine = nextLine + 1 >= Lines.Length ? 1 : nextLine + 1;
            return;
        }

        progress.TrySpendMoney(potionCost);

        progress.MarkSleepIngredientObtained();
        progress.Save();

        // Desde ahora la única receta que importa es la de la poción de sueño
        QuestManager quests = FindFirstObjectByType<QuestManager>();
        if (quests != null)
        {
            quests.DropUnfinishedQuests();
            quests.Save();
        }

        DialogueUI.Instance.ShowMessage(Seller, GameText.Pick(
            "Trato hecho. Dejaré el paquete en el buzón: ve a recogerlo y prepara tu poción.",
            "Deal. I'll leave the parcel in the mailbox: go pick it up and brew your potion."));
    }
}
