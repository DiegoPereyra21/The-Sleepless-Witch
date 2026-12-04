using UnityEngine;

// Un pedido. El inspector (Editor/QuestDataEditor) explica qué va en cada campo y dónde se ve.
// El "Display Name" es el título del pedido; lo que hay que recolectar sale de la receta de la poción.
[CreateAssetMenu(fileName = "NewQuest", menuName = "Game Data/Quest")]
public class QuestData : GameDataAsset
{
    [SerializeField] private ClientData client;
    [SerializeField] private PotionData potion;
    [SerializeField, Min(0)] private int moneyReward;
    [SerializeField, Min(1)] private int availableDay = 1;

    [SerializeField, TextArea(2, 4)] private string summaryEs;
    [SerializeField, TextArea(2, 4)] private string summaryEn;
    [SerializeField, TextArea(5, 12)] private string letterEs;
    [SerializeField, TextArea(5, 12)] private string letterEn;

    // Cartas sin pedido que llegan a la mañana siguiente: si la historia se corta en esta misión, o si termina con ella
    [SerializeField, TextArea(3, 8)] private string brokenLetterEs;
    [SerializeField, TextArea(3, 8)] private string brokenLetterEn;
    [SerializeField, TextArea(3, 8)] private string endingLetterEs;
    [SerializeField, TextArea(3, 8)] private string endingLetterEn;

    [SerializeField] private QuestData requires;
    [SerializeField, Range(0, Mailbox.LaneCount)] private int lane;
    [SerializeField] private bool tutorialOnly;

    public ClientData Client => client;
    public string ClientName => client != null ? client.Name : "";
    public string MissionName => DisplayName;
    public PotionData Potion => potion;
    public int MoneyReward => moneyReward;
    public int AvailableDay => availableDay;
    public QuestData Requires => requires;
    public bool TutorialOnly => tutorialOnly;

    // Carril del buzón en el que arranca la historia (solo cuenta en la primera misión); 0 = carta suelta
    public int Lane => lane;
    public bool IsStandalone => lane == 0 && requires == null;

    public bool HasSummary => !string.IsNullOrWhiteSpace(summaryEs) || !string.IsNullOrWhiteSpace(summaryEn);
    public bool HasLetterText => !string.IsNullOrWhiteSpace(letterEs) || !string.IsNullOrWhiteSpace(letterEn);

    public string Summary => PickText(summaryEs, summaryEn);
    public string LetterText => PickText(letterEs, letterEn);

    public bool HasBrokenLetter => !string.IsNullOrWhiteSpace(brokenLetterEs) || !string.IsNullOrWhiteSpace(brokenLetterEn);
    public bool HasEndingLetter => !string.IsNullOrWhiteSpace(endingLetterEs) || !string.IsNullOrWhiteSpace(endingLetterEn);
    public string BrokenLetter => PickText(brokenLetterEs, brokenLetterEn);
    public string EndingLetter => PickText(endingLetterEs, endingLetterEn);

    // Texto en el idioma elegido; si falta ese, se usa el otro
    private static string PickText(string spanish, string english)
    {
        string text = GameText.Pick(spanish, english);
        if (string.IsNullOrWhiteSpace(text)) text = GameText.Pick(english, spanish);
        return text == null ? "" : text.Trim();
    }
}
