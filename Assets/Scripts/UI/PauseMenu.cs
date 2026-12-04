using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Unity.Cinemachine;

[RequireComponent(typeof(UIDocument), typeof(AudioSettingsUI))]
public class PauseMenu : MonoBehaviour
{
    // Con las opciones abiertas se oscurece menos, para ver cómo queda el brillo y el FOV
    private const string LightOverlayClass = "pause-overlay--light";

    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private CinemachineBrain cinemachineBrain;

    private VisualElement root;
    private VisualElement overlay;
    private VisualElement content;
    private OptionsView options;

    // Lo consulta DayTransition: si el menú está abierto, el tiempo lo suelta el menú
    public static bool IsPaused { get; private set; }

    private InputAction pauseAction;
    private bool isPaused;
    private bool optionsOpen;
    private float previousTimeScale;

    private void Awake()
    {
        pauseAction = playerInput.actions["Pause"];

        VisualElement uiRoot = GetComponent<UIDocument>().rootVisualElement;

        root = uiRoot.Q<VisualElement>("PauseMenuRoot");
        overlay = uiRoot.Q<VisualElement>("Overlay");
        content = uiRoot.Q<VisualElement>("Content");
        options = new OptionsView(root, GetComponent<AudioSettingsUI>());

        uiRoot.Q<Button>("ResumeButton").clicked += Resume;
        uiRoot.Q<Button>("OptionsButton").clicked += OpenOptions;
        uiRoot.Q<Button>("OptionsBackButton").clicked += CloseOptions;
        uiRoot.Q<Button>("MainMenuButton").clicked += GoToMainMenu;
        Button exitButton = uiRoot.Q<Button>("ExitButton");
        exitButton.clicked += ExitGame;

        root.style.display = DisplayStyle.None;

        //para q quite el boton de salir del game en caso de q este en itchio
        #if UNITY_WEBGL && !UNITY_EDITOR
                exitButton.SetEnabled(false);
        #endif
    }

    private void OnEnable() => pauseAction.performed += OnPausePressed;

    private void OnDisable()
    {
        pauseAction.performed -= OnPausePressed;
        IsPaused = false;
        options.Close();
    }

    private void OnPausePressed(InputAction.CallbackContext ctx)
    {
        // Con el compendio abierto, la tecla de pausa solo lo cierra
        if (GrimoireController.IsOpen)
        {
            GrimoireController.Instance.CloseBook();
            return;
        }

        // Lo mismo con las cartas del buzón y la lista de pedidos
        if (OrderScreenUI.CloseIfOpen() || ActiveOrdersUI.CloseIfOpen() || SleepPrompt.CloseIfOpen()) return;

        // Con el cartel del día, la historia o la carga en pantalla no se puede abrir la pausa
        if (!isPaused && (DayTransition.IsBusy || LoadingScreen.IsLoading)) return;

        if (optionsOpen) CloseOptions();
        else if (isPaused) Resume();
        else Pause();
    }

    private void Pause()
    {
        isPaused = true;
        IsPaused = true;

        // En plena transición el 0 es de ella, no un tiempo a recordar: al terminar el juego corre normal
        previousTimeScale = DayTransition.IsBusy ? 1f : Time.timeScale;
        Time.timeScale = 0f;

        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;

        ApplyTexts();
        root.style.display = DisplayStyle.Flex;
        content.style.display = DisplayStyle.Flex;
    }

    private void Resume()
    {
        isPaused = false;
        IsPaused = false;

        // Si la transición sigue en curso el tiempo queda detenido hasta que ella termine
        Time.timeScale = DayTransition.IsBusy ? 0f : previousTimeScale;
        root.style.display = DisplayStyle.None;

        if (cinemachineBrain != null && cinemachineBrain.enabled)
        {
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;
        }
    }

    private void OpenOptions()
    {
        optionsOpen = true;
        overlay.AddToClassList(LightOverlayClass);
        content.style.display = DisplayStyle.None;
        options.Open();
    }

    private void CloseOptions()
    {
        optionsOpen = false;
        options.Close();
        overlay.RemoveFromClassList(LightOverlayClass);
        ApplyTexts(); // el idioma pudo cambiar
        content.style.display = DisplayStyle.Flex;
    }

    private void ApplyTexts()
    {
        Text("Title", "Pausa", "Paused");
        Text("ResumeButton", "Reanudar", "Resume");
        Text("OptionsButton", "Opciones", "Options");
        Text("MainMenuButton", "Menú Principal", "Main Menu");
        Text("ExitButton", "Salir", "Quit");
    }

    private void Text(string element, string spanish, string english) =>
        root.Q<TextElement>(element).text = GameText.Pick(spanish, english);

    private void GoToMainMenu()
    {
        IsPaused = false;
        Time.timeScale = 1f;
        LoadingScreen.Load(mainMenuSceneName);
    }

    private void ExitGame()
    {
        Application.Quit();
    }
}
