using UnityEngine;
using UnityEngine.UIElements;

// Punto central en 1ra persona y cartel "E + acción". El diseño está en UI/Interaction/InteractionPrompt.uxml.
[RequireComponent(typeof(UIDocument))]
public class InteractionPromptUI : MonoBehaviour
{
    private const string HiddenClass = "is-hidden";
    private const string CraftingClass = "interaction__row--crafting";

    private PlayerInteractor interactor;
    private PlayerMovement movement;
    private VisualElement dot;
    private VisualElement row;
    private VisualElement prompt;
    private Label promptText;

    private void Awake()
    {
        interactor = GetComponentInParent<PlayerInteractor>();
        movement = GetComponentInParent<PlayerMovement>();
    }

    private void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        root.pickingMode = PickingMode.Ignore;

        dot = root.Q<VisualElement>("InteractionDot");
        row = root.Q<VisualElement>("InteractionRow");
        prompt = root.Q<VisualElement>("InteractionPrompt");
        promptText = root.Q<Label>("InteractionText");
    }

    private void LateUpdate()
    {
        if (interactor == null || prompt == null) return;

        bool playing = Time.timeScale > 0f;
        Interactable target = interactor.Captured != null ? interactor.Captured : interactor.Focused;

        // Con el mouse libre (canasto abierto) no hace falta el punto
        Show(dot, playing && interactor.IsLooking && movement.IsFollowView && interactor.Captured == null
            && UnityEngine.Cursor.lockState == CursorLockMode.Locked);

        string text = target != null ? target.Prompt : null;
        bool hasText = !string.IsNullOrEmpty(text); // sin texto no hay nada que ofrecer
        Show(prompt, playing && hasText);

        if (!hasText) return;

        promptText.text = text;
        row.EnableInClassList(CraftingClass, interactor.Captured != null);
    }

    private static void Show(VisualElement element, bool visible) =>
        element.EnableInClassList(HiddenClass, !visible);
}
