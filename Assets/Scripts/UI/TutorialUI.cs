using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class TutorialUI : MonoBehaviour
{
    public static TutorialUI Instance { get; private set; }

    // Colores del resaltado dentro del texto
    private const string PlaceColor = "#FFD54A"; // objetos y lugares (caldero, buzón...)
    private const string KeyColor = "#8FE3FF";   // teclas y acciones (E, TAB, click...)
    private const string ItemColor = "#9CF07A";  // ingredientes y pociones

    // Palabras que se resaltan solas en cualquier mensaje
    private static readonly Regex PlaceRegex = new Regex(
        @"\b(tabla de picar|diario de objetivos|caldero|cucharón|mortero|buzón|puerta|mostrador|canasto|escaleras?|cama|pedidos?)\b",
        RegexOptions.IgnoreCase);

    private static readonly Regex KeyRegex = new Regex(@"\b(WASD|TAB|E|click)\b");

    [Header("Animación al cambiar de mensaje")]
    [SerializeField] private float pulseDuration = 0.5f;
    [SerializeField] private float pulseScale = 1.06f;
    [SerializeField] private Color pulseBorderColor = new Color(1f, 0.84f, 0.29f, 1f);
    [SerializeField] private float borderWidth = 4f;

    private VisualElement root;
    private Label nameLabel;
    private Label textLabel;
    private Button nextButton;
    private VisualElement anchor;

    // Lista fija de pasos del pedido y flecha hacia el próximo objetivo
    private VisualElement checklist;
    private Label checklistTitle;
    private readonly List<VisualElement> checklistRows = new List<VisualElement>();
    private VisualElement arrow;
    private Label arrowLabel;
    private VisualElement documentRoot;

    private readonly Queue<string> messageQueue = new Queue<string>();
    private float pulseElapsed = -1f;

    private void Awake()
    {
        Instance = this;

        VisualElement uiRoot = GetComponent<UIDocument>().rootVisualElement;
        documentRoot = uiRoot;
        anchor = uiRoot.Q<VisualElement>("TutorialAnchor");
        root = uiRoot.Q<VisualElement>("TutorialPanel");
        nameLabel = root.Q<Label>("TutorialName");
        textLabel = root.Q<Label>("TutorialText");
        nextButton = root.Q<Button>("NextButton");

        textLabel.enableRichText = true;
        SetBorder(borderWidth, Color.clear);

        if (nextButton != null)
            nextButton.clicked += AdvanceQueue;

        BuildChecklist(uiRoot);
        BuildArrow(uiRoot);

        Hide();
    }

    private void Update()
    {
        if (pulseElapsed < 0f) return;

        pulseElapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(pulseElapsed / pulseDuration);

        float scale = Mathf.SmoothStep(pulseScale, 1f, t);
        root.style.scale = new Scale(new Vector3(scale, scale, 1f));

        Color border = pulseBorderColor;
        border.a = 1f - t;
        SetBorder(borderWidth, border);

        if (t >= 1f)
            pulseElapsed = -1f;
    }

    // Un solo mensaje fijo, sin botón de avanzar
    public void Show(string title, string text)
    {
        messageQueue.Clear();
        SetNextButtonVisible(false);

        nameLabel.text = title;
        SetText(text);
        root.style.display = DisplayStyle.Flex;
    }

    // Varios mensajes seguidos, avanzando con el botón "Siguiente"
    public void ShowSequence(string title, params string[] messages)
    {
        messageQueue.Clear();
        foreach (string msg in messages)
            messageQueue.Enqueue(msg);

        nameLabel.text = title;
        root.style.display = DisplayStyle.Flex;
        ShowNextInQueue();
    }

    // Mientras se lee una carta u otra pantalla grande, todo el tutorial se aparta para no tapar nada
    public void SetSuppressed(bool suppressed)
    {
        if (documentRoot != null)
            documentRoot.style.display = suppressed ? DisplayStyle.None : DisplayStyle.Flex;
    }

    public void Hide()
    {
        root.style.display = DisplayStyle.None;
        SetChecklistVisible(false);
        SetArrow(false, Vector2.zero, 0f, null);
    }

    // ---------------------------------------------------------------- Lista de pasos

    private static readonly Color ChecklistBackground = new Color(28f / 255f, 12f / 255f, 38f / 255f, 0.9f);
    private static readonly Color ChecklistTitleColor = new Color32(255, 213, 74, 255);
    private static readonly Color ChecklistTextColor = new Color32(244, 232, 238, 255);
    private static readonly Color ChecklistDoneColor = new Color32(156, 240, 122, 255);
    private static readonly Color ChecklistMutedColor = new Color32(160, 148, 170, 255);

    private void BuildChecklist(VisualElement uiRoot)
    {
        checklist = new VisualElement { name = "TutorialChecklist", pickingMode = PickingMode.Ignore };
        checklist.style.position = Position.Absolute;
        checklist.style.left = 22;
        checklist.style.bottom = 178;
        checklist.style.maxWidth = 380;
        checklist.style.paddingTop = 10;
        checklist.style.paddingBottom = 12;
        checklist.style.paddingLeft = 16;
        checklist.style.paddingRight = 18;
        checklist.style.backgroundColor = ChecklistBackground;
        checklist.style.borderTopLeftRadius = 16;
        checklist.style.borderTopRightRadius = 16;
        checklist.style.borderBottomLeftRadius = 16;
        checklist.style.borderBottomRightRadius = 16;
        checklist.style.display = DisplayStyle.None;
        checklist.AddToClassList("tutorial-hud");

        checklistTitle = new Label { pickingMode = PickingMode.Ignore };
        checklistTitle.style.fontSize = 22;
        checklistTitle.style.color = ChecklistTitleColor;
        checklistTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
        checklistTitle.style.whiteSpace = WhiteSpace.Normal;
        checklistTitle.style.marginBottom = 6;
        checklist.Add(checklistTitle);

        uiRoot.Add(checklist);
    }

    public void SetChecklistVisible(bool visible)
    {
        if (checklist != null)
            checklist.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // Una fila por paso: cuadradito (lleno si está hecho) y texto. El primero sin hacer queda resaltado
    public void SetChecklist(string title, IList<string> lines, IList<bool> done)
    {
        if (checklist == null) return;

        checklistTitle.text = title;

        while (checklistRows.Count < lines.Count)
        {
            VisualElement row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 3;

            VisualElement box = new VisualElement { name = "Box", pickingMode = PickingMode.Ignore };
            box.style.width = 18;
            box.style.height = 18;
            box.style.marginRight = 10;
            box.style.flexShrink = 0;
            box.style.borderTopLeftRadius = 5;
            box.style.borderTopRightRadius = 5;
            box.style.borderBottomLeftRadius = 5;
            box.style.borderBottomRightRadius = 5;
            box.style.borderTopWidth = 2;
            box.style.borderBottomWidth = 2;
            box.style.borderLeftWidth = 2;
            box.style.borderRightWidth = 2;
            row.Add(box);

            Label label = new Label { name = "Text", pickingMode = PickingMode.Ignore };
            label.style.fontSize = 21;
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.flexShrink = 1;
            row.Add(label);

            checklist.Add(row);
            checklistRows.Add(row);
        }

        bool currentMarked = false;
        for (int i = 0; i < checklistRows.Count; i++)
        {
            VisualElement row = checklistRows[i];
            bool used = i < lines.Count;
            row.style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
            if (!used) continue;

            bool isDone = done[i];
            bool isCurrent = !isDone && !currentMarked;
            if (isCurrent) currentMarked = true;

            Color accent = isDone ? ChecklistDoneColor : isCurrent ? ChecklistTitleColor : ChecklistMutedColor;
            VisualElement box = row.Q<VisualElement>("Box");
            box.style.backgroundColor = isDone ? ChecklistDoneColor : Color.clear;
            box.style.borderTopColor = accent;
            box.style.borderBottomColor = accent;
            box.style.borderLeftColor = accent;
            box.style.borderRightColor = accent;

            Label label = row.Q<Label>("Text");
            label.text = lines[i];
            label.style.color = isDone ? ChecklistMutedColor : isCurrent ? ChecklistTextColor : ChecklistMutedColor;
            label.style.unityFontStyleAndWeight = isCurrent ? FontStyle.Bold : FontStyle.Normal;
        }
    }

    // ---------------------------------------------------------------- Flecha al objetivo

    private void BuildArrow(VisualElement uiRoot)
    {
        arrow = new VisualElement { name = "TutorialArrow", pickingMode = PickingMode.Ignore };
        arrow.style.position = Position.Absolute;
        arrow.style.width = 56;
        arrow.style.height = 56;
        arrow.style.backgroundImage = new StyleBackground(MakeArrowTexture());
        arrow.style.unityBackgroundImageTintColor = (Color)new Color32(255, 213, 74, 255);
        arrow.style.display = DisplayStyle.None;
        arrow.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));

        arrowLabel = new Label { pickingMode = PickingMode.Ignore };
        arrowLabel.style.position = Position.Absolute;
        arrowLabel.style.top = 60;
        arrowLabel.style.left = -30;
        arrowLabel.style.width = 116;
        arrowLabel.style.fontSize = 22;
        arrowLabel.style.color = (Color)new Color32(255, 213, 74, 255);
        arrowLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
        arrowLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        arrowLabel.AddToClassList("tutorial-hud");
        arrow.Add(arrowLabel);

        uiRoot.Add(arrow);
    }

    // Triángulo que apunta hacia arriba, dibujado a mano para no depender de una imagen
    private static Texture2D MakeArrowTexture()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float t = y / (size - 1f);
            float half = Mathf.Lerp(0.46f, 0f, t) * size;

            for (int x = 0; x < size; x++)
            {
                float edge = half - Mathf.Abs(x + 0.5f - size * 0.5f);
                float alpha = Mathf.Clamp01(edge + 0.5f);
                pixels[y * size + x] = new Color(1f, 1f, 1f, y < 3 ? 0f : alpha);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    // position: viewport (0-1, el origen abajo a la izquierda); angle: grados, 0 = hacia arriba
    public void SetArrow(bool visible, Vector2 viewportPosition, float angle, string label)
    {
        if (arrow == null) return;

        arrow.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (!visible) return;

        arrow.style.left = Length.Percent(viewportPosition.x * 100f);
        arrow.style.top = Length.Percent((1f - viewportPosition.y) * 100f);
        arrow.style.rotate = new Rotate(new Angle(angle, AngleUnit.Degree));
        arrowLabel.text = label ?? "";
        arrowLabel.style.rotate = new Rotate(new Angle(-angle, AngleUnit.Degree));
    }

    // Versión baja y sin título, para no tapar la mesa mientras se craftea (ver Tutorial.uss)
    public void SetCompact(bool value) => anchor.EnableInClassList("tutorial-anchor--crafting", value);

    // Para resaltar a mano el nombre de un ingrediente o poción dentro de un mensaje
    public static string Item(string name) => $"<color={ItemColor}><b>{name}</b></color>";

    public static string Highlight(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        text = KeyRegex.Replace(text, m => $"<color={KeyColor}><b>{m.Value}</b></color>");
        text = PlaceRegex.Replace(text, m => $"<color={PlaceColor}><b>{m.Value}</b></color>");
        return text;
    }

    private void SetText(string text)
    {
        string formatted = Highlight(text);
        if (textLabel.text == formatted) return;

        textLabel.text = formatted;
        pulseElapsed = 0f;
    }

    private void ShowNextInQueue()
    {
        SetText(messageQueue.Dequeue());
        SetNextButtonVisible(messageQueue.Count > 0);
    }

    private void AdvanceQueue()
    {
        if (messageQueue.Count > 0)
            ShowNextInQueue();
    }

    private void SetNextButtonVisible(bool visible)
    {
        if (nextButton != null)
            nextButton.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    private void SetBorder(float width, Color color)
    {
        root.style.borderTopWidth = width;
        root.style.borderBottomWidth = width;
        root.style.borderLeftWidth = width;
        root.style.borderRightWidth = width;

        root.style.borderTopColor = color;
        root.style.borderBottomColor = color;
        root.style.borderLeftColor = color;
        root.style.borderRightColor = color;
    }
}
