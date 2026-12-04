using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Game.Collectibles;
using UnityEngine;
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
    [Tooltip("Cada cuánto se recalcula qué titila y qué indicación mostrar.")]
    [SerializeField] private float guideRefreshInterval = 0.2f;
    [Tooltip("Segundos que se queda el cartel de una zona antes de volver al objetivo.")]
    [SerializeField] private float zoneTipDuration = 9f;
    [Tooltip("Segundos sin ningún mensaje nuevo para repetir una pista más concreta.")]
    [SerializeField] private float idleHintDelay = 25f;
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
    private Collectible[] collectibles;
    private TutorialZone[] zones;
    private float guideTimer;
    private string lastCraftingHint;

    // Mensaje del objetivo actual, el cartel de zona que lo tapa un rato y la última vez que algo cambió
    private string objective;
    private float tipUntil;
    private float lastMessageTime;
    private Transform guideTarget;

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
        zones = FindObjectsByType<TutorialZone>(FindObjectsSortMode.None);
        if (mailbox != null) mailbox.OnDelivered += HandleDelivered;

        DialogueUI.Instance.SetCompact();
        Show("Movete con WASD, mirá con el mouse y usá con E lo que se ilumine. Empezá bajando las escaleras.");
    }

    private void Update()
    {
        if (currentStep == Step.CollectItems && doorInteraction != null)
        {
            bool hasAll = HasAllQuestMaterials();
            doorInteraction.EntryBlocked = !hasAll;
            doorInteraction.BlockedMessage = "Todavía me falta recolectar ingredientes para mi pedido.";

            if (hasAll && !collectedMessageShown)
            {
                collectedMessageShown = true;
                Show("¡Ya tenés todo! Volvé a la casa para preparar la poción.");
            }
        }

        if (upstairs != null)
        {
            bool inCraftingPhase = currentStep == Step.CraftingIntro
                || currentStep == Step.CraftPotion
                || currentStep == Step.Deliver;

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

        TutorialUI.Instance.SetSuppressed(OrderScreenUI.IsOpen || ActiveOrdersUI.IsOpen || BookController.IsOpen);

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
            return "Empaquetá la poción antes de acostarte.";

        if (QuestRequirements.GetUncoveredQuests(questManager).Count > 0)
            return "Prepará la poción antes de acostarte.";

        return "Dejá el paquete en el buzón antes de acostarte.";
    }

    private bool HasAllQuestMaterials() => QuestRequirements.HasAllMaterials(questManager, inventory);

    private bool AllQuestsDelivered()
    {
        foreach (QuestData quest in questManager.ActiveQuests)
        {
            if (!questManager.PendingDeliveries.Contains(quest))
                return false;
        }

        return true;
    }

    private void OnEnable()
    {
        if (downstairs != null) downstairs.OnUsed += HandleWentDownstairs;
        if (doorExit != null) doorExit.OnUsed += HandleWentOutside;
        if (questManager != null) questManager.OnQuestsChanged += HandleQuestsChanged;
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
        Show("¡Bien! Salí por la puerta: afuera están el buzón y los ingredientes.");
    }

    private void HandleWentOutside()
    {
        if (currentStep != Step.GoOutside) return;

        currentStep = Step.CheckMailbox;
        Show("Mirá el buzón y pulsá E: hay una carta con tu primer pedido. Cada pedido es una poción para preparar.");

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

        if (round == 1)
        {
            Show("Pedido aceptado. Juntá con E la "
                + TutorialUI.Item("fruta naranja") + " y la " + TutorialUI.Item("fruta roja")
                + " del bosque: titilan. Con TAB abrís tu canasto.");
        }
        else
        {
            Show("Este pide un ingrediente de cada zona. La flecha amarilla te lleva de una en una, empezando por la más cercana a la casa. "
                + "Si dudás dónde está algo, pulsá K y mirá el Compendio.");
        }

        if (playerCollector != null) playerCollector.CollectionBlocked = false;
        if (doorInteraction != null) doorInteraction.EntryBlocked = false;
    }

    private void HandleInventoryOpened()
    {
        if (currentStep != Step.CollectItems || inventoryOpenedOnce) return;
        inventoryOpenedOnce = true;

        Show("Este es tu canasto: hacé click en lo que no sirva para tirarlo. Cerralo con TAB.");
    }

    private void HandleInventoryClosed()
    {
        if (currentStep != Step.CollectItems || !inventoryOpenedOnce || inventoryClosedMessageShown) return;
        inventoryClosedMessageShown = true;

        Show("Seguí juntando lo que titila. Cuando tengas todo, volvé a la casa.");
    }

    // Entrar a la casa cierra la parte de afuera: la puerta solo se abre con todo lo necesario
    private void HandleWentInside()
    {
        if (currentStep != Step.CollectItems) return;

        currentStep = Step.CraftingIntro;
        Show(round == 1
            ? "A preparar la poción: mirá el caldero de la mesa y pulsá E."
            : "Ahora el elixir: ya sabés cómo. Entrá al caldero de la mesa con E.");
    }

    private void HandleEnteredCrafting()
    {
        if (currentStep != Step.CraftingIntro) return;

        currentStep = Step.CraftPotion;
        lastCraftingHint = null;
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
        Show("¡Todo empaquetado! Salí de casa y dejá el paquete en el buzón.");
    }

    private void HandleDelivered()
    {
        if (currentStep != Step.Deliver) return;
        if (!AllQuestsDelivered()) return;

        if (round < TotalRounds)
        {
            StartNextRound();
            return;
        }

        currentStep = Step.WaitingToSleep;
        if (doorInteraction != null) doorInteraction.EntryBlocked = false;
        GameProgressManager.Instance.BreakDawn(); // en el tutorial el amanecer llega acá
        int pay = 0;
        foreach (QuestData delivered in questManager.PendingDeliveries)
            pay += delivered.MoneyReward;

        Show("Ya amaneció, y solo se duerme de día. Tus pedidos te dan " + TutorialUI.Item(pay + " monedas")
            + ", que cobrás al despertar. En la partida, juntá pronto el ingrediente especial de tu poción del sueño pesado… o ya vas a ver. Subí y andá a la cama.");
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
        Show("¡Entregado! Te llegó otra carta: volvé a mirar el buzón con E y aceptá el segundo pedido.");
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
        Time.timeScale = 1f;

        SceneManager.LoadScene(mainMenuSceneName);
    }

    private void Show(string text)
    {
        objective = text;
        tipUntil = 0f;
        lastMessageTime = Time.unscaledTime;
        TutorialUI.Instance.Show(Title, text);
    }

    // Cartel de una zona: tapa el objetivo un rato y después vuelve
    private void ShowTemporary(string title, string text, float seconds)
    {
        tipUntil = Time.unscaledTime + seconds;
        lastMessageTime = Time.unscaledTime;
        TutorialUI.Instance.Show(title, text);
    }

    private void UpdateMessageTimers()
    {
        if (currentStep == Step.Done) return;

        float now = Time.unscaledTime;

        if (tipUntil > 0f && now >= tipUntil)
        {
            tipUntil = 0f;
            if (!string.IsNullOrEmpty(objective))
                TutorialUI.Instance.Show(Title, objective);
            return;
        }

        if (tipUntil > 0f || now - lastMessageTime < idleHintDelay) return;

        lastMessageTime = now;
        string hint = BuildIdleHint();
        if (!string.IsNullOrEmpty(hint)) ShowTemporary(Title, hint, zoneTipDuration);
    }

    // ---------------------------------------------------------------- Guía visual

    // Decide qué titila según el paso actual (y en el crafteo, también qué indicación mostrar).
    private void RefreshGuide()
    {
        guideTarget = null;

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
                else
                {
                    HighlightMissingCollectibles();
                    guideTarget = NearestMissingCollectible()?.transform;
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
            ShowTemporary(zone.ZoneName, zone.Tip, zoneTipDuration);
            return;
        }
    }

    private void RefreshChecklist()
    {
        QuestData quest = CurrentQuest;
        bool visible = quest != null && currentStep >= Step.CheckMailbox && currentStep != Step.Done
            && !(craftingRoom != null && craftingRoom.IsInside);

        TutorialUI.Instance.SetChecklistVisible(visible);
        if (!visible) return;

        CountIngredients(out int have, out int need);

        bool covered = quest.Potion != null && !QuestRequirements.GetUncoveredQuests(questManager).Contains(quest);
        bool packed = quest.Potion != null && HomeStorage.Instance.Packages.Contains(quest.Potion);
        bool delivered = questManager.PendingDeliveries.Contains(quest);
        bool afterCrafting = currentStep >= Step.Deliver;
        bool collected = currentStep >= Step.CraftingIntro;

        List<string> lines = new List<string>
        {
            "Aceptar el pedido en el buzón",
            currentStep == Step.CollectItems ? $"Juntar los ingredientes ({have}/{need})" : "Juntar los ingredientes",
            "Preparar la poción en el caldero",
            "Empaquetarla en la mesita",
            "Dejarla en el buzón"
        };

        List<bool> done = new List<bool>
        {
            currentStep > Step.CheckMailbox,
            collected,
            collected && (covered || afterCrafting),
            collected && (packed || afterCrafting),
            delivered || currentStep >= Step.WaitingToSleep
        };

        if (round == TotalRounds)
        {
            lines.Add("Ir a dormir a tu cama");
            done.Add(currentStep == Step.Done);
        }

        TutorialUI.Instance.SetChecklist($"Pedido {round} de {TotalRounds}: {quest.MissionName}", lines, done);
    }

    private void CountIngredients(out int have, out int need)
    {
        have = 0;
        need = 0;

        QuestData quest = CurrentQuest;
        if (quest == null || quest.Potion == null) return;

        foreach (KeyValuePair<ItemData, int> pair in QuestRequirements.GetItemTotals(quest.Potion))
        {
            need += pair.Value;
            have += Mathf.Min(pair.Value, QuestRequirements.GetOwned(pair.Key, inventory));
        }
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
            return "Acercate al " + TutorialUI.Item("buzón") + " y pulsá E para leer la carta.";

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

        return "¿Te perdiste? Te falta " + TutorialUI.Item(target.Item.DisplayName) + ": buscalo" + place + direction + ". Seguí la flecha amarilla.";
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

        foreach (Collectible collectible in collectibles)
        {
            if (collectible == null || collectible.IsCollected) continue;
            if (collectible.Item == null || !missing.Contains(collectible.Item)) continue;
            if (playerCollector != null && Vector3.Distance(playerPosition, collectible.transform.position) > collectibleHighlightRadius) continue;

            highlighter.Add(collectible);
        }
    }

    // Ítems que piden los pedidos todavía sin poción y que el jugador aún no juntó.
    private HashSet<ItemData> GetMissingItems()
    {
        Dictionary<ItemData, int> needed = new Dictionary<ItemData, int>();

        foreach (QuestData quest in QuestRequirements.GetUncoveredQuests(questManager))
        {
            foreach (KeyValuePair<ItemData, int> pair in QuestRequirements.GetItemTotals(quest.Potion))
            {
                needed.TryGetValue(pair.Key, out int current);
                needed[pair.Key] = current + pair.Value;
            }
        }

        HashSet<ItemData> missing = new HashSet<ItemData>();
        foreach (KeyValuePair<ItemData, int> pair in needed)
        {
            if (QuestRequirements.GetOwned(pair.Key, inventory) < pair.Value)
                missing.Add(pair.Key);
        }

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
                ShowCraftingHint("¡Poción lista! Salí de la mesa con E: hay que empaquetarla.");
                return;
            }

            highlighter.Add(packingTable);
            ShowCraftingHint("Mirá la mesita de empaquetado y pulsá E.");
            return;
        }

        if (!craftingRoom.IsInside)
        {
            highlighter.Add(craftingRoom);
            ShowCraftingHint("Mirá el caldero de la mesa y pulsá E para seguir preparando.");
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

        string instruction = BuildCraftingInstruction(target);

        ShowCraftingHint(instruction);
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
    private string BuildCraftingInstruction(PotionData target)
    {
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
                highlighter.Add(outline);

            return $"Sobra {TutorialUI.Item(pair.Key.DisplayName)} en el caldero: hacé click encima para sacarlo.";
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
                return $"Hacé click en {TutorialUI.Item(key.DisplayName)} para echarlo al caldero{amount}.{extra}";
            }

            ItemKey raw = ItemKey.Raw(key.Item);
            if (key.State == ItemState.Processed && pantry.Count(raw) > 0)
            {
                HighlightSlot(raw);
                highlighter.Add(table.FindStation(key.Item.Table));

                string where = key.Item.Table == TableType.Mortar ? "al mortero para molerlo" : "a la tabla de picar para cortarlo";
                return $"Arrastrá {TutorialUI.Item(raw.DisplayName)} {where}{amount}.";
            }

            return $"No te queda {TutorialUI.Item(key.Item.DisplayName)}: salí a recolectarlo.";
        }

        // 3) Está todo: a revolver
        highlighter.Add(table.Ladle);
        return "¡Está todo! Hacé click en el cucharón para preparar la poción.";
    }

    private void HighlightSlot(ItemKey key)
    {
        IngredientSlot slot = craftingRoom.Table.FindSlot(key);
        if (slot == null) return;

        foreach (InteractableOutline outline in slot.Outlines)
            highlighter.Add(outline);
    }

    private void ShowCraftingHint(string text)
    {
        if (text == lastCraftingHint) return;

        lastCraftingHint = text;
        Show(text);
    }
}
