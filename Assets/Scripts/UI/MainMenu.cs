using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using AK.Wwise;

public class MainMenu : MonoBehaviour
{
    [Header("Evento de musica del menu")]
    [SerializeField] private AK.Wwise.Event musicEvent;

    [Header("Evento para detener la musica")]
    [SerializeField] private AK.Wwise.Event stopMusicEvent;

    [Header("Evento para el hover")]
    [SerializeField] private AK.Wwise.Event buttonHoverEvent;

    [Header("Primer Nivel")]
    [SerializeField] private string gameSceneName = "Level 1";

    [Header("Manager de Audio")]
    [SerializeField] private AudioSettingsUI audioSettingsUI;

    //para la intro si es que da a nueva partida
    [SerializeField] private IntroSequence introSequence;
    //[Header("Manager de Idioma")]
    //[SerializeField] private LanguageSettingsUI languageSettingsUI;

    private VisualElement root;
    private Button newGameButton;
    private Button continueButton;
    private Button optionsButton;
    private Button backButton;
    private Button exitButton;
    private Button tutorialButton;
    [SerializeField] private string tutorialSceneName = "Tutorial";
    private OptionsView options;
    private VisualElement content;

    private VisualElement askTutorialPanel;
    private Button askTutorialYesButton;
    private Button askTutorialNoButton;

    private VisualElement creditsPanel;
    private VisualElement creditsBackground;
    private Button creditsButton;
    private Button creditsBackButton;

    private VisualElement confirmNewGamePanel;
    private Button confirmNewGameButton;
    private Button cancelNewGameButton;

    private void OnEnable()
    {
        TutorialModeFlag.IsActive = false;
        TutorialModeFlag.IsActive = false;
        Time.timeScale = 1f;
        // Se puede llegar desde el juego con el mouse bloqueado
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;
        root = GetComponent<UIDocument>().rootVisualElement;

        root.Query<Button>().ForEach(button =>
        {
            button.RegisterCallback<MouseEnterEvent>(OnButtonHover);
        });

        musicEvent.Post(gameObject);

        content = root.Q<VisualElement>("Content");
        newGameButton = root.Q<Button>("NewGameButton");
        continueButton = root.Q<Button>("ContinueButton");
        optionsButton = root.Q<Button>("OptionsButton");
        backButton = root.Q<Button>("OptionsBackButton");
        exitButton = root.Q<Button>("ExitButton");
        options = new OptionsView(root, audioSettingsUI);
        tutorialButton = root.Q<Button>("TutorialButton");

        confirmNewGamePanel = root.Q<VisualElement>("ConfirmNewGamePanel");
        confirmNewGameButton = root.Q<Button>("ConfirmNewGameButton");
        cancelNewGameButton = root.Q<Button>("CancelNewGameButton");

        askTutorialPanel = root.Q<VisualElement>("AskTutorialPanel");
        askTutorialYesButton = root.Q<Button>("AskTutorialYesButton");
        askTutorialNoButton = root.Q<Button>("AskTutorialNoButton");

        if (newGameButton != null)
            newGameButton.clicked += OpenConfirmNewGame;

        if (confirmNewGameButton != null)
            confirmNewGameButton.clicked += StartNewGame;

        if (cancelNewGameButton != null)
            cancelNewGameButton.clicked += CloseConfirmNewGame;

        if (continueButton != null)
        {
            continueButton.clicked += ContinueGame;
            continueButton.SetEnabled(GameProgressManager.HasSaveData);
        }

        if (exitButton != null)
        {
            exitButton.clicked += ExitGame;

            #if UNITY_WEBGL && !UNITY_EDITOR
                        exitButton.SetEnabled(false);
            #endif
        }

        if (optionsButton != null)
            optionsButton.clicked += OpenOptions;

        if (backButton != null)
            backButton.clicked += CloseOptions;


        if (tutorialButton != null)
            tutorialButton.clicked += StartTutorial;


        if (askTutorialYesButton != null)
            askTutorialYesButton.clicked += AskTutorialYes;

        if (askTutorialNoButton != null)
            askTutorialNoButton.clicked += AskTutorialNo;

        creditsPanel = root.Q<VisualElement>("CreditsPanel");
        creditsButton = root.Q<Button>("CreditsButton");
        creditsBackButton = root.Q<Button>("CreditsBackButton");

        if (creditsButton != null)
        {
            creditsButton.text = GameText.Pick("Créditos", "Credits");
            creditsButton.clicked += OpenCredits;
        }

        if (creditsBackButton != null)
        {
            creditsBackButton.text = GameText.Pick("Volver", "Back");
            creditsBackButton.clicked += CloseCredits;
        }

        creditsPanel.style.display = DisplayStyle.None;
        askTutorialPanel.style.display = DisplayStyle.None;
        confirmNewGamePanel.style.display = DisplayStyle.None;
    }

    private void OpenCredits()
    {
        content.style.display = DisplayStyle.None;

        // El fondo es el mismo que el de los créditos de los finales
        if (creditsBackground != null) creditsBackground.RemoveFromHierarchy();
        creditsBackground = GameCredits.BuildBackground();
        creditsPanel.Insert(0, creditsBackground);

        VisualElement body = creditsPanel.Q<VisualElement>("CreditsBody");
        body.Clear();
        body.Add(GameCredits.Build(new StyleFontDefinition(creditsBackButton.resolvedStyle.unityFontDefinition)));

        creditsPanel.style.display = DisplayStyle.Flex;
    }

    private void CloseCredits()
    {
        creditsPanel.style.display = DisplayStyle.None;
        content.style.display = DisplayStyle.Flex;
    }

    private void OnDisable()
    {
        if (root == null)
            return;

        options.Close();

        root.Query<Button>().ForEach(button =>
        {
            button.UnregisterCallback<MouseEnterEvent>(OnButtonHover);
        });

        if (newGameButton != null)
            newGameButton.clicked -= OpenConfirmNewGame;

        if (confirmNewGameButton != null)
            confirmNewGameButton.clicked -= StartNewGame;

        if (cancelNewGameButton != null)
            cancelNewGameButton.clicked -= CloseConfirmNewGame;

        if (continueButton != null)
            continueButton.clicked -= ContinueGame;

        if (optionsButton != null)
            optionsButton.clicked -= OpenOptions;

        if (backButton != null)
            backButton.clicked -= CloseOptions;

        if (exitButton != null)
            exitButton.clicked -= ExitGame;

        if (tutorialButton != null)
            tutorialButton.clicked -= StartTutorial;

        if (creditsButton != null)
            creditsButton.clicked -= OpenCredits;

        if (creditsBackButton != null)
            creditsBackButton.clicked -= CloseCredits;

        if (askTutorialYesButton != null)
            askTutorialYesButton.clicked -= AskTutorialYes;

        if (askTutorialNoButton != null)
            askTutorialNoButton.clicked -= AskTutorialNo;

        stopMusicEvent.Post(gameObject);
    }

    private void OnButtonHover(MouseEnterEvent evt)
    {
        buttonHoverEvent.Post(gameObject);
    }

    private void StartTutorial()
    {
        stopMusicEvent.Post(gameObject);
        LoadingScreen.Load(tutorialSceneName);
    }

    private void OpenConfirmNewGame()
    {
        if (!GameProgressManager.HasSaveData)
        {
            // Quien ya terminó el tutorial no vuelve a verlo ofrecido
            if (GameSettings.TutorialCompleted)
            {
                StartNewGame();
                return;
            }

            content.style.display = DisplayStyle.None;
            askTutorialPanel.style.display = DisplayStyle.Flex;
            return;
        }

        content.style.display = DisplayStyle.None;
        confirmNewGamePanel.style.display = DisplayStyle.Flex;
    }

    private void AskTutorialYes()
    {
        askTutorialPanel.style.display = DisplayStyle.None;
        StartTutorial();
    }

    private void AskTutorialNo()
    {
        askTutorialPanel.style.display = DisplayStyle.None;
        content.style.display = DisplayStyle.Flex;
        StartNewGame();
    }

    private void CloseConfirmNewGame()
    {
        confirmNewGamePanel.style.display = DisplayStyle.None;
        content.style.display = DisplayStyle.Flex;
    }

    private void StartNewGame()
    {
        Debug.Log("Cargando Level 1 directamente");

        GameSettings.DeleteAllKeepingSettings();

        HomeStorage.Instance.Load();
        GameProgressManager.Instance.ResetForNewGame();

        stopMusicEvent.Post(gameObject);

        LoadingScreen.Load(gameSceneName);
    }

    private void ContinueGame()
    {
        stopMusicEvent.Post(gameObject);

        HomeStorage.Instance.Load();
        GameProgressManager.Instance.Load();
        GameProgressManager.Instance.Resume();
        GameProgressManager.Instance.RequestWelcomeFade();

        LoadingScreen.Load(gameSceneName);
    }

    private void OpenOptions()
    {
        content.style.display = DisplayStyle.None;
        options.Open();
    }

    private void CloseOptions()
    {
        options.Close();
        content.style.display = DisplayStyle.Flex;
    }

    private void ExitGame()
    {
        stopMusicEvent.Post(gameObject);
        Application.Quit();
    }
}