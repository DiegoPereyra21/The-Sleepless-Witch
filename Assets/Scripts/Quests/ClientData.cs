using UnityEngine;
using UnityEngine.UIElements;

// Quien hace el pedido. Las quests lo eligen con el selector; el nombre y el retrato salen de acá.
// El "Display Name" es el nombre que se ve en la carta y en la lista de pedidos.
[CreateAssetMenu(fileName = "NewClient", menuName = "Game Data/Client")]
public class ClientData : GameDataAsset
{
    private const string PlaceholderPath = "Icons/retrato_placeholder";

    [SerializeField] private Texture2D portrait;
    [SerializeField, TextArea(2, 5)] private string notes;

    public string Name => DisplayName;
    public Texture2D Portrait => portrait;
    public string Notes => notes;

    // Pone el retrato del cliente en un elemento de la UI; sin cliente o sin retrato, el de reemplazo
    public static void ApplyPortrait(VisualElement target, ClientData client)
    {
        if (target == null) return;

        Texture2D texture = client != null ? client.portrait : null;
        if (texture == null) texture = Resources.Load<Texture2D>(PlaceholderPath);

        target.style.backgroundImage = texture != null ? new StyleBackground(texture) : new StyleBackground(StyleKeyword.None);
    }
}
