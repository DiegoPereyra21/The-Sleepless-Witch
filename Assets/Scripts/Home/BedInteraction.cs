using System.Collections;
using UnityEngine;

[RequireComponent(typeof(DayTransition))]
public class BedInteraction : TriggerInteractable
{
    [SerializeField] private QuestManager questManager;
    [Tooltip("Final bueno: Ofelia bebe la poción antes de la pantalla final")]
    [SerializeField] private SleepCinematic cinematic;
    private DayTransition dayTransition;

    private SleepPrompt prompt;
    private bool ending; // ya empezó un final: la cama no ofrece nada más

    private void Awake()
    {
        dayTransition = GetComponent<DayTransition>();
        prompt = gameObject.AddComponent<SleepPrompt>();
    }

    public override string Prompt => ending ? null : Localized("Intentar descansar", "Try to rest");

    // De día se duerme directo. De noche se avisa, porque es cuando se juntan ingredientes
    public override void Interact(PlayerInteractor player)
    {
        if (ending) return;

        if (!GameProgressManager.Instance.IsNightActive)
        {
            Sleep(player);
            return;
        }

        prompt.Ask(Localized(
            "Todavía puedes aprovechar la noche para juntar ingredientes.\n¿Quieres intentar descansar igual?",
            "You can still use the night to gather ingredients.\nDo you want to try to rest anyway?"),
            accepted => { if (accepted) Sleep(player); });
    }

    private void Sleep(PlayerInteractor player)
    {
        if (ending) return;

        PotionData sleepPotion = GameDatabase.Instance.SleepPotion;
        if (HomeStorage.Instance.RemoveCraftedPotion(sleepPotion))
        {
            questManager.ProcessPendingDeliveries();
            questManager.Save();
            HomeStorage.Instance.Save();
            ending = true;
            StartCoroutine(WinRoutine(player, sleepPotion));
            return;
        }

        if (GameProgressManager.Instance.CurrentDay >= GameProgressManager.TotalDays)
        {
            questManager.ProcessPendingDeliveries();
            questManager.Save();
            ending = true;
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

    private IEnumerator WinRoutine(PlayerInteractor player, PotionData potion)
    {
        if (cinematic != null && cinematic.IsReady)
        {
            dayTransition.HideHud();
            yield return cinematic.Play(player, this);
        }

        dayTransition.PlayWinEnding();
    }

    private void Start()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (!progress.ConsumeWelcomeFade()) return;

        if (progress.ConsumeStoryIntro())
            dayTransition.PlayNewGameIntro(progress.CurrentDay, progress.Money);
        else
            dayTransition.PlayDayIntro(progress.CurrentDay, progress.Money);
    }
}
