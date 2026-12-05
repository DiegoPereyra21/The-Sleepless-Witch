using UnityEngine;
using TMPro;

public class MailboxIndicatorTMP : MonoBehaviour
{
    [SerializeField] private Mailbox mailbox;
    [SerializeField] private TextMeshPro label;

    private TextMeshPro parcelLabel;
    private Vector3 parcelBase;

    private int shownLetters = -1;
    private int shownParcels = -1;

    private void Awake()
    {
        // El cartel siempre mira a la cámara, así no se lee al revés
        if (label.GetComponent<Billboard>() == null)
            label.gameObject.AddComponent<Billboard>();

        // Aviso aparte, dorado y flotando, para el paquete que dejó Faelim
        GameObject parcelObject = new GameObject("SleepParcelLabel");
        parcelObject.transform.SetParent(label.transform.parent, false);
        parcelObject.transform.SetPositionAndRotation(label.transform.position, label.transform.rotation);
        parcelObject.transform.localScale = label.transform.localScale;
        parcelObject.AddComponent<Billboard>();

        parcelLabel = parcelObject.AddComponent<TextMeshPro>();
        parcelLabel.font = label.font;
        parcelLabel.fontSharedMaterial = label.fontSharedMaterial;
        parcelLabel.alignment = TextAlignmentOptions.Center;
        parcelLabel.textWrappingMode = TextWrappingModes.NoWrap;
        parcelLabel.color = new Color(1f, 0.82f, 0.35f);
        parcelLabel.fontSize = label.fontSize * 1.15f;
        parcelLabel.text = "¡Paquete de Faelim!\nVen a recogerlo";
        parcelBase = parcelObject.transform.localPosition + Vector3.up * 0.9f;
        parcelObject.transform.localPosition = parcelBase;
        parcelLabel.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        bool parcel = mailbox.HasSleepParcel;
        if (parcelLabel.gameObject.activeSelf != parcel)
            parcelLabel.gameObject.SetActive(parcel);

        if (parcel)
        {
            float t = Time.time;
            parcelLabel.transform.localPosition = parcelBase + Vector3.up * (Mathf.Sin(t * 2.2f) * 0.12f);
            parcelLabel.alpha = 0.75f + 0.25f * Mathf.Sin(t * 3.5f);
        }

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