using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Collectibles;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class TutorialManager : MonoBehaviour
{
    private const string Title = "Tutorial";

    [SerializeField] private StairInteraction downstairs;
    [SerializeField] private DoorExitInteraction doorExit;
    [SerializeField] private QuestManager questManager;
    [SerializeField] private CraftingRoom craftingRoom;
    [SerializeField] private PlayerCollector playerCollector;
    [SerializeField] private DoorInteraction doorInteraction;
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private StairInteraction upstairs;
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private BasketDisplay basketDisplay;

    [Header("Pedidos")]
    [Tooltip("Los pedidos del tutorial, en orden: la carta del siguiente llega al entregar el anterior.")]
    [SerializeField] private QuestData[] roundQuests;

    [Header("Guía visual")]
    [Tooltip("Radio alrededor del player en el que titilan los ingredientes que faltan juntar.")]
    [SerializeField] private float collectibleHighlightRadius = 55f;
    [Tooltip("Segundos que late el botón del HUD cuando el mensaje nombra su tecla (TAB, K).")]
    [SerializeField] private float hudPulseSeconds = 7f;
    [Tooltip("Cuántos ingredientes titilan a la vez (los más cercanos que faltan).")]
    [SerializeField] private int maxHighlightedCollectibles = 4;
    [Tooltip("Cada cuánto se recalcula qué titila y qué indicación mostrar.")]
    [SerializeField] private float guideRefreshInterval = 0.2f;
    [Tooltip("Segundos que se queda en pantalla el aviso de una zona o una pista.")]
    [SerializeField] private float zoneTipDuration = 8f;
    [Tooltip("Segundos sin ningún mensaje nuevo para repetir una pista más concreta.")]
    [SerializeField] private float idleHintDelay = 25f;
    [Tooltip("Desde la segunda ronda: segundos sin avanzar en la mesa antes de mostrar el paso a paso.")]
    [SerializeField] private float craftingIdleAssist = 30f;
    [Tooltip("Cuánto dura el paso a paso cuando se pide con H o aparece por inactividad.")]
    [SerializeField] private float assistDuration = 20f;
    [Tooltip("La flecha al objetivo sale si está fuera de la pantalla o más lejos que esto.")]
    [SerializeField] private float arrowMinDistance = 45f;

    private bool inventoryOpenedOnce;
    private bool inventoryClosedMessageShown;
    private bool collectedMessageShown;

    private enum Step
    {
        Movement, GoOutside, CheckMailbox, CollectItems,
        CraftingIntro, CraftPotion, Deliver, WaitingToSleep, Done
    }

    private Step currentStep = Step.Movement;
    private int round = 1;
    private bool finished;

    // Guía visual (se busca todo en la escena, no hace falta asignar nada)
    private readonly TutorialHighlighter highlighter = new TutorialHighlighter();
    private Mailbox mailbox;
    private BedInteraction bed;
    private PackingTable packingTable;
    private PotionShowcase showcase;
    private Collectible[] collectibles;
    private TutorialZone[] zones;
    private float guideTimer;
    private string lastCraftingHint;
    private string lastInstruction;
    private float craftProgressTime;
    private float assistUntil;
    private bool markCrafting;

    // Índice de pasos: el que se ve, el más alto ya festejado y si el último cambio fue volver atrás
    private int shownStep;
    private int highestStep;
    private bool regressed;
    private int shortfallTicks;
    private bool instructionWarn;

    // Mensaje del objetivo actual, el aviso secundario (zona o pista) y la última vez que algo cambió
    private string objective;
    private float tipUntil;
    private string lastTipTitle;
    private string lastTipText;
    private float lastMessageTime;
    private Transform guideTarget;
    private TutorialZone tipZone; // zona cuyo aviso está en pantalla
    private int lastMissingUnits = -1;

    private int TotalRounds => roundQuests != null && roundQuests.Length > 0 ? roundQuests.Length : 1;

    private QuestData CurrentQuest =>
        roundQuests != null && round - 1 < roundQuests.Length ? roundQuests[round - 1] : null;

    private void Awake()
    {
        mailbox = FindFirstObjectByType<Mailbox>();
        if (mailbox != null) mailbox.LetterGate = AllowLetter;
    }

    // Las cartas entran de a una: la del pedido siguiente espera a que se entregue el actual
    private bool AllowLetter(QuestData quest)
    {
        if (roundQuests == null || roundQuests.Length == 0) return true;

        int index = System.Array.IndexOf(roundQuests, quest);
        return index >= 0 && index < round;
    }

    private void Start()
    {
        bed = FindFirstObjectByType<BedInteraction>();
        packingTable = FindFirstObjectByType<PackingTable>();
        showcase = FindFirstObjectByType<PotionShowcase>();
        zones = FindObjectsByType<TutorialZone>(FindObjectsSortMode.None);
        if (mailbox != null) mailbox.OnDelivered += HandleDelivered;

        DialogueUI.Instance.SetCompact();
        Show("WASD para moverte, E para usar lo que titila. Bajá las escaleras.");
    }

    private void Update()
    {
        if (currentStep == Step.CollectItems && doorInteraction != null)
        {
            RefreshShortfall();
            bool hasAll = shortfall.Count == 0;
            doorInteraction.EntryBlocked = !hasAll;
            doorInteraction.BlockedMessage = "Todavía me falta recolectar ingredientes para mi pedido.";

            if (hasAll && !collectedMessageShown)
            {
                collectedMessageShown = true;
                Show("¡Ya tenés todo! Volvé a la casa.");
                TutorialUI.Instance.PulseColor(TutorialUI.GoodColor);
                TutorialUI.Instance.Notify("¡Ingredientes completos!", TutorialUI.GoodColor);
            }
            else if (!hasAll && collectedMessageShown)
            {
                // Tiró algo del canasto que el pedido necesitaba: vuelve a faltar
                collectedMessageShown = false;
                Show("Te falta " + MissingNames() + ". Seguí juntando.");
                TutorialUI.Instance.PulseColor(TutorialUI.WarnColor);
                TutorialUI.Instance.Notify("Ya no tenés todo", TutorialUI.WarnColor);
            }
        }

        if (upstairs != null)
        {
            bool inCraftingPhase = currentStep == Step.CraftingIntro
                || currentStep == Step.CraftPotion
                || currentStep == Step.Deliver
                || currentStep == Step.CollectItems;

            if (inCraftingPhase && !AllQuestsDelivered())
            {
                upstairs.EntryBlocked = true;
                upstairs.BlockedMessage = PendingTaskMessage();
            }
            else
            {
                upstairs.EntryBlocked = false;
            }
        }

        // El tutorial se aparta también mientras se muestra la poción nueva o se empaqueta, para no tapar esas escenas
        bool suppressed = OrderScreenUI.IsOpen || ActiveOrdersUI.IsOpen || GrimoireController.IsOpen
            || (showcase != null && showcase.IsPlaying)
            || (packingTable != null && packingTable.IsBusy);
        TutorialUI.Instance.SetSuppressed(suppressed);
        if (GrimoireController.IsOpen) TutorialUI.Instance.StopHudPulse("CompendiumButton");

        if (!suppressed && currentStep != Step.Done
            && Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame)
            RepeatLastNotice();

        UpdateMessageTimers();

        guideTimer -= Time.unscaledDeltaTime;
        if (guideTimer <= 0f)
        {
            guideTimer = guideRefreshInterval;
            RefreshGuide();
        }
    }

    private void LateUpdate() => UpdateArrow();

    // Qué falta hacer antes de poder subir a dormir
    private string PendingTaskMessage()
    {
        if (HomeStorage.Instance.PotionToPack != null)
            return "Empaquetá la poción antes de intentar descansar.";

        if (QuestRequirements.GetUncoveredQuests(questManager).Count > 0)
            return shortfall.Count > 0
                ? "Te faltan ingredientes: salí a buscarlos antes de intentar descansar."
                : "Prepará la poción antes de intentar descansar.";

        return "Dejá el paquete en el buzón antes de intentar descansar.";
    }

    // ---------------------------------------------------------------- Lo que falta para el pedido

    private readonly List<QuestRequirements.Shortfall> shortfall = new List<QuestRequirements.Shortfall>();
    private readonly List<PotionData> pendingPotions = new List<PotionData>();

    // Qué falta para los pedidos sin poción, mirando también el estado de cada ingrediente
    private void RefreshShortfall()
    {
        pendingPotions.Clear();

        if (questManager != null && HomeStorage.Instance != null)
        {
            foreach (QuestData quest in QuestRequirements.GetUncoveredQuests(questManager))
                pendingPotions.Add(quest.Potion);
        }

        QuestRequirements.FillShortfall(pendingPotions, inventory, shortfall);
    }

    private string MissingNames()
    {
        List<string> names = new List<string>();
        foreach (QuestRequirements.Shortfall entry in shortfall)
            names.Add(TutorialUI.Item(entry.Item.DisplayName) + (entry.Missing > 1 ? " x" + entry.Missing : ""));

        return string.Join(", ", names);
    }

    // Algo se arruinó o se perdió estando en la casa: el pedido vuelve al paso 1 hasta juntar lo que falta
    private void RegressToCollecting()
    {
        bool wasted = false;
        foreach (QuestRequirements.Shortfall entry in shortfall)
            wasted |= entry.Wasted;

        currentStep = Step.CollectItems;
        collectedMessageShown = false;
        shortfallTicks = 0;
        lastMissingUnits = -1;
        lastCraftingHint = null;
        regressed = true;

        bool outside = GameProgressManager.Instance != null && GameProgressManager.Instance.IsOutside;
        string where = outside ? "Seguí juntando." : "Salí de la casa a buscarlo.";

        Show(wasted
            ? "Procesaste de más " + MissingNames() + ": tenía que ir entero. " + where
            : "Te falta " + MissingNames() + ". " + where);
        TutorialUI.Instance.PulseColor(TutorialUI.WarnColor);
    }

    private bool AllQuestsDelivered()
    {
        foreach (QuestData quest in questManager.ActiveQuests)
        {
            if (!questManager.DeliveredQuests.Contains(quest))
                return false;
        }

        return true;
    }

    private void OnEnable()
    {
        if (downstairs != null) downstairs.OnUsed += HandleWentDownstairs;
        if (doorExit != null) doorExit.OnUsed += HandleWentOutside;
        if (questManager != null) questManager.OnQuestsChanged += HandleQuestsChanged;
        if (inventory != null) inventory.OnInventoryChanged += HandleInventoryChanged;
        if (basketDisplay != null) basketDisplay.OnOpened += HandleInventoryOpened;
        if (basketDisplay != null) basketDisplay.OnClosed += HandleInventoryClosed;

        if (craftingRoom != null)
            craftingRoom.OnEntered += HandleEnteredCrafting;

        GameProgressManager.Instance.OnWentInside += HandleWentInside;
        GameProgressManager.Instance.OnNightStarted += HandleSlept;
    }

    private void OnDisable()
    {
        if (downstairs != null) downstairs.OnUsed -= HandleWentDownstairs;
        if (doorExit != null) doorExit.OnUsed -= HandleWentOutside;
        if (questManager != null) questManager.OnQuestsChanged -= HandleQuestsChanged;
        if (inventory != null) inventory.OnInventoryChanged -= HandleInventoryChanged;
        if (basketDisplay != null) basketDisplay.OnOpened -= HandleInventoryOpened;
        if (basketDisplay != null) basketDisplay.OnClosed -= HandleInventoryClosed;

        if (craftingRoom != null)
            craftingRoom.OnEntered -= HandleEnteredCrafting;

        if (mailbox != null)
        {
            mailbox.OnDelivered -= HandleDelivered;
            mailbox.LetterGate = null;
        }

        GameProgressManager.Instance.OnWentInside -= HandleWentInside;
        GameProgressManager.Instance.OnNightStarted -= HandleSlept;
        DayTransition.IntroTextShown -= FinishFromIntro;

        highlighter.Clear();
    }

    // ---------------------------------------------------------------- Pasos

    private void HandleWentDownstairs()
    {
        if (currentStep != Step.Movement) return;

        currentStep = Step.GoOutside;
        Show("Salí por la puerta: afuera está el buzón.");
    }

    private void HandleWentOutside()
    {
        if (currentStep != Step.GoOutside) return;

        currentStep = Step.CheckMailbox;
        Show("Abrí el buzón con E: hay un pedido. Cada pedido es una poción.");

        if (playerCollector != null) playerCollector.CollectionBlocked = true;

        if (doorInteraction != null)
        {
            doorInteraction.EntryBlocked = true;
            doorInteraction.BlockedMessage = "Todavía no acepté el pedido del buzón, no puedo entrar sin eso.";
        }
    }

    private void HandleQuestsChanged()
    {
        if (currentStep != Step.CheckMailbox) return;

        QuestData quest = CurrentQuest;
        if (quest != null && !questManager.ActiveQuests.Contains(quest)) return;

        currentStep = Step.CollectItems;
        collectedMessageShown = false;
        lastMissingUnits = -1;

        if (round == 1)
        {
            Show("Juntá con E la " + TutorialUI.Item("fruta naranja") + " y la " + TutorialUI.Item("fruta roja")
                + ". TAB abre el canasto.");
            TutorialUI.Instance.PulseHudButton("InventoryButton", hudPulseSeconds);
        }
        else
        {
            Show("Este pide algo de cada zona. Seguí la flecha; K abre el Compendio.");
            TutorialUI.Instance.PulseHudButton("CompendiumButton", hudPulseSeconds);
        }

        TutorialUI.Instance.PulseColor(TutorialUI.GoodColor);
        TutorialUI.Instance.Notify("Pedido aceptado", TutorialUI.GoodColor);
        RefreshShortfall();

        if (playerCollector != null) playerCollector.CollectionBlocked = false;
        if (doorInteraction != null) doorInteraction.EntryBlocked = false;
    }

    // Al juntar o tirar algo, el paso, el aviso de la zona y la guía se ponen al día en el momento
    private void HandleInventoryChanged()
    {
        if (currentStep != Step.CollectItems)
        {
            lastMissingUnits = -1;
            return;
        }

        RefreshShortfall();
        int missingUnits = 0;
        foreach (QuestRequirements.Shortfall entry in shortfall)
            missingUnits += Mathf.Max(1, entry.Missing);

        bool gotOne = lastMissingUnits >= 0 && missingUnits < lastMissingUnits;
        lastMissingUnits = missingUnits;

        if (gotOne && shortfall.Count > 0 && inventoryClosedMessageShown)
        {
            Show("Te falta " + MissingNames() + ". Seguí la flecha.");
            TutorialUI.Instance.PulseColor(TutorialUI.GoodColor);
        }

        if (tipZone != null && tipUntil > 0f)
        {
            TutorialZone zone = tipZone;
            string here = MissingHere(zone);
            ShowTip(zone.ZoneName, zone.Tip + (here.Length > 0 ? here : " Ya juntaste lo de esta zona."),
                Mathf.Max(2f, tipUntil - Time.unscaledTime));
            tipZone = zone;
        }

        guideTimer = 0f;
    }

    private void HandleInventoryOpened()
    {
        if (currentStep != Step.CollectItems || inventoryOpenedOnce) return;
        inventoryOpenedOnce = true;
        TutorialUI.Instance.StopHudPulse("InventoryButton");

        Show("Tu canasto: click en lo que sobre para tirarlo. TAB para cerrar.");
    }

    private void HandleInventoryClosed()
    {
        if (currentStep != Step.CollectItems || !inventoryOpenedOnce || inventoryClosedMessageShown) return;
        inventoryClosedMessageShown = true;

        Show("Seguí juntando lo que titila. Con todo, volvé a la casa.");
    }

    // Entrar a la casa cierra la parte de afuera: la puerta solo se abre con todo lo necesario
    private void HandleWentInside()
    {
        if (currentStep != Step.CollectItems) return;

        currentStep = Step.CraftingIntro;
        Show(round == 1
            ? "Usá el caldero de la mesa con E para preparar la poción."
            : "Ahora el elixir: entrá al caldero con E.");
    }

    private void HandleEnteredCrafting()
    {
        if (currentStep != Step.CraftingIntro) return;

        currentStep = Step.CraftPotion;
        lastCraftingHint = null;
        lastInstruction = null;
        craftProgressTime = Time.unscaledTime;
        guideTimer = 0f; // la guía del crafteo arranca en el próximo frame
    }

    // Con el pedido preparado y empaquetado toca llevarlo al buzón.
    // Mientras tanto la guía sigue: empaquetar, o la próxima receta
    private void CheckAllPacked()
    {
        if (HomeStorage.Instance.PotionToPack != null) return;
        if (packingTable != null && packingTable.IsBusy) return;
        if (QuestRequirements.GetUncoveredQuests(questManager).Count > 0) return;

        currentStep = Step.Deliver;
        lastCraftingHint = null;
        if (doorInteraction != null) doorInteraction.EntryBlocked = false;
        Show("¡Listo! Llevá el paquete al buzón.");
    }

    private void HandleDelivered()
    {
        if (currentStep != Step.Deliver) return;
        if (!AllQuestsDelivered()) return;

        TutorialUI.Instance.Notify("¡Pedido entregado!", TutorialUI.GoodColor, 4f);

        if (round < TotalRounds)
        {
            StartNextRound();
            return;
        }

        currentStep = Step.WaitingToSleep;
        if (doorInteraction != null) doorInteraction.EntryBlocked = false;
        GameProgressManager.Instance.BreakDawn(); // en el tutorial el amanecer llega acá
        int pay = 0;
        foreach (QuestData delivered in questManager.DeliveredQuests)
            pay += delivered.MoneyReward;

        Show("Ya amaneció. Cobraste " + TutorialUI.Item(pay + " monedas") + " por los pedidos. Subí a la cama.");
    }

    // Llega otra carta: se vuelve a mirar el buzón, ahora con un pedido más largo
    private void StartNextRound()
    {
        round++;
        currentStep = Step.CheckMailbox;
        collectedMessageShown = false;
        inventoryClosedMessageShown = true;
        lastCraftingHint = null;

        if (playerCollector != null) playerCollector.CollectionBlocked = true;

        if (doorInteraction != null)
        {
            doorInteraction.EntryBlocked = true;
            doorInteraction.BlockedMessage = "Todavía no leí la carta nueva del buzón.";
        }

        if (mailbox != null) mailbox.RefreshLetters();
        Show("¡Entregado! Llegó otra carta: abrí el buzón con E.");
    }

    // Al despertar se ve cuánto se cobró: el tutorial termina recién con esa pantalla, no antes
    private void HandleSlept()
    {
        if (currentStep != Step.WaitingToSleep) return;
        currentStep = Step.Done;

        highlighter.Clear();
        TutorialUI.Instance.Hide();

        DayTransition.IntroTextShown += FinishFromIntro;
        StartCoroutine(FinishAfterTimeout());
    }

    private void FinishFromIntro()
    {
        DayTransition.IntroTextShown -= FinishFromIntro;
        FinishTutorial();
    }

    // Por si la pantalla de cobro no llega a mostrarse
    private IEnumerator FinishAfterTimeout()
    {
        yield return new WaitForSecondsRealtime(12f);
        DayTransition.IntroTextShown -= FinishFromIntro;
        FinishTutorial();
    }

    private void FinishTutorial()
    {
        if (finished) return;
        finished = true;
        currentStep = Step.Done;
        highlighter.Clear();
        TutorialUI.Instance.Hide();
        TutorialModeFlag.IsActive = false;
        GameSettings.TutorialCompleted = true;
        Time.timeScale = 1f;

        LoadingScreen.Load(mainMenuSceneName);
    }

    private void Show(string text)
    {
        objective = text;
        lastMessageTime = Time.unscaledTime;
        TutorialUI.Instance.Show(Title, text);
    }

    // Aviso de una zona o pista: sale como Tip en el cartelito del pedido, a la izquierda, y el objetivo sigue a la vista
    private void ShowTip(string title, string text, float seconds)
    {
        tipZone = null;
        tipUntil = Time.unscaledTime + seconds;
        lastMessageTime = Time.unscaledTime;
        lastTipTitle = title;
        lastTipText = text;
        TutorialUI.Instance.ShowTip(title, text);
    }

    // Tecla H: vuelve a marcar el objetivo y repite el último aviso de zona o pista
    private void RepeatLastNotice()
    {
        lastMessageTime = Time.unscaledTime;
        assistUntil = Time.unscaledTime + assistDuration;
        TutorialUI.Instance.Pulse();

        bool outside = GameProgressManager.Instance != null && GameProgressManager.Instance.IsOutside;
        if (outside && !string.IsNullOrEmpty(lastTipText))
            ShowTip(lastTipTitle, lastTipText, zoneTipDuration);
    }

    private void UpdateMessageTimers()
    {
        if (currentStep == Step.Done) return;

        float now = Time.unscaledTime;

        if (tipUntil > 0f && now >= tipUntil)
        {
            tipUntil = 0f;
            tipZone = null;
            TutorialUI.Instance.HideTip();
            return;
        }

        if (tipUntil > 0f || now - lastMessageTime < idleHintDelay) return;

        lastMessageTime = now;
        string hint = BuildIdleHint();
        if (!string.IsNullOrEmpty(hint)) ShowTip(null, hint, zoneTipDuration);
    }

    // ---------------------------------------------------------------- Guía visual

    // Decide qué titila según el paso actual (y en el crafteo, también qué indicación mostrar).
    private void RefreshGuide()
    {
        guideTarget = null;
        RefreshShortfall();
        CheckForRegression();

        switch (currentStep)
        {
            case Step.Movement:
                highlighter.Add(downstairs);
                break;

            case Step.GoOutside:
                highlighter.Add(doorExit);
                guideTarget = doorExit != null ? doorExit.transform : null;
                break;

            case Step.CheckMailbox:
                highlighter.Add(mailbox);
                guideTarget = mailbox != null ? mailbox.transform : null;
                break;

            case Step.CollectItems:
                if (collectedMessageShown)
                {
                    highlighter.Add(doorInteraction);
                    guideTarget = doorInteraction != null ? doorInteraction.transform : null;
                }
                else if (!GameProgressManager.Instance.IsOutside)
                {
                    // Se volvió atrás estando adentro: primero hay que soltar la mesa y salir
                    if (craftingRoom != null && craftingRoom.IsInside) highlighter.Add(craftingRoom);
                    else highlighter.Add(doorExit);
                }
                else
                {
                    guideTarget = NearestMissingCollectible()?.transform;
                    HighlightMissingCollectibles();
                }
                break;

            case Step.CraftingIntro:
                highlighter.Add(craftingRoom);
                break;

            case Step.CraftPotion:
                GuideCrafting();
                CheckAllPacked();
                break;

            case Step.Deliver:
                if (GameProgressManager.Instance.IsOutside)
                {
                    highlighter.Add(mailbox);
                    guideTarget = mailbox != null ? mailbox.transform : null;
                }
                else
                {
                    highlighter.Add(doorExit);
                }
                break;

            case Step.WaitingToSleep:
                if (GameProgressManager.Instance.IsOutside)
                {
                    highlighter.Add(doorInteraction);
                    guideTarget = doorInteraction != null ? doorInteraction.transform : null;
                }
                else
                {
                    highlighter.Add(upstairs);
                    highlighter.Add(bed);
                }
                break;
        }

        if (craftingRoom != null) TutorialUI.Instance.SetCompact(craftingRoom.IsInside);

        highlighter.Apply();
        CheckZones();
        RefreshChecklist();
    }

    // En la casa, si lo que hay ya no alcanza para la receta (se procesó de más o se perdió algo),
    // el pedido vuelve al paso 1. Se espera un momento para no confundir con algo que está en proceso.
    private void CheckForRegression()
    {
        bool inCrafting = currentStep == Step.CraftingIntro || currentStep == Step.CraftPotion;
        bool busy = (craftingRoom != null && craftingRoom.IsBusy)
            || (packingTable != null && packingTable.IsBusy)
            || (showcase != null && showcase.IsPlaying)
            || HomeStorage.Instance.PotionToPack != null;

        if (!inCrafting || busy || shortfall.Count == 0)
        {
            shortfallTicks = 0;
            return;
        }

        shortfallTicks++;
        if (shortfallTicks >= 4)
            RegressToCollecting();
    }

    // ---------------------------------------------------------------- Zonas, lista de pasos y flecha

    // Primera vez que el jugador pisa una minizona: el cartel cuenta qué hay ahí
    private void CheckZones()
    {
        if (zones == null || playerCollector == null) return;
        if (currentStep == Step.Movement || currentStep == Step.GoOutside || currentStep == Step.Done) return;
        if (!GameProgressManager.Instance.IsOutside) return;

        Vector3 position = playerCollector.transform.position;

        foreach (TutorialZone zone in zones)
        {
            if (zone == null || zone.Visited || string.IsNullOrWhiteSpace(zone.Tip)) continue;
            if (!zone.Contains(position)) continue;

            zone.Visited = true;
            ShowTip(zone.ZoneName, zone.Tip + MissingHere(zone), zoneTipDuration);
            tipZone = zone;
            return;
        }
    }

    // Qué de lo que le falta al jugador se consigue en esta zona (vacío si nada)
    private string MissingHere(TutorialZone zone)
    {
        if (currentStep != Step.CollectItems || collectedMessageShown) return "";

        List<string> names = new List<string>();
        foreach (ItemData item in GetMissingItems())
        {
            if (zone.Hosts(item))
                names.Add(TutorialUI.Item(item.DisplayName));
        }

        return names.Count == 0 ? "" : " Acá te falta: " + string.Join(", ", names) + ".";
    }

    // El cartelito de la izquierda lleva el pedido y el Tip; los pasos van en el título del cartel de abajo
    private void RefreshChecklist()
    {
        QuestData quest = CurrentQuest;
        bool visible = quest != null && currentStep >= Step.CheckMailbox && currentStep != Step.Done
            && !(craftingRoom != null && craftingRoom.IsInside);

        TutorialUI.Instance.SetChecklistVisible(visible);
        if (visible)
            TutorialUI.Instance.SetChecklistTitle($"Pedido {round} de {TotalRounds}: {quest.MissionName}");

        RefreshStepIndex();
    }

    private static readonly string[] StepNames =
    {
        "Juntar los ingredientes",
        "Preparar la poción",
        "Empaquetarla",
        "Dejarla en el buzón"
    };

    // Recién con el pedido aceptado aparece el índice: 1 juntar, 2 preparar, 3 empaquetar, 4 entregar
    private void RefreshStepIndex()
    {
        int step = 0;

        switch (currentStep)
        {
            case Step.CollectItems:
                step = 1;
                break;

            case Step.CraftingIntro:
                step = 2;
                break;

            case Step.CraftPotion:
                bool packing = HomeStorage.Instance.PotionToPack != null || (packingTable != null && packingTable.IsBusy);
                step = packing ? 3 : 2;
                break;

            case Step.Deliver:
                step = 4;
                break;
        }

        TutorialUI.Instance.SetStep(step == 0 ? null : $"Paso {step} de {StepNames.Length} · {StepNames[step - 1]}");
        AnnounceStepChange(step);
    }

    // Avisa con un cartel cuando se completa un paso y cuando hay que volver a uno anterior
    private void AnnounceStepChange(int step)
    {
        if (step == shownStep) return;

        if (step == 0)
        {
            highestStep = 0;
        }
        else if (regressed && step < shownStep)
        {
            TutorialUI.Instance.Notify($"Volviste al paso {step}: {StepNames[step - 1]}", TutorialUI.WarnColor, 4.5f);
            TutorialUI.Instance.FlashStep(TutorialUI.WarnColor);
            highestStep = step;
        }
        else if (shownStep > 0 && step > highestStep)
        {
            TutorialUI.Instance.Notify($"¡Paso {shownStep} completo!", TutorialUI.GoodColor);
            TutorialUI.Instance.FlashStep(TutorialUI.GoodColor);
            highestStep = step;
        }
        else if (shownStep == 0)
        {
            highestStep = step;
        }

        regressed = false;
        shownStep = step;
    }

    // Flecha en el borde de la pantalla hacia el objetivo cuando está fuera de vista o lejos
    private void UpdateArrow()
    {
        Camera view = Camera.main;
        bool outside = GameProgressManager.Instance != null && GameProgressManager.Instance.IsOutside;

        if (guideTarget == null || view == null || !outside || currentStep == Step.Done)
        {
            TutorialUI.Instance.SetArrow(false, Vector2.zero, 0f, null);
            return;
        }

        Vector3 origin = playerCollector != null ? playerCollector.transform.position : view.transform.position;
        float distance = Vector3.Distance(origin, guideTarget.position);

        Vector3 point = view.WorldToViewportPoint(guideTarget.position);
        bool inFront = point.z > 0f;
        bool onScreen = inFront && point.x > 0.04f && point.x < 0.96f && point.y > 0.06f && point.y < 0.94f;

        if (onScreen && distance < arrowMinDistance)
        {
            TutorialUI.Instance.SetArrow(false, Vector2.zero, 0f, null);
            return;
        }

        string label = Mathf.RoundToInt(distance) + " m";

        if (onScreen)
        {
            TutorialUI.Instance.SetArrow(true, new Vector2(point.x, Mathf.Min(point.y + 0.08f, 0.92f)), 180f, label);
            return;
        }

        Vector2 direction = new Vector2(point.x - 0.5f, point.y - 0.5f);
        if (!inFront) direction = -direction;
        if (direction.sqrMagnitude < 0.0001f) direction = Vector2.down;

        float scale = Mathf.Min(0.4f / Mathf.Max(Mathf.Abs(direction.x), 0.0001f), 0.38f / Mathf.Max(Mathf.Abs(direction.y), 0.0001f));
        Vector2 edge = new Vector2(0.5f, 0.5f) + direction * scale;
        edge.x = Mathf.Clamp(edge.x, 0.06f, 0.94f);
        edge.y = Mathf.Clamp(edge.y, 0.1f, 0.9f);

        float angle = Mathf.Atan2(direction.x * view.aspect, direction.y) * Mathf.Rad2Deg;
        TutorialUI.Instance.SetArrow(true, edge, angle, label);
    }

    // Pista más concreta cuando el jugador lleva un rato sin avanzar
    private string BuildIdleHint()
    {
        if (currentStep == Step.CheckMailbox)
            return "Acercate al buzón y pulsá E para leer la carta.";

        if (currentStep != Step.CollectItems || collectedMessageShown) return null;

        Collectible target = NearestMissingCollectible();
        if (target == null || target.Item == null) return null;

        string place = "";
        if (zones != null)
        {
            foreach (TutorialZone zone in zones)
            {
                if (zone != null && zone.Hosts(target.Item))
                {
                    place = " " + zone.Place;
                    break;
                }
            }
        }

        Camera view = Camera.main;
        string direction = view != null && playerCollector != null
            ? ", " + DirectionWord(playerCollector.transform.position, target.transform.position, view)
            : "";

        return "Te falta " + TutorialUI.Item(target.Item.DisplayName) + ": buscalo" + place + direction + ".";
    }

    private static string DirectionWord(Vector3 from, Vector3 to, Camera view)
    {
        Vector3 forward = view.transform.forward;
        forward.y = 0f;
        Vector3 offset = to - from;
        offset.y = 0f;
        if (forward.sqrMagnitude < 0.001f || offset.sqrMagnitude < 0.001f) return "cerca";

        float angle = Vector3.SignedAngle(forward, offset, Vector3.up);
        if (Mathf.Abs(angle) < 45f) return "hacia adelante";
        if (Mathf.Abs(angle) > 135f) return "a tu espalda";
        return angle > 0f ? "a tu derecha" : "a tu izquierda";
    }

    // Cuando faltan cosas de varias zonas, la flecha las recorre en orden y no salta a la que quede más cerca
    private int RouteOrderOf(ItemData item)
    {
        int order = int.MaxValue;

        if (zones != null)
        {
            foreach (TutorialZone zone in zones)
                if (zone != null && zone.Hosts(item) && zone.RouteOrder < order)
                    order = zone.RouteOrder;
        }

        return order;
    }

    // El próximo ingrediente que falta: primero el de la zona que toca y, dentro de ella, el más cercano al jugador
    private Collectible NearestMissingCollectible()
    {
        HashSet<ItemData> missing = GetMissingItems();
        if (missing.Count == 0) return null;

        if (collectibles == null)
            collectibles = FindObjectsByType<Collectible>(FindObjectsSortMode.None);

        int firstOrder = int.MaxValue;
        foreach (ItemData item in missing)
            firstOrder = Mathf.Min(firstOrder, RouteOrderOf(item));

        Vector3 origin = playerCollector != null ? playerCollector.transform.position : Vector3.zero;
        Collectible best = null;
        float bestDistance = float.MaxValue;

        foreach (Collectible collectible in collectibles)
        {
            if (collectible == null || collectible.IsCollected) continue;
            if (collectible.Item == null || !missing.Contains(collectible.Item)) continue;
            if (RouteOrderOf(collectible.Item) != firstOrder) continue;

            float distance = (collectible.transform.position - origin).sqrMagnitude;
            if (distance >= bestDistance) continue;

            bestDistance = distance;
            best = collectible;
        }

        return best;
    }

    private void HighlightMissingCollectibles()
    {
        HashSet<ItemData> missing = GetMissingItems();
        if (missing.Count == 0) return;

        if (collectibles == null)
            collectibles = FindObjectsByType<Collectible>(FindObjectsSortMode.None);

        Vector3 playerPosition = playerCollector != null ? playerCollector.transform.position : Vector3.zero;
        List<Collectible> candidates = new List<Collectible>();

        foreach (Collectible collectible in collectibles)
        {
            if (collectible == null || collectible.IsCollected) continue;
            if (collectible.Item == null || !missing.Contains(collectible.Item)) continue;
            if (playerCollector != null && Vector3.Distance(playerPosition, collectible.transform.position) > collectibleHighlightRadius) continue;

            candidates.Add(collectible);
        }

        // Solo titilan los más cercanos (y el de la flecha): si titila todo el bosque, no se distingue nada
        candidates.Sort((a, b) => (a.transform.position - playerPosition).sqrMagnitude
            .CompareTo((b.transform.position - playerPosition).sqrMagnitude));

        for (int i = 0; i < candidates.Count && i < maxHighlightedCollectibles; i++)
            highlighter.Add(candidates[i]);

        if (guideTarget != null)
            highlighter.Add(guideTarget.GetComponent<Collectible>());
    }

    // Ítems que piden los pedidos todavía sin poción y que el jugador aún no juntó (ver RefreshShortfall).
    private HashSet<ItemData> GetMissingItems()
    {
        HashSet<ItemData> missing = new HashSet<ItemData>();
        foreach (QuestRequirements.Shortfall entry in shortfall)
            missing.Add(entry.Item);

        return missing;
    }

    // ---------------------------------------------------------------- Guía del crafteo

    private void GuideCrafting()
    {
        if (craftingRoom == null) return;

        // De a una: antes de seguir hay que empaquetarla
        if (packingTable != null && (packingTable.IsBusy || HomeStorage.Instance.PotionToPack != null))
        {
            if (packingTable.IsBusy || craftingRoom.IsBusy) return;

            if (craftingRoom.IsInside)
            {
                highlighter.Add(craftingRoom);
                ShowCraftingHint("¡Lista! Salí de la mesa con E para empaquetarla.", HintKind.Good);
                return;
            }

            highlighter.Add(packingTable);
            ShowCraftingHint("Empaquetala en la mesita con E.");
            return;
        }

        if (!craftingRoom.IsInside)
        {
            highlighter.Add(craftingRoom);
            ShowCraftingHint("Volvé al caldero con E para seguir.");
            return;
        }

        // Mientras algo se está moliendo, cortando o revolviendo no hay nada que indicar
        if (craftingRoom.Table.Service == null || craftingRoom.IsBusy) return;

        PotionData target = GetTargetPotion();
        if (target == null)
        {
            ShowCraftingHint("¡Muy bien! Ya tenés todas las pociones.");
            return;
        }

        // Con la tarjeta del pedido a la vista, desde la segunda ronda el paso a paso queda guardado:
        // sale con H o si el jugador lleva un rato sin avanzar
        bool assisted = Guided;
        markCrafting = assisted;
        string instruction = BuildCraftingInstruction(target, out bool blocking);
        markCrafting = false;

        float now = Time.unscaledTime;
        if (instruction != lastInstruction)
        {
            lastInstruction = instruction;
            craftProgressTime = now;
        }

        if (!assisted && now - craftProgressTime >= craftingIdleAssist)
            assistUntil = now + assistDuration;

        bool showInstruction = assisted || blocking;
        HintKind kind = showInstruction && (instructionWarn || blocking) ? HintKind.Warn
            : showInstruction && instruction.StartsWith("¡Está todo") ? HintKind.Good
            : HintKind.Normal;
        ShowCraftingHint(showInstruction ? instruction : "Armalo según el pedido de la esquina. H: pista.", kind);
    }

    private PotionData GetTargetPotion()
    {
        foreach (QuestData quest in QuestRequirements.GetUncoveredQuests(questManager))
        {
            if (quest.Potion != null)
                return quest.Potion;
        }

        return null;
    }

    // Indica el próximo paso para la receta y hace titilar lo que hay que tocar.
    // blocking: falta un ingrediente que ya no está en la casa; eso se avisa siempre
    private string BuildCraftingInstruction(PotionData target, out bool blocking)
    {
        blocking = false;
        instructionWarn = false;
        CraftingTable table = craftingRoom.Table;
        ItemContainer pantry = table.Service.Pantry;
        ItemContainer pot = table.Service.Cauldron;
        Dictionary<ItemKey, int> required = target.GetRequirements();

        // 1) Algo en el caldero que no va (o de más)
        foreach (KeyValuePair<ItemKey, int> pair in pot.Contents)
        {
            required.TryGetValue(pair.Key, out int needed);
            if (pair.Value <= needed) continue;

            foreach (InteractableOutline outline in table.Cauldron.OutlinesOf(pair.Key))
                Mark(outline);

            instructionWarn = true;
            return $"Sobra {TutorialUI.Item(pair.Key.DisplayName)}: click encima para sacarlo.";
        }

        // 2) El primer ingrediente que falta, en el orden de la receta
        foreach (PotionIngredient ingredient in target.Ingredients)
        {
            if (ingredient == null || ingredient.Item == null) continue;

            ItemKey key = ingredient.Key;
            required.TryGetValue(key, out int total);
            int missing = total - pot.Count(key);
            if (missing <= 0) continue;

            string amount = missing > 1 ? $" (faltan {missing})" : "";

            if (pantry.Count(key) > 0)
            {
                HighlightSlot(key);
                string extra = key.State == ItemState.Raw ? " Va sin procesar." : "";
                return $"Click en {TutorialUI.Item(key.DisplayName)} para echarlo al caldero{amount}.{extra}";
            }

            ItemKey raw = ItemKey.Raw(key.Item);
            if (key.State == ItemState.Processed && pantry.Count(raw) > 0)
            {
                HighlightSlot(raw);
                Mark(table.FindStation(key.Item.Table));

                string where = key.Item.Table == TableType.Mortar ? "al mortero para molerlo" : "a la tabla de picar para cortarlo";
                return $"Arrastrá {TutorialUI.Item(raw.DisplayName)} {where}{amount}.";
            }

            blocking = true;
            return $"No te queda {TutorialUI.Item(key.Item.DisplayName)}: salí a recolectarlo.";
        }

        // 3) Está todo: a revolver
        Mark(table.Ladle);
        return "¡Está todo! Click en el cucharón para revolver.";
    }

    private void HighlightSlot(ItemKey key)
    {
        IngredientSlot slot = craftingRoom.Table.FindSlot(key);
        if (slot == null) return;

        foreach (InteractableOutline outline in slot.Outlines)
            Mark(outline);
    }

    // Lo que titila dentro de la mesa solo se marca mientras la ayuda está activa
    private void Mark(InteractableOutline outline)
    {
        if (markCrafting) highlighter.Add(outline);
    }

    private void Mark(Component owner)
    {
        if (markCrafting) highlighter.Add(owner);
    }

    // La primera ronda guía todo; después, solo si el jugador lo pide con H o se traba
    private bool Guided => round == 1 || Time.unscaledTime < assistUntil;

    private enum HintKind { Normal, Good, Warn }

    private void ShowCraftingHint(string text, HintKind kind = HintKind.Normal)
    {
        if (text == lastCraftingHint) return;

        lastCraftingHint = text;
        Show(text);

        if (kind == HintKind.Good) TutorialUI.Instance.PulseColor(TutorialUI.GoodColor);
        else if (kind == HintKind.Warn) TutorialUI.Instance.PulseColor(TutorialUI.WarnColor);
    }
}
