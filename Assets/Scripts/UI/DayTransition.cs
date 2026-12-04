using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.Localization.Settings;
using System.Linq;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;


public class DayTransition : MonoBehaviour
{
    public enum TransitionType
    {
        Automatic,
        EndOfNight,
        EndOfDay
    }

    [SerializeField] private TransitionType transitionType = TransitionType.Automatic;
    [SerializeField] private float fadeDuration = 0.8f;
    [SerializeField] private float textDuration = 2f;
    [SerializeField] private bool triggerOnlyOnce = true;
    private const int SanityAtLastDay = 10; //la cordura baja pareja hasta este valor en el último día

    // manejo de menus
    [SerializeField] private UIDocument hudDocument;
    [SerializeField] private bool useAutomaticTrigger = true;
    private Image[] icons;

    private UIDocument uiDocument;
    private HUDController mainHud;
    private VisualElement transitionPanel;
    private Label dayTitle;
    private Label daySubtitle;
    private VisualElement winScreen;
    private Label winLabel;

    private VisualElement inventoryItemContainer;

    private static DayTransition current;

    private Coroutine transitionCoroutine;
    private float previousTimeScale;
    private bool hasTriggered;
    private bool endingPlaying;

    // Mientras corre una transición o un final, el tiempo lo maneja esta clase: la pausa no debe tocarlo
    // Con el texto del día ya a la vista, antes de que vuelva el juego (el tutorial termina ahí)
    public static event Action IntroTextShown;

    public static bool IsBusy => current != null && (current.transitionCoroutine != null || current.endingPlaying);

    private Label moneyValue;
    private Label inventoryValue;
    private Label sanityValue;

    private void Awake()
    {
        current = this;
        uiDocument = GetComponent<UIDocument>();

        VisualElement root = uiDocument.rootVisualElement;

        transitionPanel = root.Q<VisualElement>("TransitionDayPanel");
        dayTitle = root.Q<Label>("DayTransitionTitle");
        daySubtitle = root.Q<Label>("DayTransitionSubtitle");

        moneyValue = root.Q<Label>("MoneyValue");
        inventoryValue = root.Q<Label>("InventoryValue");
        sanityValue = root.Q<Label>("SanityValue");

        inventoryItemContainer = root.Q<VisualElement>("Item2");

        winScreen = root.Q<VisualElement>("WinScreen");
        winLabel = root.Q<Label>("WinLabel");
        winScreen.style.display = DisplayStyle.None;

        icons = root
            .Query<Image>(className: "transition-icon")
            .ToList()
            .ToArray();

        if (icons.Length >= 3)
        {
            icons[0].sprite = Resources.Load<Sprite>("Icons/1");
            icons[1].sprite = Resources.Load<Sprite>("Icons/2");
            icons[2].sprite = Resources.Load<Sprite>("Icons/3");
        }

        transitionPanel.style.display = DisplayStyle.None;
        transitionPanel.style.opacity = 0f;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!useAutomaticTrigger) return;

        if (!other.CompareTag("Player"))
            return;

        if (triggerOnlyOnce && hasTriggered)
            return;

        hasTriggered = true;

        GameProgressManager progress = GameProgressManager.Instance;
        TransitionType type = progress.IsNightActive ? TransitionType.EndOfNight : TransitionType.EndOfDay;

        Play(type);
    }

    public void Play(TransitionType type, Action onComplete = null)
    {
        if (transitionCoroutine != null) return;
        transitionCoroutine = StartCoroutine(PlayTransition(type, onComplete));
    }

    private IEnumerator PlayTransition(TransitionType type, Action onComplete)
    {
        PauseGame();

        SetValues();

        SetHudVisible(false);

        string language = LocalizationSettings.SelectedLocale.Identifier.Code;

        if (type == TransitionType.EndOfDay)
        {
            if (language == "es")
            {
                dayTitle.text = "Fin del día";
                daySubtitle.text = "La noche comienza...";
            }
            else
            {
                dayTitle.text = "End of the day";
                daySubtitle.text = "The night begins...";
            }
        }
        else if (type == TransitionType.EndOfNight)
        {
            int day = GameProgressManager.Instance.CurrentDay + 1;

            if (language == "es")
            {
                dayTitle.text = "Día " + day;
                daySubtitle.text = "Un nuevo día comienza...";
            }
            else
            {
                dayTitle.text = "Day " + day;
                daySubtitle.text = "A new day begins...";
            }
        }

        transitionPanel.style.display = DisplayStyle.Flex;
        transitionPanel.style.opacity = 0f;

        yield return Fade(0f, 1f);

        Coroutine breathingCoroutine = StartCoroutine(BreatheSubtitle());

        yield return new WaitForSecondsRealtime(textDuration);

        StopCoroutine(breathingCoroutine);
        daySubtitle.RemoveFromClassList("breathing");

        onComplete?.Invoke();

        yield return Fade(1f, 0f);

        transitionPanel.style.display = DisplayStyle.None;

        SetHudVisible(true);

        ResumeGame();

        transitionCoroutine = null;
    }

    private IEnumerator BreatheSubtitle()
    {
        bool breathing = false;

        while (true)
        {
            breathing = !breathing;

            if (breathing)
                daySubtitle.AddToClassList("breathing");
            else
                daySubtitle.RemoveFromClassList("breathing");

            yield return new WaitForSecondsRealtime(1.8f);
        }
    }

    public void PlayDayIntro(int day, int moneyBeforeSleep, Action onComplete = null)
    {
        if (transitionCoroutine != null) return;
        transitionCoroutine = StartCoroutine(PlayDayIntroRoutine(day, moneyBeforeSleep, onComplete));
    }

    private IEnumerator PlayDayIntroRoutine(int day, int moneyBeforeSleep, Action onComplete)
    {
        PauseGame();

        int earnedToday = GameProgressManager.Instance.Money - moneyBeforeSleep;
        moneyValue.text = earnedToday > 0
            ? $"{moneyBeforeSleep} + {earnedToday}"
            : moneyBeforeSleep.ToString();

        sanityValue.text = GetSanityText();
        inventoryItemContainer.style.display = DisplayStyle.None;

        SetHudVisible(false);

        if (TutorialModeFlag.IsActive)
        {
            dayTitle.text = GameText.Pick("Tutorial completo", "Tutorial complete");
            daySubtitle.text = GameText.Pick("Cobraste tus pedidos. Ahora, a trabajar de verdad...", "You got paid for your orders. Now, time for real work...");
        }
        // Al continuar una partida se puede volver de día
        else if (GameProgressManager.Instance.IsNightActive)
        {
            dayTitle.text = GameText.Pick("Noche ", "Night ") + day;
            daySubtitle.text = GameText.Pick("La oscuridad comienza...", "Darkness falls...");
        }
        else
        {
            dayTitle.text = GameText.Pick("Día ", "Day ") + day;
            daySubtitle.text = GameText.Pick("El sol ya está alto...", "The sun is already up...");
        }

        transitionPanel.style.display = DisplayStyle.Flex;
        transitionPanel.style.opacity = 0f;

        yield return Fade(0f, 1f);

        Coroutine breathingCoroutine = StartCoroutine(BreatheSubtitle());
        yield return new WaitForSecondsRealtime(textDuration);
        StopCoroutine(breathingCoroutine);
        daySubtitle.RemoveFromClassList("breathing");

        onComplete?.Invoke();
        IntroTextShown?.Invoke();

        yield return Fade(1f, 0f);

        transitionPanel.style.display = DisplayStyle.None;

        SetHudVisible(true);

        ResumeGame();
        transitionCoroutine = null;
    }

    // Partida nueva: pantalla negra con lo que le pasó a Ofelia, y recién ahí el día 1
    public void PlayNewGameIntro(int day, int money)
    {
        if (transitionCoroutine != null) return;
        transitionCoroutine = StartCoroutine(PlayNewGameIntroRoutine(day, money));
    }

    private IEnumerator PlayNewGameIntroRoutine(int day, int money)
    {
        PauseGame();
        SetHudVisible(false);

        // Arranca ya en negro: así no se ve la casa un instante antes del texto
        winScreen.style.display = DisplayStyle.Flex;
        winScreen.style.opacity = 1f;
        winLabel.style.fontSize = 56;
        winLabel.text = "";

        yield return new WaitForSecondsRealtime(0.6f);

        winLabel.text = GameText.Pick(
            $"Me quedé sin el ingrediente especial. Ya lo pedí, pero llega en {GameProgressManager.TotalDays} días. Tengo que juntar {SleepPotionBox.DefaultCost} de oro para cuando llegue.",
            $"I ran out of the special ingredient. I've already ordered it, but it arrives in {GameProgressManager.TotalDays} days. I need to save up {SleepPotionBox.DefaultCost} gold for when it comes.");

        yield return new WaitForSecondsRealtime(3f);

        while (PauseMenu.IsPaused || !AnyInputPressed())
            yield return null;

        // El día 1 pausa por su cuenta: se suelta la pausa de acá para que no recuerde un tiempo detenido
        ResumeGame();

        // El panel del día aparece por encima del negro y recién entonces se retira la pantalla de historia
        transitionPanel.BringToFront();

        yield return PlayDayIntroRoutine(day, money, () =>
        {
            winScreen.style.display = DisplayStyle.None;
            winLabel.style.fontSize = StyleKeyword.Null;
        });
    }

    private static bool AnyInputPressed()
    {
        bool key = Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame;
        bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        return key || click;
    }

    public void HideHud() => SetHudVisible(false);

    // Durante las transiciones se esconde todo el HUD: el principal y los atajos
    private void SetHudVisible(bool visible)
    {
        DisplayStyle display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        // Un documento apagado (por ejemplo los atajos de teclas) no tiene raíz
        if (hudDocument != null && hudDocument.rootVisualElement != null)
            hudDocument.rootVisualElement.style.display = display;

        if (mainHud == null)
            mainHud = FindFirstObjectByType<HUDController>();

        if (mainHud != null)
            mainHud.GetComponent<UIDocument>().rootVisualElement.style.display = display;
    }

    // Porcentaje de sanidad del día actual; también lo muestra el HUD
    public int SanityPercent
    {
        get
        {
            GameProgressManager progress = GameProgressManager.Instance;
            if (!progress.IsInsane) return 100;

            float elapsed = Mathf.Clamp01((progress.CurrentDay - 1) / (float)(GameProgressManager.TotalDays - 1));
            return Mathf.RoundToInt(Mathf.Lerp(100f, SanityAtLastDay, elapsed));
        }
    }

    private string GetSanityText() => SanityPercent + "%";



    private void PauseGame()
    {
        // Si el tiempo ya estaba detenido (menú de pausa) no se recuerda ese 0: se volvería a trabar al terminar
        previousTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
    }

    private void ResumeGame()
    {
        // Con el menú de pausa abierto el tiempo sigue detenido; el menú lo suelta al reanudar
        if (PauseMenu.IsPaused) return;

        Time.timeScale = previousTimeScale;
    }

    private IEnumerator Fade(float from, float to)
    {
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / fadeDuration);

            transitionPanel.style.opacity =
                Mathf.Lerp(from, to, t);

            yield return null;
        }

        transitionPanel.style.opacity = to;
    }

    private void SetValues()
    {
        GameProgressManager progress = GameProgressManager.Instance;

        moneyValue.text = progress.Money.ToString();
        inventoryValue.text = progress.InventoryCount.ToString();
        sanityValue.text = GetSanityText();
    }

    public void PlayWinEnding()
    {
        StartCoroutine(PlayWinEndingRoutine());
    }

    private IEnumerator PlayWinEndingRoutine()
    {
        endingPlaying = true;
        PauseGame();

        SetHudVisible(false);

        winScreen.style.display = DisplayStyle.Flex;
        winScreen.style.opacity = 0f;
        winLabel.text = "";

        yield return FadeElement(winScreen, 0f, 1f);

        winLabel.text = "AL FIN PUDISTE DESCANSAR DE VERDAD";

        float elapsed = 0f;
        const float minWait = 3f;
        while (elapsed < minWait)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        while (Keyboard.current == null || !Keyboard.current.anyKey.wasPressedThisFrame)
            yield return null;

        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }

    private IEnumerator FadeElement(VisualElement element, float from, float to)
    {
        float elapsed = 0f;

        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / fadeDuration);
            element.style.opacity = Mathf.Lerp(from, to, t);
            yield return null;
        }

        element.style.opacity = to;
    }

    public void PlayLoseEnding()
    {
        StartCoroutine(PlayLoseEndingRoutine());
    }

    private IEnumerator PlayLoseEndingRoutine()
    {
        endingPlaying = true;
        PauseGame();

        SetHudVisible(false);

        winScreen.style.display = DisplayStyle.Flex;
        winScreen.style.opacity = 0f;
        winLabel.text = "";

        yield return FadeElement(winScreen, 0f, 1f);

        winLabel.text = "LA LOCURA TE CONSUMIÓ POR NO PODER DESCANSAR...";

        float elapsed = 0f;
        const float minWait = 3f;
        while (elapsed < minWait)
        {
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        while (Keyboard.current == null || !Keyboard.current.anyKey.wasPressedThisFrame)
            yield return null;

        Time.timeScale = 1f;
        SceneManager.LoadScene("MainMenu");
    }
}