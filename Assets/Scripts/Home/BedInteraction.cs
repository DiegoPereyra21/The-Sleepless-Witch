using UnityEngine;

[RequireComponent(typeof(DayTransition))]
public class BedInteraction : TriggerInteractable
{
    [SerializeField] private QuestManager questManager;
    private DayTransition dayTransition;

    private void Awake() => dayTransition = GetComponent<DayTransition>();

    public override string Prompt => Localized("Acostarse", "Go to bed");

    // Solo se duerme de día: de noche hay que esperar a que amanezca
    public override void Interact(PlayerInteractor player)
    {
        if (GameProgressManager.Instance.IsNightActive)
        {
            DialogueUI.Instance.ShowMessage("Ofelia", Localized(
                "Todavía es de noche. Voy a poder dormir cuando amanezca.",
                "It's still night. I'll be able to sleep once the sun comes up."));
            return;
        }

        if (HomeStorage.Instance.RemoveCraftedPotion(GameDatabase.Instance.SleepPotion))
        {
            questManager.ProcessPendingDeliveries();
            questManager.Save();
            HomeStorage.Instance.Save();
            dayTransition.PlayWinEnding();
            return;
        }

        if (GameProgressManager.Instance.CurrentDay >= 7)
        {
            questManager.ProcessPendingDeliveries();
            questManager.Save();
            dayTransition.PlayLoseEnding();
            return;
        }

        int moneyBeforeSleep = GameProgressManager.Instance.Money;

        HomeStorage.Instance.ReturnCauldronToPantry(); //lo que quedó en el caldero vuelve a su mesa
        questManager.ProcessPendingDeliveries();
        GameProgressManager.Instance.Sleep();
        GameSaveSystem.SaveAll(questManager);
        dayTransition.PlayDayIntro(GameProgressManager.Instance.CurrentDay, moneyBeforeSleep);
    }

    private void Start()
    {
        if (GameProgressManager.Instance.ConsumeWelcomeFade())
            dayTransition.PlayDayIntro(GameProgressManager.Instance.CurrentDay, GameProgressManager.Instance.Money);
    }
}
