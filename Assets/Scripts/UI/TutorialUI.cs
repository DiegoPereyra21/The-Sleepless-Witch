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

    // Cartelito del pedido (con el Tip de la zona o la pista) y flecha hacia el próximo objetivo
    private VisualElement checklist;
    private Label checklistTitle;
    private Label checklistFooter;
    private VisualElement arrow;
    private Label arrowLabel;
    private VisualElement documentRoot;

    // Tip dentro del cartelito del pedido: carteles de zona y pistas, sin tapar el objetivo
    private VisualElement tip;
    private Label tipTitle;
    private Label tipText;

    // Título del cartel de abajo: "Tutorial" o, con un pedido en marcha, el paso en el que se va
    private string baseTitle = "Tutorial";
    private string stepLabel;

    // Cartel grande arriba del tutorial para los cambios: paso completo, volviste atrás, pedido entregado
    private VisualElement banner;
    private Label bannerLabel;
    private float bannerElapsed = -1f;
    private float bannerSeconds;

    private float stepFlashElapsed = -1f;
    private Color stepFlashColor;
    private float checklistFlashElapsed = -1f;
    private Color currentPulseColor;

    public static readonly Color GoodColor = new Color32(156, 240, 122, 255);
    public static readonly Color WarnColor = new Color32(255, 140, 66, 255);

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

        currentPulseColor = pulseBorderColor;

        BuildChecklist(uiRoot);
        BuildBanner();
        BuildArrow(uiRoot);

        Hide();
    }

    private void Update()
    {
        UpdateHudPulses();
        UpdateNoticeFeedOffset();
        UpdateBanner();
        UpdateStepFlash();
        UpdateChecklistFlash();

        if (pulseElapsed < 0f) return;

        pulseElapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(pulseElapsed / pulseDuration);

        float scale = Mathf.SmoothStep(pulseScale, 1f, t);
        root.style.scale = new Scale(new Vector3(scale, scale, 1f));

        Color border = currentPulseColor;
        border.a = 1f - t;
        SetBorder(borderWidth, border);

        if (t >= 1f)
        {
            pulseElapsed = -1f;
            currentPulseColor = pulseBorderColor;
        }
    }

    // ---------------------------------------------------------------- Feedback de cambios

    private void BuildBanner()
    {
        banner = new VisualElement { name = "TutorialBanner", pickingMode = PickingMode.Ignore };
        banner.style.maxWidth = 780;
        banner.style.marginBottom = 12;
        banner.style.paddingTop = 8;
        banner.style.paddingBottom = 10;
        banner.style.paddingLeft = 30;
        banner.style.paddingRight = 30;
        banner.style.backgroundColor = ChecklistBackground;
        banner.style.borderTopLeftRadius = 18;
        banner.style.borderTopRightRadius = 18;
        banner.style.borderBottomLeftRadius = 18;
        banner.style.borderBottomRightRadius = 18;
        banner.style.borderTopWidth = 3;
        banner.style.borderBottomWidth = 3;
        banner.style.borderLeftWidth = 3;
        banner.style.borderRightWidth = 3;
        banner.style.display = DisplayStyle.None;
        banner.AddToClassList("tutorial-hud");

        bannerLabel = new Label { pickingMode = PickingMode.Ignore, enableRichText = true };
        bannerLabel.style.fontSize = 34;
        bannerLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
        bannerLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
        bannerLabel.style.whiteSpace = WhiteSpace.Normal;
        banner.Add(bannerLabel);

        anchor.Insert(0, banner);
    }

    // Cartel que aparece con un "golpe" y se desvanece solo. Verde para lo bueno, naranja para lo que hay que rehacer
    public void Notify(string text, Color color, float seconds = 3.2f)
    {
        if (banner == null) return;

        bannerLabel.text = text;
        bannerLabel.style.color = color;
        banner.style.borderTopColor = color;
        banner.style.borderBottomColor = color;
        banner.style.borderLeftColor = color;
        banner.style.borderRightColor = color;
        banner.style.display = DisplayStyle.Flex;
        bannerElapsed = 0f;
        bannerSeconds = seconds;
    }

    private void UpdateBanner()
    {
        if (bannerElapsed < 0f) return;

        bannerElapsed += Time.unscaledDeltaTime;

        float pop = Mathf.Clamp01(bannerElapsed / 0.25f);
        float scale = Mathf.Lerp(1.3f, 1f, 1f - (1f - pop) * (1f - pop));
        banner.style.scale = new Scale(new Vector3(scale, scale, 1f));

        float fade = Mathf.Clamp01((bannerSeconds - bannerElapsed) / 0.5f);
        banner.style.opacity = Mathf.Min(1f, pop * 2f) * fade;

        if (bannerElapsed >= bannerSeconds)
            HideBanner();
    }

    private void HideBanner()
    {
        bannerElapsed = -1f;
        if (banner != null)
            banner.style.display = DisplayStyle.None;
    }

    // El título del paso late con el color del cambio y vuelve al dorado
    public void FlashStep(Color color)
    {
        stepFlashColor = color;
        stepFlashElapsed = 0f;
    }

    private void UpdateStepFlash()
    {
        if (stepFlashElapsed < 0f) return;

        stepFlashElapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(stepFlashElapsed / 1.8f);

        nameLabel.style.color = Color.Lerp(stepFlashColor, ChecklistTitleColor, t);
        float scale = Mathf.Lerp(1.18f, 1f, t);
        nameLabel.style.scale = new Scale(new Vector3(scale, scale, 1f));

        if (t >= 1f)
        {
            stepFlashElapsed = -1f;
            nameLabel.style.color = StyleKeyword.Null;
            nameLabel.style.scale = StyleKeyword.Null;
        }
    }

    // Contorno que se apaga en el cartelito de la izquierda cuando llega un Tip nuevo
    private void UpdateChecklistFlash()
    {
        if (checklistFlashElapsed < 0f || checklist == null) return;

        checklistFlashElapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(checklistFlashElapsed / 1.2f);

        Color border = ChecklistTitleColor;
        border.a = 1f - t;
        SetChecklistBorder(t >= 1f ? 0f : 3f, border);

        if (t >= 1f)
            checklistFlashElapsed = -1f;
    }

    private void SetChecklistBorder(float width, Color color)
    {
        checklist.style.borderTopWidth = width;
        checklist.style.borderBottomWidth = width;
        checklist.style.borderLeftWidth = width;
        checklist.style.borderRightWidth = width;
        checklist.style.borderTopColor = color;
        checklist.style.borderBottomColor = color;
        checklist.style.borderLeftColor = color;
        checklist.style.borderRightColor = color;
    }

    // Vuelve a latir el cartel de abajo con el color de lo que pasó (verde: bien, naranja: hay que rehacer)
    public void PulseColor(Color color)
    {
        currentPulseColor = color;
        pulseElapsed = 0f;
    }

    // Un solo mensaje fijo, sin botón de avanzar
    public void Show(string title, string text)
    {
        messageQueue.Clear();
        SetNextButtonVisible(false);

        SetTitle(title);
        SetText(text);
        root.style.display = DisplayStyle.Flex;
    }

    // Varios mensajes seguidos, avanzando con el botón "Siguiente"
    public void ShowSequence(string title, params string[] messages)
    {
        messageQueue.Clear();
        foreach (string msg in messages)
            messageQueue.Enqueue(msg);

        SetTitle(title);
        root.style.display = DisplayStyle.Flex;
        ShowNextInQueue();
    }

    private void SetTitle(string title)
    {
        baseTitle = title;
        ApplyTitle();
    }

    // Con un paso en curso, el título pasa a ser "Paso 2 de 4 · ..." (también en la mesa, donde el título común se oculta)
    public void SetStep(string label)
    {
        if (stepLabel == label) return;

        stepLabel = label;
        ApplyTitle();
    }

    private void ApplyTitle()
    {
        bool hasStep = !string.IsNullOrEmpty(stepLabel);
        nameLabel.text = hasStep ? stepLabel : baseTitle;
        nameLabel.EnableInClassList("tutorial__title--step", hasStep);
    }

    // Mientras se lee una carta u otra pantalla grande, todo el tutorial se aparta para no tapar nada
    public void SetSuppressed(bool suppressed)
    {
        if (documentRoot != null)
            documentRoot.style.display = suppressed ? DisplayStyle.None : DisplayStyle.Flex;
    }

    // Vuelve a llamar la atención sobre el mensaje actual (para releerlo)
    public void Pulse() => pulseElapsed = 0f;

    // ---------------------------------------------------------------- Avisos de ítems

    private VisualElement noticeFeed;
    private StyleLength noticeFeedLeft;
    private bool noticeFeedShifted;

    // Los avisos de ítems del HUD salen abajo a la izquierda, donde está el checklist: se corren a su derecha
    private void UpdateNoticeFeedOffset()
    {
        if (noticeFeed == null)
        {
            noticeFeed = FindHudElement("NotificationFeed");
            if (noticeFeed == null) return;

            noticeFeedLeft = noticeFeed.style.left;
        }

        bool checklistShown = checklist != null && checklist.style.display == DisplayStyle.Flex;
        float width = checklistShown ? checklist.resolvedStyle.width : float.NaN;

        if (checklistShown && !float.IsNaN(width))
        {
            noticeFeed.style.left = checklist.style.left.value.value + width + 22f;
            noticeFeedShifted = true;
        }
        else if (noticeFeedShifted)
        {
            noticeFeed.style.left = noticeFeedLeft;
            noticeFeedShifted = false;
        }
    }

    private static VisualElement FindHudElement(string elementName)
    {
        foreach (UIDocument document in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
        {
            VisualElement element = document.rootVisualElement?.Q<VisualElement>(elementName);
            if (element != null) return element;
        }

        return null;
    }

    // ---------------------------------------------------------------- Botones del HUD

    private struct HudPulse
    {
        public VisualElement Element;
        public float Until;
    }

    private readonly Dictionary<string, HudPulse> hudPulses = new Dictionary<string, HudPulse>();
    private readonly List<string> expiredPulses = new List<string>();

    // Hace latir un botón del HUD (con su tecla) para mostrar dónde está lo que el mensaje acaba de nombrar
    public void PulseHudButton(string elementName, float seconds)
    {
        VisualElement element = FindHudElement(elementName);
        if (element == null) return;

        StopHudPulse(elementName);
        hudPulses[elementName] = new HudPulse { Element = element, Until = Time.unscaledTime + seconds };
    }

    public void StopHudPulse(string elementName)
    {
        if (!hudPulses.TryGetValue(elementName, out HudPulse pulse)) return;

        pulse.Element.style.scale = StyleKeyword.Null;
        hudPulses.Remove(elementName);
    }

    private void StopAllHudPulses()
    {
        expiredPulses.Clear();
        expiredPulses.AddRange(hudPulses.Keys);

        foreach (string elementName in expiredPulses)
            StopHudPulse(elementName);
    }

    private void UpdateHudPulses()
    {
        if (hudPulses.Count == 0) return;

        float now = Time.unscaledTime;
        float scale = 1f + 0.16f * (0.5f + 0.5f * Mathf.Sin(now * 8f));
        expiredPulses.Clear();

        foreach (KeyValuePair<string, HudPulse> pair in hudPulses)
        {
            if (now >= pair.Value.Until) expiredPulses.Add(pair.Key);
            else pair.Value.Element.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        foreach (string elementName in expiredPulses)
            StopHudPulse(elementName);
    }

    public void Hide()
    {
        StopAllHudPulses();
        root.style.display = DisplayStyle.None;
        HideTip();
        HideBanner();
        SetChecklistVisible(false);
        SetArrow(false, Vector2.zero, 0f, null);
    }

    // ---------------------------------------------------------------- Cartelito del pedido

    private static readonly Color ChecklistBackground = new Color(28f / 255f, 12f / 255f, 38f / 255f, 0.9f);
    private static readonly Color ChecklistTitleColor = new Color32(255, 213, 74, 255);
    private static readonly Color ChecklistTextColor = new Color32(244, 232, 238, 255);
    private static readonly Color ChecklistMutedColor = new Color32(160, 148, 170, 255);

    private void BuildChecklist(VisualElement uiRoot)
    {
        checklist = new VisualElement { name = "TutorialChecklist", pickingMode = PickingMode.Ignore };
        checklist.style.position = Position.Absolute;
        checklist.style.left = 22;
        checklist.style.bottom = 178;
        checklist.style.maxWidth = 500;
        checklist.style.paddingTop = 12;
        checklist.style.paddingBottom = 14;
        checklist.style.paddingLeft = 20;
        checklist.style.paddingRight = 22;
        checklist.style.backgroundColor = ChecklistBackground;
        checklist.style.borderTopLeftRadius = 16;
        checklist.style.borderTopRightRadius = 16;
        checklist.style.borderBottomLeftRadius = 16;
        checklist.style.borderBottomRightRadius = 16;
        checklist.style.display = DisplayStyle.None;
        checklist.AddToClassList("tutorial-hud");

        checklistTitle = new Label { pickingMode = PickingMode.Ignore };
        checklistTitle.style.fontSize = 30;
        checklistTitle.style.color = ChecklistTitleColor;
        checklistTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
        checklistTitle.style.whiteSpace = WhiteSpace.Normal;
        checklistTitle.style.marginBottom = 6;
        checklist.Add(checklistTitle);

        // Tip de la zona o pista, donde antes estaba la lista de pasos
        tip = new VisualElement { name = "TutorialTip", pickingMode = PickingMode.Ignore };
        tip.style.display = DisplayStyle.None;
        tip.style.marginTop = 2;
        tip.style.paddingTop = 6;
        tip.style.borderTopWidth = 1;
        tip.style.borderTopColor = new Color(1f, 1f, 1f, 0.18f);

        tipTitle = new Label { pickingMode = PickingMode.Ignore };
        tipTitle.style.fontSize = 27;
        tipTitle.style.color = ChecklistTitleColor;
        tipTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
        tipTitle.style.whiteSpace = WhiteSpace.Normal;
        tip.Add(tipTitle);

        tipText = new Label { pickingMode = PickingMode.Ignore, enableRichText = true };
        tipText.style.fontSize = 27;
        tipText.style.color = ChecklistTextColor;
        tipText.style.whiteSpace = WhiteSpace.Normal;
        tipText.style.marginTop = 2;
        tip.Add(tipText);
        checklist.Add(tip);

        checklistFooter = new Label("H: repetir el último aviso") { pickingMode = PickingMode.Ignore };
        checklistFooter.style.fontSize = 22;
        checklistFooter.style.color = ChecklistMutedColor;
        checklistFooter.style.marginTop = 8;
        checklist.Add(checklistFooter);

        uiRoot.Add(checklist);
    }

    public void SetChecklistVisible(bool visible)
    {
        if (checklist != null)
            checklist.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
    }

    public void SetChecklistTitle(string title)
    {
        if (checklistTitle != null)
            checklistTitle.text = title;
    }

    // Tip de una zona (o pista suelta si no hay zona) dentro del cartelito del pedido
    public void ShowTip(string zone, string text)
    {
        if (tip == null) return;

        tipTitle.text = string.IsNullOrEmpty(zone) ? "Tip" : "Tip · " + zone;
        tipText.text = Highlight(text);
        tip.style.display = DisplayStyle.Flex;
        checklistFlashElapsed = 0f;
    }

    public void HideTip()
    {
        if (tip != null)
            tip.style.display = DisplayStyle.None;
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
