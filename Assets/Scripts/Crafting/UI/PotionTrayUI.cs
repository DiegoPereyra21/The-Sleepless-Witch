using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Pociones hechas y paquetes, en la esquina inferior. Se redibuja sola a partir de HomeStorage.
[RequireComponent(typeof(UIDocument))]
public class PotionTrayUI : MonoBehaviour
{
    private const string HeldClass = "tray__card--held";
    private const string CompactClass = "tray--compact";
    private const string OutsideClass = "tray--outside";
    private const string PotionClass = "tray__card--potion";

    [Tooltip("Con más tarjetas que estas se muestran solo los dibujos, para no tapar la pantalla")]
    [SerializeField, Min(1)] private int maxNamed = 6;

    private VisualElement tray;
    private VisualElement heldCard;
    private PotionData held;
    private bool heldIsParcel;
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

    // Afuera solo se ven los paquetes, que son lo que se lleva al buzón. Se esconde en pausas y transiciones
    private void LateUpdate()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        tray.EnableInClassList(OutsideClass, progress != null && progress.IsOutside);
        tray.style.visibility = Time.timeScale > 0f ? Visibility.Visible : Visibility.Hidden;
    }

    // Reserva el lugar de la tarjeta nueva sin mostrarla, hasta que llegue volando
    public void Hold(PotionData potion, bool parcel = false)
    {
        held = potion;
        heldIsParcel = parcel;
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

    // El dibujo reservado en pantalla: centro y alto en coordenadas de viewport, para volar hasta él
    public bool TryGetHeldViewport(out Vector2 center, out float height)
    {
        center = default;
        height = 0f;

        if (!TryGetHeld(out Rect icon, out _)) return false;

        Rect screen = tray.parent.layout;
        center = new Vector2(icon.center.x / screen.width, 1f - icon.center.y / screen.height);
        height = icon.height / screen.height;
        return true;
    }

    private void Rebuild()
    {
        if (tray == null || HomeStorage.Instance == null) return;

        tray.Clear();
        heldCard = null;

        HomeStorage storage = HomeStorage.Instance;
        tray.EnableInClassList(CompactClass, storage.CraftedPotions.Count + storage.Packages.Count > maxNamed);

        AddCards(storage.Packages, true);
        AddCards(storage.CraftedPotions, false);

        heldCard?.AddToClassList(HeldClass);
    }

    private void AddCards(IReadOnlyList<PotionData> potions, bool parcel)
    {
        foreach (PotionData potion in potions)
        {
            if (potion == null) continue;

            VisualElement card = parcel ? CreateParcelCard(potion) : CreateCard(potion);
            tray.Add(card);

            // La última de ese tipo es la que está en el aire
            if (potion == held && parcel == heldIsParcel) heldCard = card;
        }
    }

    // El dibujo es un paquete atado, con la poción de etiqueta
    private static VisualElement CreateParcelCard(PotionData potion)
    {
        VisualElement card = CreateCard(potion);
        card.RemoveFromClassList(PotionClass);
        card.AddToClassList("tray__card--parcel");

        VisualElement icon = card[0];
        Sprite image = potion.Image;
        icon.style.backgroundImage = StyleKeyword.Null;
        icon.AddToClassList("parcel");

        icon.Add(Part("parcel__box"));
        icon.Add(Part("parcel__string-across"));
        icon.Add(Part("parcel__string-down"));

        VisualElement tag = Part("parcel__tag");
        if (image != null)
            tag.style.backgroundImage = new StyleBackground(image);
        icon.Add(tag);

        return card;
    }

    private static VisualElement Part(string className)
    {
        VisualElement part = new VisualElement { pickingMode = PickingMode.Ignore };
        part.AddToClassList(className);
        return part;
    }

    private static VisualElement CreateCard(PotionData potion)
    {
        VisualElement card = new VisualElement { pickingMode = PickingMode.Ignore };
        card.AddToClassList("tray__card");
        card.AddToClassList(PotionClass);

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
