using System;
using UnityEngine;
using UnityEngine.SceneManagement;


public class GameProgressManager : MonoBehaviour
{
    private const string SaveKey = "GameProgress_Data";
    private const string DayKey = "GameProgress_Day";

    public static GameProgressManager Instance { get; private set; }

    [SerializeField] private float nightDuration = 300f;
    [Tooltip("Segundos que tarda el reloj en avanzar durante el día. El día no termina solo: hay que dormir")]
    [SerializeField] private float dayDuration = 300f;

    //para que sea mas entendible la noche y el dia con el nuevo skybox
    [SerializeField] private float dawnFraction = 0.25f;

    public event Action OnNightStarted;
    public event Action OnDayStarted;
    // Solo cuando la noche termina de verdad (no al retomar una partida ya de día)
    public event Action OnDawnBroke;

    [Header("Audio")]
    [SerializeField] private AK.Wwise.Event timeOfDayMusic;


    // Duración de la partida: al dormir el último día sin la poción de sueño profundo se pierde
    public const int TotalDays = 5;

    public int CurrentDay { get; private set; } = 1;
    public int Money { get; private set; }
    public float NightTimeRemaining { get; private set; }
    public bool IsNightActive { get; private set; }
    public float DayTimeRemaining { get; private set; }
    public bool IsInsane { get; private set; } = true; // para el indicador de sanidad en las transiciones
    public int InventoryCount { get; private set; } = 0; // para tener un conteo de items que se quedan en la casa
    //public static bool HasSaveData => PlayerPrefs.HasKey(SaveKey);
    public static bool HasSaveData => PlayerPrefs.HasKey(DayKey);

    public event Action OnWentOutside;
    public event Action OnWentInside;

    // Las escenas sin partida en curso no hacen pasar el tiempo
    private bool inGameScene;
    // La música de la partida empieza recién al salir de la casa, una vez por escena
    private bool musicStarted;


    public bool SleepIngredientObtained { get; private set; }

    // Pagado a Faelim pero todavía en el buzón: hay que ir a recogerlo
    public bool SleepIngredientPending { get; private set; }

    public bool TrySpendMoney(int amount)
    {
        if (Money < amount) return false;
        Money -= amount;
        return true;
    }

    public void MarkSleepIngredientObtained()
    {
        SleepIngredientObtained = true;
        SleepIngredientPending = true;
    }

    public void MarkSleepIngredientCollected()
    {
        SleepIngredientPending = false;
    }

    public bool IsOutside { get; private set; }

    public void MarkOutside()
    {
        IsOutside = true;

        StartMusic();

        OnWentOutside?.Invoke();
    }
    public void MarkInside()
    {
        IsOutside = false;

        OnWentInside?.Invoke();
    }
    //arregla lo de que no haga el fade si empiezo de 0
    private bool pendingWelcomeFade;

    public void RequestWelcomeFade()
    {
        pendingWelcomeFade = true;
    }

    // Solo una partida nueva abre con la pantalla negra que cuenta la historia
    private bool pendingStoryIntro;

    public bool ConsumeStoryIntro()
    {
        if (!pendingStoryIntro) return false;
        pendingStoryIntro = false;
        return true;
    }

    public bool ConsumeWelcomeFade()
    {
        if (!pendingWelcomeFade) return false;
        pendingWelcomeFade = false;
        return true;
    }
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        TutorialModeFlag.IsActive = false;
        Load();
        OnDayStarted += SetDayMusic;
        OnNightStarted += SetNightMusic;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        inGameScene = !IsMenuScene(scene.name);
        musicStarted = false;

        if (!inGameScene)
        {
            AkUnitySoundEngine.StopAll(gameObject);
            return;
        }

        AkUnitySoundEngine.SetSwitch("TimeOfDay", IsNightActive ? "Night" : "Day", gameObject);
    }

    // Apaga la música de la casa con un fundido, para que otra cosa (un final) ocupe su lugar
    public void FadeOutMusic(float seconds)
    {
        timeOfDayMusic.Stop(gameObject, Mathf.RoundToInt(seconds * 1000f));
    }

    private void StartMusic()
    {
        if (musicStarted || !inGameScene) return;

        musicStarted = true;
        AkUnitySoundEngine.SetSwitch("TimeOfDay", IsNightActive ? "Night" : "Day", gameObject);
        timeOfDayMusic.Post(gameObject);
    }

    private void Start()
    {
        inGameScene = !IsMenuScene(SceneManager.GetActiveScene().name);

        Resume();
    }

    // La noche pasa sola, se esté adentro o afuera. En el tutorial el amanecer lo marca el propio tutorial
    private void Update()
    {
        if (!inGameScene || TutorialModeFlag.IsActive) return;

        if (IsNightActive)
        {
            NightTimeRemaining -= Time.deltaTime;
            if (NightTimeRemaining <= 0f) BreakDawn();
        }
        else
        {
            DayTimeRemaining = Mathf.Max(0f, DayTimeRemaining - Time.deltaTime);
        }
    }

    // Arranca desde el momento del día que está cargado
    public void Resume()
    {
        IsOutside = false;

        if (IsNightActive) OnNightStarted?.Invoke();
        else OnDayStarted?.Invoke();
    }

    // De noche a día. Para volver a la noche hay que dormir
    public void BreakDawn()
    {
        if (!IsNightActive) return;

        IsNightActive = false;
        NightTimeRemaining = 0f;
        DayTimeRemaining = dayDuration;
        Save();

        OnDayStarted?.Invoke();
        OnDawnBroke?.Invoke();
    }


    public float LinearNightProgress
    {
        get
        {
            if (!IsNightActive) return 1f;
            return 1f - Mathf.Clamp01(NightTimeRemaining / nightDuration);
        }
    }

    public float DayProgress
    {
        get
        {
            if (IsNightActive) return 0f;
            return 1f - Mathf.Clamp01(DayTimeRemaining / dayDuration);
        }
    }

    public void StartNight()
    {
        NightTimeRemaining = nightDuration;
        IsNightActive = true;
        IsOutside = false;
        OnNightStarted?.Invoke();
    }
    
    public float NightProgress
    {
        get
        {
            if (!IsNightActive) return 1f;

            float rawProgress = 1f - Mathf.Clamp01(NightTimeRemaining / nightDuration);
            return Mathf.Clamp01((rawProgress - (1f - dawnFraction)) / dawnFraction);
        }
    }
    public void ResetForNewGame()
    {
        CurrentDay = 1;
        Money = 0;
        SleepIngredientObtained = false;
        SleepIngredientPending = false;
        pendingStoryIntro = !TutorialModeFlag.IsActive;
        RequestWelcomeFade();
        StartNight();
        Save();
    }

    public void Sleep()
    {
        CurrentDay++;

        // Guarda antes de avisar: el tutorial termina al empezar la noche
        NightTimeRemaining = nightDuration;
        IsNightActive = true;
        Save();

        StartNight();
    }

    // Reloj: media vuelta de noche y un cuarto de día; ahí espera hasta que se duerma
    public float FullCycleProgress => IsNightActive
        ? LinearNightProgress * 0.5f
        : 0.5f + DayProgress * 0.25f;

    public void AddMoney(int amount)
    {
        Money += amount;
    }

    public void Save()
    {
        if (TutorialModeFlag.IsActive) return;

        SaveData data = new SaveData
        {
            day = CurrentDay,
            money = Money,
            isDay = !IsNightActive,
            nightTimeRemaining = NightTimeRemaining,
            dayTimeRemaining = DayTimeRemaining,
            sleepIngredientObtained = SleepIngredientObtained,
            sleepIngredientPending = SleepIngredientPending
        };
        string json = JsonUtility.ToJson(data);

        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.SetInt(DayKey, CurrentDay);

        PlayerPrefs.Save();

        Debug.Log($"[GameProgressManager] Guardado: {json}");
    }

    public void Load()
    {
        pendingStoryIntro = false;

        if (!PlayerPrefs.HasKey(SaveKey))
        {
            CurrentDay = 1;
            Money = 0;
            IsNightActive = true;
            NightTimeRemaining = nightDuration;
            DayTimeRemaining = 0f;
            Debug.Log("[GameProgressManager] No hay datos guardados, arranca en día 1.");
            return;
        }

        string json = PlayerPrefs.GetString(SaveKey);
        SaveData data = JsonUtility.FromJson<SaveData>(json);

        CurrentDay = data.day;
        Money = data.money;
        IsNightActive = !data.isDay;
        // Las partidas viejas no guardaban el tiempo: arrancan con la noche entera
        NightTimeRemaining = data.isDay ? 0f : data.nightTimeRemaining > 0f ? data.nightTimeRemaining : nightDuration;
        DayTimeRemaining = data.dayTimeRemaining;
        SleepIngredientObtained = data.sleepIngredientObtained;
        SleepIngredientPending = data.sleepIngredientObtained && data.sleepIngredientPending;

        // Las partidas viejas pagaban el ojo y lo recibían al día siguiente: se devuelve lo pagado
        if (data.sleepIngredientPurchased && !data.sleepIngredientObtained)
            Money += SleepPotionBox.DefaultCost;

        Debug.Log($"[GameProgressManager] Cargado: {json}");
    }

    // funciones para cambiar musica con wwise
    private void SetDayMusic()
    {
        if (IsMenuScene(SceneManager.GetActiveScene().name)) return;
        AkUnitySoundEngine.SetSwitch("TimeOfDay", "Day", gameObject);
    }

    private void SetNightMusic()
    {
        if (IsMenuScene(SceneManager.GetActiveScene().name)) return;
        AkUnitySoundEngine.SetSwitch("TimeOfDay", "Night", gameObject);
    }

    // Escenas sin partida en curso: no llevan música del juego ni brújula
    private static bool IsMenuScene(string sceneName) => sceneName == "Boot" || sceneName == "MainMenu";



    [Serializable]
    private class SaveData
    {
        public int day;
        public int money;
        public bool isDay;
        public float nightTimeRemaining;
        public float dayTimeRemaining;
        public bool sleepIngredientPurchased; //solo se lee, de partidas viejas
        public bool sleepIngredientObtained;
        public bool sleepIngredientPending;
    }
    //fix no dejaba recolectar objetos 
    public void ResumeNight()
    {
        if (NightTimeRemaining > 0f)
            IsNightActive = true;
    }
}