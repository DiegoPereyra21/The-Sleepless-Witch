using UnityEngine;
using TMPro;

public class MailboxIndicatorTMP : MonoBehaviour
{
    [SerializeField] private Mailbox mailbox;
    [SerializeField] private TextMeshPro label;

    private int shownLetters = -1;
    private int shownParcels = -1;

    private void Awake()
    {
        // El cartel siempre mira a la cámara, así no se lee al revés
        if (label.GetComponent<Billboard>() == null)
            label.gameObject.AddComponent<Billboard>();
    }

    private void LateUpdate()
    {
        int letters = mailbox.RemainingCount;
        int parcels = mailbox.DeliverableCount;

        // El texto solo se rearma cuando cambia algo
        if (letters == shownLetters && parcels == shownParcels) return;
        shownLetters = letters;
        shownParcels = parcels;

        string text = letters > 0 ? $"{letters} cartas" : "";
        if (parcels > 0)
            text += (text.Length > 0 ? "\n" : "") + (parcels == 1 ? "1 paquete" : $"{parcels} paquetes");

        label.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
        label.text = text;
    }
}