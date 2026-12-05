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

    // Sol y luna: el que estaba se va cerrando los ojos y el otro llega abriéndolos
    private const float SkyFadeOut = 2.5f; // el fondo negro se va de a poco
    private const float SkyDuration = 6.5f;
    private const float SkyHoldStart = 0.8f;
    private const float SkyHoldEnd = 0.9f;
    private const float MoonAspect = 1428f / 1485f;
    private const float SunAspect = 1429f / 1457f;
    private const int SkyFrames = 4;

    private VisualElement skyStage;
    private VisualElement skySpacer;
    private VisualElement skyBodyOut;
    private VisualElement skyBodyIn;
    private VisualElement transitionIcons;
    private Texture2D[] moonFrames;
    private Texture2D[] sunFrames;
    private bool skyRunning;
    private GameProgressManager subscribedProgress;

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
        transitionIcons = root.Q<VisualElement>("TransitionIcons");
        skyStage = root.Q<VisualElement>("SkyStage");
        skySpacer = root.Q<VisualElement>("SkySpacer");
        skyBodyOut = root.Q<VisualElement>("SkyBodyOut");
        skyBodyIn = root.Q<VisualElement>("SkyBodyIn");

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

    private void Start()
    {
        subscribedProgress = GameProgressManager.Instance;
        if (subscribedProgress != null) subscribedProgress.OnDawnBroke += HandleDawn;
    }

    private void OnDestroy()
    {
        if (subscribedProgress != null) subscribedProgress.OnDawnBroke -= HandleDawn;
        if (current == this) current = null;
    }

    // Al amanecer sale la luna y llega el sol. El tutorial cierra con su propia pantalla
    private void HandleDawn()
    {
        if (TutorialModeFlag.IsActive || endingPlaying) return;

        PlayDayIntro(GameProgressManager.Instance.CurrentDay);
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

    // Lo que cuenta Faelim al empezar cada día, del 2 en adelante
    private static string CatPage(int day)
    {
        int total = GameProgressManager.TotalDays;
        int missing = Mathf.Max(0, SleepPotionBox.DefaultCost - GameProgressManager.Instance.Money);

        if (day >= total)
        {
            return GameText.Pick(
                $"Si Ofelia no prepara la {Hl("poción")} hoy, su cuerpo {Hl("colapsará")} y cambiará como es para siempre.",
                $"If Ofelia doesn't prepare the {Hl("potion")} today, her body will {Hl("collapse")} and change what she is forever.");
        }

        if (day == 2)
        {
            return GameText.Pick(
                "Ofelia se despertó aun más cansada que antes.\n\n" + (missing > 0 ? $"Necesita conseguir {Hl(missing + " monedas")} para pagar el {Hl("Ojo de Leprechaun")}." : $"Ya tiene el oro para pagar el {Hl("Ojo de Leprechaun")}."),
                "Ofelia woke up even more tired than before.\n\n" + (missing > 0 ? $"She needs to get {Hl(missing + " more coins")} to pay for the {Hl("Leprechaun's Eye")}." : $"She already has the gold to pay for the {Hl("Leprechaun's Eye")}."));
        }

        if (day == total - 1)
        {
            return GameText.Pick(
                "Ofelia está extremadamente cansada y al borde de la locura.\n\n" + (missing > 0 ? $"Necesita solo {Hl(missing + " monedas")}." : "Ya tiene el oro, solo falta esperar."),
                "Ofelia is extremely tired and on the edge of madness.\n\n" + (missing > 0 ? $"She only needs {Hl(missing + " more coins")}." : "She already has the gold, now she only has to wait."));
        }

        return GameText.Pick(
            "Ofelia se despertó con más ojeras que antes.\n\nAunque ella sigue fingiendo que no está cansada.",
            "Ofelia woke up with darker circles than before.\n\nThough she keeps pretending she isn't tired.");
    }

    private IEnumerator PlayDayIntroRoutine(int day, Action onComplete, bool withCatPage = false)
    {
        PauseGame();

        // El oro de los pedidos ya se cobró al entregarlos
        moneyValue.text = GameProgressManager.Instance.Money.ToString();

        sanityValue.text = GetSanityText();
        inventoryItemContainer.style.display = DisplayStyle.None;

        SetHudVisible(false);

        // Con el sol y la luna el cartel se ordena distinto; de día no lleva los datos
        bool toNight = GameProgressManager.Instance.IsNightActive;
        bool sky = !TutorialModeFlag.IsActive && LoadSkyFrames();
        bool showStats = TutorialModeFlag.IsActive || toNight;

        transitionPanel.EnableInClassList("sky-mode", sky);
        transitionIcons.style.display = showStats ? DisplayStyle.Flex : DisplayStyle.None;
        transitionIcons.style.top = sky ? new StyleLength(StyleKeyword.Auto) : new StyleLength(150f);
        skySpacer.style.height = 540f;
        // Con los datos debajo del astro hay que achicarlos para que entren en la pantalla
        transitionIcons.style.transformOrigin = new TransformOrigin(Length.Percent(50f), Length.Percent(100f));
        transitionIcons.style.scale = sky && showStats ? new Scale(new Vector3(0.62f, 0.62f, 1f)) : new StyleScale(StyleKeyword.Null);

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
            winLabel.style.fontSize = 74;
            winLabel.text = "";

            yield return FadeElement(winScreen, 0f, 1f);
            yield return ShowStoryPages(new[] { CatPage(day) });
        }

        transitionPanel.style.display = DisplayStyle.Flex;
        transitionPanel.style.opacity = 0f;
        if (catPage) transitionPanel.BringToFront();

        if (sky) StartCoroutine(PlaySky(toNight, showStats));

        yield return Fade(0f, 1f);

        if (catPage)
        {
            winScreen.style.display = DisplayStyle.None;
            winLabel.style.fontSize = StyleKeyword.Null;
        }

        Coroutine breathingCoroutine = StartCoroutine(BreatheSubtitle());
        yield return new WaitForSecondsRealtime(textDuration);
        while (skyRunning) yield return null;
        StopCoroutine(breathingCoroutine);
        daySubtitle.RemoveFromClassList("breathing");

        onComplete?.Invoke();
        IntroTextShown?.Invoke();

        yield return Fade(1f, 0f, sky ? SkyFadeOut : fadeDuration);

        transitionPanel.style.display = DisplayStyle.None;
        transitionPanel.RemoveFromClassList("sky-mode");

        SetHudVisible(true);

        ResumeGame();
        transitionCoroutine = null;
    }

    // Las ocho imágenes de los ojos (1 cerrados, 4 abiertos); sin ellas el cartel sale como siempre
    private bool LoadSkyFrames()
    {
        if (skyStage == null || skySpacer == null || skyBodyOut == null || skyBodyIn == null || transitionIcons == null)
            return false;

        if (moonFrames == null)
        {
            Texture2D[] moon = new Texture2D[SkyFrames + 1];
            Texture2D[] sun = new Texture2D[SkyFrames + 1];
            for (int i = 1; i <= SkyFrames; i++)
            {
                moon[i] = Resources.Load<Texture2D>("Icons/luna_" + i);
                sun[i] = Resources.Load<Texture2D>("Icons/sol_" + i);
                if (moon[i] == null || sun[i] == null) return false;
            }

            moonFrames = moon;
            sunFrames = sun;
        }

        return true;
    }

    // Se va el que estaba al centro, hacia abajo a la izquierda, cerrando los ojos;
    // llega el otro desde abajo a la derecha, abriéndolos hasta quedar en el centro
    private IEnumerator PlaySky(bool toNight, bool withStats)
    {
        skyRunning = true;
        skyBodyOut.style.opacity = 0f;
        skyBodyIn.style.opacity = 0f;

        // Unos cuadros para que el cartel termine de acomodarse y se sepa dónde queda el centro
        for (int i = 0; i < 10; i++)
        {
            yield return null;
            if (skySpacer.layout.height > 1f && skyStage.layout.width > 1f) break;
        }

        bool laidOut = skySpacer.layout.height > 1f && skyStage.layout.width > 1f;
        Rect stage = laidOut ? skyStage.layout : new Rect(0f, 0f, 1920f, 1080f);
        Vector2 center = laidOut ? skyStage.WorldToLocal(skySpacer.worldBound.center) : new Vector2(stage.width * 0.5f, stage.height * 0.6f);
        float height = laidOut ? skySpacer.layout.height * 0.92f : 320f;
        Texture2D[] outFrames = toNight ? sunFrames : moonFrames;
        Texture2D[] inFrames = toNight ? moonFrames : sunFrames;
        float outAspect = toNight ? SunAspect : MoonAspect;
        float inAspect = toNight ? MoonAspect : SunAspect;

        Vector2 reach = new Vector2(stage.width * 0.40f, stage.height * 0.20f);
        Vector2 outEnd = center + new Vector2(-reach.x, reach.y);
        Vector2 outControl = center + new Vector2(-reach.x * 0.8f, 0f);
        Vector2 inStart = center + new Vector2(reach.x, reach.y);
        Vector2 inControl = center + new Vector2(reach.x * 0.8f, 0f);

        float moveTime = SkyDuration - SkyHoldStart - SkyHoldEnd;
        float elapsed = 0f;

        while (elapsed < SkyDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float p = Mathf.Clamp01((elapsed - SkyHoldStart) / moveTime);
            float eased = Mathf.SmoothStep(0f, 1f, p);

            // El que sale: del centro hacia abajo a la izquierda, ojos de 4 a 1
            int outFrame = elapsed < SkyHoldStart ? SkyFrames : (p < 0.2f ? 2 : 1); // abierto, y al irse solo los cierra (2 y 1)
            PlaceSkyBody(skyBodyOut, outFrames[outFrame], outAspect, height,
                Bezier(center, outControl, outEnd, eased),
                Mathf.Lerp(1f, 0.7f, eased), Mathf.Lerp(0f, -18f, eased),
                1f - Mathf.SmoothStep(0f, 1f, (p - 0.5f) / 0.5f));

            // El que llega: de abajo a la derecha al centro, ojos de 1 a 4
            int inFrame = p < 0.6f ? 1 : Mathf.Clamp(2 + Mathf.FloorToInt((p - 0.6f) / 0.4f * 3f), 2, SkyFrames); // cerrados el 60 %, los ojos se abren en el último 40 %
            PlaceSkyBody(skyBodyIn, inFrames[inFrame], inAspect, height,
                Bezier(inStart, inControl, center, eased),
                Mathf.Lerp(0.7f, 1f, eased), Mathf.Lerp(18f, 0f, eased),
                Mathf.SmoothStep(0f, 1f, p / 0.4f));

            yield return null;
        }

        PlaceSkyBody(skyBodyOut, outFrames[1], outAspect, height, outEnd, 0.7f, -18f, 0f);
        PlaceSkyBody(skyBodyIn, inFrames[SkyFrames], inAspect, height, center, 1f, 0f, 1f);
        skyRunning = false;
    }

    private static Vector2 Bezier(Vector2 a, Vector2 control, Vector2 b, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * control + t * t * b;
    }

    private static void PlaceSkyBody(VisualElement body, Texture2D frame, float aspect, float height,
        Vector2 center, float scale, float degrees, float opacity)
    {
        float width = height * aspect;
        body.style.backgroundImage = new StyleBackground(frame);
        body.style.width = width;
        body.style.height = height;
        body.style.left = center.x - width * 0.5f;
        body.style.top = center.y - height * 0.5f;
        body.style.scale = new Scale(new Vector3(scale, scale, 1f));
        body.style.rotate = new Rotate(new Angle(degrees, AngleUnit.Degree));
        body.style.opacity = opacity;
    }

    // Resalta en naranja lo importante de la historia
    private static string Hl(string text) => $"<color=#F2A33A>{text}</color>";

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
        winLabel.style.fontSize = 64;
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
                $"Había una vez, en las profundidades del {Hl("bosque encantado")}, una bruja muy {Hl("despistada")}. Ahora sus dificultades para dormir eran lo que más le preocupaba.",
                $"Once upon a time, in the depths of the {Hl("enchanted forest")}, there lived a very {Hl("absent-minded")} witch. Now her trouble sleeping was what worried her most."),
            GameText.Pick(
                $"\"Anoche tomé mi ultima {Hl("poción de sueño pesado")}.\" Exclamaba ella frustada, ya que su receta especial era lo único que a dormir la ayudaba.",
                $"\"Last night I drank my last {Hl("Deep Sleep Potion")}.\" she cried, frustrated, since her special recipe was the only thing that helped her sleep."),
            GameText.Pick(
                $"\"Ya envié a {Hl("Faelim")} a encargar el ingrediente que faltaba, pero llegará en {Hl(days + " días")}. Debería ponerme a preparar pedidos para ganar oro\", pensó cansada mientras se acostaba.",
                $"\"I already sent {Hl("Faelim")} to order the missing ingredient, but it will arrive in {Hl(days + " days")}. I should start preparing orders to earn gold,\" she thought wearily as she lay down."),
            GameText.Pick(
                $"\"Si no tengo {Hl(cost + " monedas")} a tiempo, no voy a poder abrir el {Hl("sello mágico")}.\"\n\nEl ingrediente que faltaba era el {Hl("ojo de Leprechaun")}. Qué trágico.",
                $"\"If I don't have {Hl(cost + " coins")} in time, I won't be able to break the {Hl("magic seal")}.\"\n\nThe missing ingredient was the {Hl("Leprechaun's eye")}. How tragic."),
            GameText.Pick(
                $"Mientras la mente se le anudaba, ella pensaba: \"No puedo estar más de {Hl(days + " días")} sin dormir.\" Solo pensar en ello la aterrorizaba.",
                $"As her mind tangled itself in knots, she thought: \"I can't go more than {Hl(days + " days")} without sleep.\" Just thinking about it terrified her.")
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

            yield return new WaitForSecondsRealtime(0.8f);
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

    private IEnumerator Fade(float from, float to, float duration = -1f)
    {
        if (duration < 0f) duration = fadeDuration;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);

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
        winLabel.style.fontSize = 64;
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
        yield return ShowCredits();

        Time.timeScale = 1f;
        LoadingScreen.Load("MainMenu");
    }

    // Créditos al cerrar un final: una sola pantalla sobre negro, con la música del final todavía sonando
    private IEnumerator ShowCredits()
    {
        VisualElement view = new VisualElement();
        view.style.position = Position.Absolute;
        view.style.left = 0;
        view.style.right = 0;
        view.style.top = 0;
        view.style.bottom = 0;
        view.style.opacity = 0f;
        view.pickingMode = PickingMode.Ignore;
        view.Add(GameCredits.BuildBackground());

        VisualElement content = new VisualElement();
        content.style.position = Position.Absolute;
        content.style.left = 0;
        content.style.right = 0;
        content.style.top = 0;
        content.style.bottom = 0;
        content.style.paddingTop = 30;
        content.style.paddingBottom = 90;
        content.pickingMode = PickingMode.Ignore;
        content.Add(GameCredits.Build(new StyleFontDefinition(winLabel.resolvedStyle.unityFontDefinition)));
        view.Add(content);
        winScreen.Add(view);

        Label hint = new Label(GameText.Pick("Clic o cualquier tecla para volver al menú", "Click or press any key to go back to the menu"));
        hint.style.position = Position.Absolute;
        hint.style.bottom = 30;
        hint.style.left = 0;
        hint.style.right = 0;
        hint.style.unityTextAlign = TextAnchor.MiddleCenter;
        hint.style.fontSize = 26;
        hint.style.unityFontDefinition = winLabel.resolvedStyle.unityFontDefinition;
        hint.style.color = new Color(1f, 1f, 1f, 0.55f);
        hint.style.opacity = 0f;
        hint.pickingMode = PickingMode.Ignore;
        winScreen.Add(hint);

        yield return FadeElement(view, 0f, 1f);
        yield return new WaitForSecondsRealtime(1.5f);
        hint.style.opacity = 1f;

        while (!AnyInputPressed())
            yield return null;

        hint.RemoveFromHierarchy();
        yield return FadeElement(view, 1f, 0f);
        view.RemoveFromHierarchy();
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
        winLabel.style.fontSize = 64;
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
        yield return ShowCredits();

        if (beforeExit != null) yield return beforeExit;

        Time.timeScale = 1f;
        LoadingScreen.Load("MainMenu");
    }
}