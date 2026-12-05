using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance { get; private set; }

    [SerializeField] private float defaultDuration = 3f;
    [SerializeField] private float fadeDuration = 0.3f;
    [Tooltip("Opcional: si se asigna, el cartel muestra este retrato a la izquierda")]
    [SerializeField] private Sprite portrait;

    private const string PortraitClass = "has-portrait";

    // Margen que se deja entre el cartel y las listas del costado
    private const float SideClearance = 24f;

    private VisualElement uiRoot;
    private VisualElement root;
    private Label nameLabel;
    private Label textLabel;
    private Coroutine activeRoutine;
    private bool isShowing;
    private void Awake()
    {
        Instance = this;

        uiRoot = GetComponent<UIDocument>().rootVisualElement;
        root = uiRoot.Q<VisualElement>("ConversationPanel");
        nameLabel = root.Q<Label>("ConversationName");
        textLabel = root.Q<Label>("Conversation");

        if (portrait != null)
        {
            root.Q<VisualElement>("ConversationPortrait").style.backgroundImage = new StyleBackground(portrait);
            root.AddToClassList(PortraitClass);
        }

        root.style.display = DisplayStyle.None;
        root.style.opacity = 0f;
    }

    // Durante el tutorial convive con su cartel: más angosto y sin retrato
    public void SetCompact()
    {
        root.RemoveFromClassList(PortraitClass);

        root.style.width = 780;
        root.style.minWidth = 0;
        root.style.paddingTop = 14;
        root.style.paddingBottom = 12;
        root.style.paddingLeft = 24;
        root.style.paddingRight = 24;
        root.style.borderTopLeftRadius = 18;
        root.style.borderTopRightRadius = 18;
        root.style.borderBottomLeftRadius = 18;
        root.style.borderBottomRightRadius = 18;

        nameLabel.style.fontSize = 22;
        textLabel.style.fontSize = 26;
    }

    public void ShowMessage(string speakerName, string message, float? duration = null)
    {
        if (isShowing) return;

        nameLabel.text = speakerName;
        textLabel.text = message;

        if (activeRoutine != null) StopCoroutine(activeRoutine);
        activeRoutine = StartCoroutine(ShowRoutine(duration ?? defaultDuration));
    }

    private IEnumerator ShowRoutine(float duration)
    {
        isShowing = true;
        root.style.display = DisplayStyle.Flex;

        // Con el layout ya calculado se aparta de la lista de ingredientes y sus pestañas
        for (int frame = 0; frame < 5 && root.worldBound.width <= 0f; frame++)
            yield return null;
        yield return null;
        AvoidSidePanels();

        yield return Fade(0f, 1f);

        yield return new WaitForSeconds(duration);

        yield return Fade(1f, 0f);
        root.style.display = DisplayStyle.None;
        isShowing = false;
        activeRoutine = null;
    }
    
    // Centrado abajo de la brújula; si choca con la lista de ingredientes (a la izquierda) se corre a la derecha de ella
    private void AvoidSidePanels()
    {
        root.style.left = StyleKeyword.Null;
        root.style.translate = StyleKeyword.Null;
        root.style.maxWidth = StyleKeyword.Null;
        root.style.top = StyleKeyword.Null;
        root.MarkDirtyRepaint();

        float limit = 0f;
        foreach (string name in new[] { "IngredientPickupList", "IngredientTabs", "QuestJournalRoot" })
        {
            VisualElement side = uiRoot.Q<VisualElement>(name);
            if (side == null || side.resolvedStyle.display == DisplayStyle.None) continue;
            if (side.resolvedStyle.visibility == Visibility.Hidden) continue;

            Rect bounds = side.worldBound;
            if (bounds.width <= 0f || bounds.height <= 0f) continue;
            limit = Mathf.Max(limit, bounds.xMax);
        }

        // Pasa el ancho que le toca antes de medir
        Rect panel = root.worldBound;
        if (limit <= 0f || panel.width <= 0f) return;

        limit += SideClearance;
        if (panel.xMin >= limit) return;

        float screenWidth = uiRoot.panel.visualTree.layout.width;
        float maxWidth = Mathf.Max(320f, screenWidth - limit - SideClearance);

        root.style.maxWidth = maxWidth;
        root.style.translate = new Translate(0, 0);
        root.style.left = limit;
    }

    private IEnumerator Fade(float from, float to)
    {
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.deltaTime;
            root.style.opacity = Mathf.Lerp(from, to, elapsed / fadeDuration);
            yield return null;
        }

        root.style.opacity = to;
    }
}