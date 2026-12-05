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

    // withCatPage: al dormir, del día 2 en adelante, una página corta del gato contando cómo va todo
    public void PlayDayIntro(int day, Action onComplete = null, bool withCatPage = false)
    {
        if (transitionCoroutine != null) return;
        transitionCoroutine = StartCoroutine(PlayDayIntroRoutine(day, onComplete, withCatPage));
    }

    // Texto provisional de Faelim narrando cómo va Ofelia; el último se repite si la partida llega más lejos
    private static string CatPage(int day)
    {
        int total = GameProgressManager.TotalDays;
        int left = Mathf.Max(0, total - day);
        int missing = Mathf.Max(0, SleepPotionBox.DefaultCost - GameProgressManager.Instance.Money);

        if (day >= total)
        {
            return GameText.Pick(
                "Hoy llega el paquete. Ofelia apenas se sostiene en pie y las ojeras ya le llegan al suelo. Si hoy no hay poción, no habrá mañana en que descansar.",
                "The parcel arrives today. Ofelia can barely stand and her dark circles reach the floor. If there's no potion today, there will be no tomorrow to rest in.");
        }

        if (day == 2)
        {
            return GameText.Pick(
                $"Ofelia se despertó con más ojeras que ayer. Faltan {left} días para que llegue el paquete, y ella sigue fingiendo que no está tan cansada.",
                $"Ofelia woke up with even darker circles than yesterday. {left} days until the parcel arrives, and she keeps pretending she isn't that tired.");
        }

        if (missing > 0)
        {
            return GameText.Pick(
                $"A Ofelia todavía le faltan {missing} monedas para abrir el sello del paquete, y quedan {left} días. Murmura que un pedido más y duerme... pero ambos sabemos que no es cierto.",
                $"Ofelia is still {missing} coins short of breaking the parcel's seal, with {left} days left. She mutters that one more order and she'll sleep... but we both know that isn't true.");
        }

        return GameText.Pick(
            $"Ofelia ya juntó el oro para el sello. Solo quedan {left} días de espera, y ella los llena de pociones para no pensar en la almohada.",
            $"Ofelia has already gathered the gold for the seal. Only {left} days of waiting remain, and she fills them with potions so she won't think about her pillow.");
    }

    private IEnumerator PlayDayIntroRoutine(int day, Action onComplete, bool withCatPage = false)
    {
        PauseGame();

        // El oro de los pedidos ya se cobró al entregarlos
        moneyValue.text = GameProgressManager.Instance.Money.ToString();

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

        // La página de Faelim va primero, sobre negro; después entra el cartel del día con sus datos
        bool catPage = withCatPage && day >= 2 && !TutorialModeFlag.IsActive;
        if (catPage)
        {
            winScreen.style.display = DisplayStyle.Flex;
            winScreen.style.opacity = 0f;
            winLabel.style.fontSize = 44;
            winLabel.text = "";

            yield return FadeElement(winScreen, 0f, 1f);
            yield return ShowStoryPages(new[] { CatPage(day) });
        }

        transitionPanel.style.display = DisplayStyle.Flex;
        transitionPanel.style.opacity = 0f;
        if (catPage) transitionPanel.BringToFront();

        yield return Fade(0f, 1f);

        if (catPage)
        {
            winScreen.style.display = DisplayStyle.None;
            winLabel.style.fontSize = StyleKeyword.Null;
        }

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
    public void PlayNewGameIntro(int day)
    {
        if (transitionCoroutine != null) return;
        transitionCoroutine = StartCoroutine(PlayNewGameIntroRoutine(day));
    }

    private IEnumerator PlayNewGameIntroRoutine(int day)
    {
        PauseGame();
        SetHudVisible(false);

        // Arranca ya en negro: así no se ve la casa un instante antes del texto
        winScreen.style.display = DisplayStyle.Flex;
        winScreen.style.opacity = 1f;
        winLabel.style.fontSize = 56;
        winLabel.text = "";

        // Mientras la pantalla de carga sigue arriba no corre la historia
        while (LoadingScreen.IsLoading)
            yield return null;

        yield return new WaitForSecondsRealtime(0.4f);

        int days = GameProgressManager.TotalDays;
        int cost = SleepPotionBox.DefaultCost;
        string[] pages =
        {
            GameText.Pick(
                "En las profundidades del bosque encantado, vivía una bruja muy despistada. Sin embargo, sus dificultades para dormir eran lo que ahora más le preocupaba.",
                "In the depths of the enchanted forest lived a very absent-minded witch. Yet her trouble sleeping was what worried her most now."),
            GameText.Pick(
                "\"Anoche tomé mi última poción del sueño pesado, ¡este insomnio me tiene harta!\", exclamó ella frustrada, ya que su receta especial era lo único que la ayudaba a dormir.",
                "\"Last night I drank my last deep sleep potion, this insomnia has me fed up!\", she exclaimed in frustration, since her special recipe was the only thing that helped her sleep."),
            GameText.Pick(
                $"\"Ya envié a Faelim a encargar el ingrediente que me falta, pero llega en {days - 1} días. Debería ponerme a preparar pedidos para ganar oro\", pensó cansada para sí misma.",
                $"\"I've already sent Faelim to order the ingredient I'm missing, but it arrives in {days - 1} days. I should start preparing orders to earn gold\", she thought wearily to herself."),
            GameText.Pick(
                $"\"Si no tengo {cost} monedas a tiempo, no voy a poder abrir el sello mágico del paquete... Malditos mercaderes avaros, ¡¿qué tan difícil puede ser conseguir el ojo de leprechaun?! ¡Qué descaro!\"",
                $"\"If I don't have {cost} coins in time, I won't be able to break the package's magic seal... Damn greedy merchants, how hard can it be to get a leprechaun's eye?! The nerve!\""),
            GameText.Pick(
                $"\"Mi cuerpo existe arraigado al mundo mortal, por lo que no puedo estar más de {days} días sin dormir. Los entes de mi naturaleza colapsamos de formas retorcidas que quisiera no experimentar...\", recordó la bruja levantándose a trabajar.",
                $"\"My body exists rooted in the mortal world, so I can't go more than {days} days without sleep. Beings of my nature collapse in twisted ways I'd rather not experience...\", the witch remembered as she got up to work.")
        };

        yield return ShowStoryPages(pages);

        // El día 1 pausa por su cuenta: se suelta la pausa de acá para que no recuerde un tiempo detenido
        ResumeGame();

        // El panel del día aparece por encima del negro y recién entonces se retira la pantalla de historia
        transitionPanel.BringToFront();

        yield return PlayDayIntroRoutine(day, () =>
        {
            winScreen.style.display = DisplayStyle.None;
            winLabel.style.fontSize = StyleKeyword.Null;
        });
    }

    // Muestra las páginas de historia de a una sobre la pantalla negra; cada una avanza con clic o tecla
    private IEnumerator ShowStoryPages(string[] pages)
    {
        Label hint = new Label(GameText.Pick("Clic o cualquier tecla para seguir", "Click or press any key to continue"));
        hint.style.position = Position.Absolute;
        hint.style.bottom = 40;
        hint.style.left = 0;
        hint.style.right = 0;
        hint.style.unityTextAlign = TextAnchor.MiddleCenter;
        hint.style.fontSize = 26;
        hint.style.unityFontDefinition = winLabel.resolvedStyle.unityFontDefinition;
        hint.style.color = new Color(1f, 1f, 1f, 0.55f);
        hint.style.opacity = 0f;
        hint.pickingMode = PickingMode.Ignore;
        winScreen.Add(hint);

        foreach (string page in pages)
        {
            winLabel.text = page;
            winLabel.style.opacity = 0f;
            yield return FadeElement(winLabel, 0f, 1f);

            yield return new WaitForSecondsRealtime(1.2f);
            hint.style.opacity = 1f;

            while (!AnyInputPressed())
                yield return null;

            hint.style.opacity = 0f;
            yield return FadeElement(winLabel, 1f, 0f);
        }

        hint.RemoveFromHierarchy();
        winLabel.text = "";
        winLabel.style.opacity = StyleKeyword.Null;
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
        winLabel.style.fontSize = 56;
        winLabel.text = "";

        yield return FadeElement(winScreen, 0f, 1f);
        yield return new WaitForSecondsRealtime(0.4f);

        string[] pages =
        {
            GameText.Pick(
                "Faelim cumplió su palabra.\nCon el ingrediente especial, la poción de sueño quedó lista.",
                "Faelim kept his word.\nWith the special ingredient, the sleep potion was finally ready."),
            GameText.Pick(
                "Un trago, y el bosque por fin se quedó en silencio.\nAl fin puedo descansar de verdad.",
                "One sip, and the forest finally went quiet.\nAt last I can truly rest."),
            GameText.Pick("Dulces sueños.\n\nFin", "Sweet dreams.\n\nThe End")
        };

        yield return ShowStoryPages(pages);

        Time.timeScale = 1f;
        LoadingScreen.Load("MainMenu");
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

    // beforeExit corre al terminar el texto, antes de volver al menú (por ejemplo, para bajar la música)
    public void PlayLoseEnding(IEnumerator beforeExit = null)
    {
        StartCoroutine(PlayLoseEndingRoutine(beforeExit));
    }

    private IEnumerator PlayLoseEndingRoutine(IEnumerator beforeExit)
    {
        endingPlaying = true;
        PauseGame();

        SetHudVisible(false);

        winScreen.style.display = DisplayStyle.Flex;
        winScreen.style.opacity = 0f;
        winLabel.style.fontSize = 56;
        winLabel.text = "";

        yield return FadeElement(winScreen, 0f, 1f);
        yield return new WaitForSecondsRealtime(0.4f);

        string[] pages =
        {
            GameProgressManager.Instance != null && GameProgressManager.Instance.SleepIngredientObtained
                ? GameText.Pick(
                    "Tenía el ingrediente especial, pero no llegué a preparar la poción.\nEl tiempo se me escurrió entre los dedos.",
                    "I had the special ingredient, but I never managed to brew the potion.\nTime slipped through my fingers.")
                : GameText.Pick(
                    "Llegó el día y no tenía el oro.\nFaelim se fue con el ingrediente especial y no volvió a mirarme.",
                    "The day came and I didn't have the gold.\nFaelim left with the special ingredient and never looked back."),
            GameText.Pick(
                "Sin la poción, las noches se hicieron eternas...\ny la locura terminó de consumirme.",
                "Without the potion, the nights became endless...\nand madness finally consumed me."),
            GameText.Pick("Nunca más volví a dormir.\n\nFin", "I never slept again.\n\nThe End")
        };

        yield return ShowStoryPages(pages);

        if (beforeExit != null) yield return beforeExit;

        Time.timeScale = 1f;
        LoadingScreen.Load("MainMenu");
    }
}