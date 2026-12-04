using UnityEngine;

// Mueble u objeto de la casa que solo se mira: Ofelia dice una frase corta.
// Con "Opens Grimoire" abre el grimorio, como si se apretara su tecla.
public class HouseObjectInteraction : Interactable
{
    [Header("Texto")]
    [SerializeField] private string speakerName = "Ofelia";
    [SerializeField] private string promptEs = "Mirar";
    [SerializeField] private string promptEn = "Look";
    [SerializeField, TextArea(1, 3)] private string messageEs;
    [SerializeField, TextArea(1, 3)] private string messageEn;
    [SerializeField] private float messageDuration = 3f;

    [Header("Grimorio")]
    [Tooltip("En vez de hablar, abre el grimorio")]
    [SerializeField] private bool opensGrimoire;

    [Header("Alcance")]
    [Tooltip("Distancia máxima del player a este objeto")]
    [SerializeField, Min(0.1f)] private float interactRadius = 2.5f;

    public override string Prompt => Localized(promptEs, promptEn);

    public override bool IsInRange(Vector3 playerPosition) =>
        LookBounds.SqrDistance(playerPosition) <= interactRadius * interactRadius;

    public override void Interact(PlayerInteractor player)
    {
        if (opensGrimoire)
        {
            if (GrimoireController.Instance != null && !GrimoireController.IsOpen)
                GrimoireController.Instance.OpenBook();
            return;
        }

        if (DialogueUI.Instance == null) return;

        DialogueUI.Instance.ShowMessage(speakerName, Localized(messageEs, messageEn), messageDuration);
    }
}
