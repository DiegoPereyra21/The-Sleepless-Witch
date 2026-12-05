using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Cartas del buzón: una por pedido, apiladas. Hay que decidir la de arriba (aceptar o rechazar) para ver la siguiente.
// Cerrar sale del buzón sin decidir nada: las cartas que quedan siguen guardadas.
[RequireComponent(typeof(UIDocument))]
public class OrderScreenUI : MonoBehaviour
{
    private const float FlyOutSeconds = 0.4f;
    private const int VisibleBehind = 3;

    [Tooltip("UI/HUD/OrderScreen.uxml: de acá sale cada carta")]
    [SerializeField] private VisualTreeAsset letterTemplate;

    public static OrderScreenUI Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.isOpen;

    private readonly GamePauseScope pauseScope = new GamePauseScope();
    private readonly List<Card> cards = new List<Card>(); // la primera es la de arriba

    private VisualElement overlay;
    private VisualElement stack;
    private Button closeButton;
    private Label counter;

    private Mailbox mailbox;
    private bool isOpen;
    private bool busy;
    private int totalLetters;
    private int decidedLetters;

    // Carta que se abre desde la lista de pedidos: solo se lee, no se acepta ni se rechaza
    private bool readOnly;
    private Action onClosed;

    private class Card
    {
        public QuestData Letter;
        public Mailbox.StoryNote? Note; // carta sin pedido: solo se lee
        public VisualElement Panel;
        public Button Accept;
        public Button Reject;
    }

    private void OnEnable()
    {
        Instance = this;

        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        overlay = root.Q<VisualElement>("OrderScreen");
        closeButton = root.Q<Button>("CloseOrdersButton");
        counter = root.Q<Label>("CardCounter");

        // La carta del documento es solo el molde: las que se ven se arman con la plantilla
        overlay.Q<VisualElement>("LetterPanel")?.RemoveFromHierarchy();

        stack = new VisualElement { name = "CardStack", pickingMode = PickingMode.Ignore };
        stack.style.position = Position.Absolute;
        stack.style.left = stack.style.top = stack.style.right = stack.style.bottom = 0;
        overlay.Insert(0, stack);

        closeButton.clicked += Close;
        overlay.style.display = DisplayStyle.None;
        isOpen = false;
    }

    private void OnDisable()
    {
        if (isOpen) Close();
        if (closeButton != null) closeButton.clicked -= Close;
        if (Instance == this) Instance = null;
    }

    public static bool CloseIfOpen()
    {
        if (!IsOpen) return false;
        Instance.Close();
        return true;
    }

    public void Open(Mailbox source)
    {
        if (isOpen || !source.HasMail) return;

        mailbox = source;
        isOpen = true;
        busy = false;
        readOnly = false;
        decidedLetters = 0;

        stack.Clear();
        cards.Clear();
        // Primero las noticias de las historias, después los pedidos
        foreach (Mailbox.StoryNote note in source.Notes)
            cards.Add(BuildCard(note.Quest, note));
        foreach (QuestData letter in source.Letters)
            cards.Add(BuildCard(letter, null));

        totalLetters = cards.Count;

        // Se agregan al revés para que la primera quede adelante
        for (int i = cards.Count - 1; i >= 0; i--)
            stack.Add(cards[i].Panel);

        Arrange(false);
        overlay.style.display = DisplayStyle.Flex;
        pauseScope.Begin();
    }

    // Muestra la carta de un pedido ya aceptado, sin botones de decisión. "closed" se llama al cerrarla.
    public void ShowLetter(QuestData quest, Action closed)
    {
        if (isOpen || quest == null) return;

        mailbox = null;
        isOpen = true;
        busy = false;
        readOnly = true;
        onClosed = closed;
        decidedLetters = 0;

        stack.Clear();
        cards.Clear();

        Card card = BuildCard(quest, null);
        cards.Add(card);
        stack.Add(card.Panel);
        totalLetters = 1;

        Arrange(false);
        overlay.style.display = DisplayStyle.Flex;
        // La lista de pedidos que la abrió ya tiene el juego en pausa: la carta no vuelve a pausar ni a soltar nada
    }

    // Cierra la carta de solo lectura sin avisar a quien la abrió (por ejemplo, porque se cierra la lista entera)
    public static void CloseReadOnly()
    {
        if (!IsOpen || !Instance.readOnly) return;

        Instance.onClosed = null;
        Instance.Close();
    }

    public void Close()
    {
        if (!isOpen) return;

        isOpen = false;
        overlay.style.display = DisplayStyle.None;
        stack.Clear();
        cards.Clear();
        if (!readOnly) pauseScope.End();

        Action callback = onClosed;
        onClosed = null;
        readOnly = false;
        callback?.Invoke();
    }

    private Card BuildCard(QuestData letter, Mailbox.StoryNote? note)
    {
        VisualElement panel = letterTemplate.Instantiate().Q<VisualElement>("LetterPanel");
        panel.RemoveFromHierarchy();

        panel.style.position = Position.Absolute;
        panel.style.left = Length.Percent(9);
        panel.style.top = Length.Percent(8);
        panel.style.transitionProperty = new List<StylePropertyName> { "translate", "rotate", "scale", "opacity" };
        panel.style.transitionDuration = new List<TimeValue> { FlyOutSeconds, FlyOutSeconds, FlyOutSeconds, FlyOutSeconds };
        panel.style.transitionTimingFunction = new List<EasingFunction> { EasingMode.EaseOut };

        string text = note.HasValue ? note.Value.Text : letter.HasLetterText ? letter.LetterText : letter.MissionName;
        SplitGreeting(text, out string greeting, out string body);
        panel.Q<Label>("Greeting").text = greeting;

        Label message = panel.Q<Label>("MessageText");
        message.text = note.HasValue ? body : BuildMessage(letter, body);
        message.style.fontSize = FontSizeFor(message.text.Length);
        ClientData.ApplyPortrait(panel.Q<VisualElement>("PortraitImage"), letter.Client);

        Card card = new Card
        {
            Letter = letter,
            Note = note,
            Panel = panel,
            Accept = panel.Q<Button>("AcceptOrderButton"),
            Reject = panel.Q<Button>("RejectOrderButton"),
        };

        card.Accept.clicked += () => Decide(card, true);
        card.Reject.clicked += () => Decide(card, false);
        return card;
    }

    // Las cartas largas bajan la letra para que entren en la hoja
    private static float FontSizeFor(int characters)
    {
        if (characters <= 330) return 40f;
        if (characters <= 480) return 34f;
        if (characters <= 780) return 29f;
        return 25f;
    }

    // Si la primera línea de la carta termina en ":" es su saludo y va en el encabezado
    private static void SplitGreeting(string text, out string greeting, out string body)
    {
        greeting = GameText.Pick("Querida bruja:", "Dear witch:");
        body = text;

        int lineEnd = body.IndexOf('\n');
        if (lineEnd <= 0) return;

        string firstLine = body.Substring(0, lineEnd).Trim();
        if (!firstLine.EndsWith(":")) return;

        greeting = firstLine;
        body = body.Substring(lineEnd + 1).Trim();
    }

    private static string BuildMessage(QuestData letter, string body)
    {
        string request = GameText.Pick($"Pago: {letter.MoneyReward} monedas.", $"Reward: {letter.MoneyReward} coins.");

        // Si el último párrafo ya firma con el nombre del cliente, el pedido va antes de la despedida
        string client = letter.ClientName;
        int lastBreak = body.LastIndexOf("\n\n");
        if (!string.IsNullOrEmpty(client) && lastBreak > 0 && body.Substring(lastBreak).Contains(client))
            return body.Substring(0, lastBreak) + "\n\n" + request + body.Substring(lastBreak);

        string text = body + "\n\n" + request;
        if (!string.IsNullOrEmpty(client))
            text += $"\n\n— {client}";

        return text;
    }

    private void Decide(Card card, bool accept)
    {
        if (busy || cards.Count == 0 || cards[0] != card) return;

        if (card.Note.HasValue)
        {
            mailbox.ReadNote(card.Note.Value);
        }
        else if (accept)
        {
            if (!mailbox.AcceptLetter(card.Letter)) return;
        }
        else
        {
            mailbox.RejectLetter(card.Letter);
        }

        busy = true;
        decidedLetters++;
        cards.RemoveAt(0);

        // Aceptada sube y se va; rechazada sale hacia la izquierda
        VisualElement panel = card.Panel;
        panel.pickingMode = PickingMode.Ignore;
        panel.style.translate = accept ? new Translate(0, -1300) : new Translate(-1900, 120);
        panel.style.rotate = new Rotate(new Angle(accept ? 4f : -14f, AngleUnit.Degree));
        panel.style.opacity = 0f;

        Arrange(true);

        int delay = Mathf.RoundToInt(FlyOutSeconds * 1000f) + 50;
        panel.schedule.Execute(() =>
        {
            panel.RemoveFromHierarchy();
            busy = false;
            if (isOpen && cards.Count == 0) Close();
        }).StartingIn(delay);
    }

    // Acomoda las cartas: la de arriba derecha y las de atrás asomando, torcidas
    private void Arrange(bool animate)
    {
        for (int depth = 0; depth < cards.Count; depth++)
        {
            Card card = cards[depth];
            VisualElement panel = card.Panel;
            bool top = depth == 0;
            float side = depth % 2 == 0 ? -1f : 1f;

            if (!animate) panel.style.transitionDuration = new List<TimeValue> { 0f, 0f, 0f, 0f };

            panel.style.translate = top ? new Translate(0, 0) : new Translate(side * 9f * depth, 7f * depth);
            panel.style.rotate = new Rotate(new Angle(top ? 0f : side * (1f + depth * 0.7f), AngleUnit.Degree));
            panel.style.scale = new Scale(new Vector3(1f - 0.012f * depth, 1f - 0.012f * depth, 1f));
            panel.style.opacity = depth <= VisibleBehind ? 1f : 0f;
            panel.pickingMode = top ? PickingMode.Position : PickingMode.Ignore;

            // Detrás solo se ve el papel: sin texto ni botones
            foreach (VisualElement child in panel.Children())
                child.style.visibility = top ? Visibility.Visible : Visibility.Hidden;

            if (!animate)
                panel.schedule.Execute(() => panel.style.transitionDuration =
                    new List<TimeValue> { FlyOutSeconds, FlyOutSeconds, FlyOutSeconds, FlyOutSeconds }).StartingIn(50);
        }

        RefreshActions();
        RefreshCounter();
    }

    private void RefreshActions()
    {
        if (cards.Count == 0) return;

        Card top = cards[0];

        if (readOnly)
        {
            top.Accept.style.display = DisplayStyle.None;
            top.Reject.style.display = DisplayStyle.None;
            return;
        }

        // Las noticias no piden nada: se guardan y listo
        if (top.Note.HasValue)
        {
            top.Accept.SetEnabled(true);
            top.Accept.text = GameText.Pick("✓  Guardar carta", "✓  Keep letter");
            top.Reject.style.display = DisplayStyle.None;
            return;
        }

        bool canAccept = mailbox.CanAcceptLetter;

        top.Accept.SetEnabled(canAccept);
        top.Accept.text = canAccept
            ? GameText.Pick("✓  Aceptar pedido", "✓  Accept order")
            : GameText.Pick($"Máximo de pedidos ({QuestManager.MaxActiveQuests})", $"Order limit ({QuestManager.MaxActiveQuests})");

        // En el tutorial hay que quedarse con los tres pedidos
        top.Reject.SetEnabled(!TutorialModeFlag.IsActive);
        top.Reject.text = GameText.Pick("✕  Rechazar pedido", "✕  Reject order");
    }

    private void RefreshCounter()
    {
        if (counter == null) return;

        counter.style.display = readOnly ? DisplayStyle.None : DisplayStyle.Flex;
        if (readOnly) return;

        int current = Mathf.Min(decidedLetters + 1, totalLetters);
        counter.text = GameText.Pick($"Carta {current} de {totalLetters}", $"Letter {current} of {totalLetters}");
    }
}
