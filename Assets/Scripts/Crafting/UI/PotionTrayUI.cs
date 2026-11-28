using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Pociones hechas, en la esquina inferior. Se redibuja sola a partir de HomeStorage.CraftedPotions.
[RequireComponent(typeof(UIDocument))]
public class PotionTrayUI : MonoBehaviour
{
    private const string HeldClass = "tray__card--held";
    private const string CompactClass = "tray--compact";

    [Tooltip("Con más pociones que estas se muestran solo los frascos, para no tapar la pantalla")]
    [SerializeField, Min(1)] private int maxNamed = 6;

    private VisualElement tray;
    private VisualElement heldCard;
    private PotionData held;
    private bool subscribed;

    private void OnEnable() => tray = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("PotionTray");

    private void Start()
    {
        HomeStorage.Instance.OnPotionsChanged += Rebuild;
        subscribed = true;
        Rebuild();
    }

    private void OnDestroy()
    {
        if (subscribed && HomeStorage.Instance != null)
            HomeStorage.Instance.OnPotionsChanged -= Rebuild;
    }

    // Solo dentro de la casa, y escondida en pausas y transiciones
    private void LateUpdate()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        bool visible = Time.timeScale > 0f && (progress == null || !progress.IsOutside);
        tray.style.visibility = visible ? Visibility.Visible : Visibility.Hidden;
    }

    // Reserva el lugar de la poción recién hecha sin mostrarla, hasta que llegue volando
    public void Hold(PotionData potion)
    {
        held = potion;
        Rebuild();
    }

    public void Release()
    {
        held = null;
        heldCard?.RemoveFromClassList(HeldClass);
        heldCard = null;
    }

    // Lugar de la tarjeta reservada, en coordenadas de la interfaz
    public bool TryGetHeld(out Rect icon, out Rect card)
    {
        icon = default;
        card = default;

        if (heldCard == null || float.IsNaN(heldCard.layout.width)) return false;

        // Sin la escala con la que espera: es el lugar final
        card = tray.LocalToWorld(heldCard.layout);
        icon = new Rect(card.position + heldCard[0].layout.position, heldCard[0].layout.size);
        return true;
    }

    private void Rebuild()
    {
        if (tray == null || HomeStorage.Instance == null) return;

        tray.Clear();
        heldCard = null;

        IReadOnlyList<PotionData> potions = HomeStorage.Instance.CraftedPotions;
        tray.EnableInClassList(CompactClass, potions.Count > maxNamed);

        foreach (PotionData potion in potions)
        {
            if (potion == null) continue;

            VisualElement card = CreateCard(potion);
            tray.Add(card);

            // La última de ese tipo es la que está en el aire
            if (potion == held) heldCard = card;
        }

        heldCard?.AddToClassList(HeldClass);
    }

    private static VisualElement CreateCard(PotionData potion)
    {
        VisualElement card = new VisualElement { pickingMode = PickingMode.Ignore };
        card.AddToClassList("tray__card");

        VisualElement icon = new VisualElement { pickingMode = PickingMode.Ignore };
        icon.AddToClassList("tray__icon");
        if (potion.Image != null)
            icon.style.backgroundImage = new StyleBackground(potion.Image);

        Label label = new Label(potion.DisplayName) { pickingMode = PickingMode.Ignore };
        label.AddToClassList("tray__name");

        card.Add(icon);
        card.Add(label);
        return card;
    }
}
