using System;
using UnityEngine;

// Preferencias del jugador sobre la cámara y la imagen. El audio y el idioma tienen sus propios scripts.
public static class GameSettings
{
    private const string SensitivityKey = "LookSensitivity";
    private const string FieldOfViewKey = "FieldOfView";
    private const string BrightnessKey = "Brightness";
    private const string VignetteStyleKey = "VignetteStyle";
    private const string VignetteIntensityKey = "VignetteIntensity";

    public const float DefaultSensitivity = 1f;     // multiplicador
    public const float DefaultFieldOfView = 70f;    // grados de la cámara en 3ra persona
    public const float DefaultBrightness = 0f;      // de -1 a 1
    public const int DefaultVignetteStyle = 1;      // posición en VignetteStyle.All (Suave)
    public const float DefaultVignetteIntensity = 1f; // 1 es el estilo completo
    public const float MaxVignetteIntensity = 1.5f; // pasado 1, además se cierra hacia el centro

    // FOV en 3ra persona con el que están armadas las cámaras del player
    private const float CameraFieldOfView = 60f;

    // Claves que no son parte de la partida y sobreviven a "Nueva partida"
    private static readonly string[] FloatKeys =
    {
        SensitivityKey, FieldOfViewKey, BrightnessKey, VignetteStyleKey, VignetteIntensityKey,
        "GeneralVolume", "MenuVolume", "MusicVolume", "SFXVolume", "AmbientVolume"
    };
    private const string LanguageKey = "Language";
    private const string TutorialCompletedKey = "TutorialCompleted";

    // Una vez terminado el tutorial no se vuelve a ofrecer, ni siquiera con una partida nueva
    public static bool TutorialCompleted
    {
        get => PlayerPrefs.GetInt(TutorialCompletedKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(TutorialCompletedKey, value ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public static event Action Changed;

    private static float? sensitivity;
    private static float? fieldOfView;
    private static float? brightness;
    private static float? vignetteStyle;
    private static float? vignetteIntensity;

    public static float Sensitivity
    {
        get => sensitivity ??= PlayerPrefs.GetFloat(SensitivityKey, DefaultSensitivity);
        set => Set(ref sensitivity, SensitivityKey, value);
    }

    public static float FieldOfView
    {
        get => fieldOfView ??= PlayerPrefs.GetFloat(FieldOfViewKey, DefaultFieldOfView);
        set => Set(ref fieldOfView, FieldOfViewKey, value);
    }

    // Lo que hay que sumarle al FOV de cada cámara del player
    public static float FieldOfViewOffset => FieldOfView - CameraFieldOfView;

    public static float Brightness
    {
        get => brightness ??= PlayerPrefs.GetFloat(BrightnessKey, DefaultBrightness);
        set => Set(ref brightness, BrightnessKey, value);
    }

    // Se guarda como número decimal para conservarlo igual que el resto de las opciones
    public static int VignetteStyle
    {
        get
        {
            vignetteStyle ??= PlayerPrefs.GetFloat(VignetteStyleKey, DefaultVignetteStyle);
            return Mathf.Clamp(Mathf.RoundToInt(vignetteStyle.Value), 0, global::VignetteStyle.All.Length - 1);
        }
        set => Set(ref vignetteStyle, VignetteStyleKey, value);
    }

    public static float VignetteIntensity
    {
        get => Mathf.Clamp(vignetteIntensity ??= PlayerPrefs.GetFloat(VignetteIntensityKey, DefaultVignetteIntensity),
            0f, MaxVignetteIntensity);
        set => Set(ref vignetteIntensity, VignetteIntensityKey, value);
    }

    public static void ResetToDefaults()
    {
        Sensitivity = DefaultSensitivity;
        FieldOfView = DefaultFieldOfView;
        Brightness = DefaultBrightness;
        VignetteStyle = DefaultVignetteStyle;
        VignetteIntensity = DefaultVignetteIntensity;
    }

    // Borra la partida sin perder las opciones
    public static void DeleteAllKeepingSettings()
    {
        var floats = new float?[FloatKeys.Length];
        for (int i = 0; i < FloatKeys.Length; i++)
            if (PlayerPrefs.HasKey(FloatKeys[i])) floats[i] = PlayerPrefs.GetFloat(FloatKeys[i]);

        string language = PlayerPrefs.GetString(LanguageKey, null);
        bool tutorialCompleted = TutorialCompleted;

        PlayerPrefs.DeleteAll();

        for (int i = 0; i < FloatKeys.Length; i++)
            if (floats[i].HasValue) PlayerPrefs.SetFloat(FloatKeys[i], floats[i].Value);

        if (!string.IsNullOrEmpty(language)) PlayerPrefs.SetString(LanguageKey, language);
        if (tutorialCompleted) PlayerPrefs.SetInt(TutorialCompletedKey, 1);

        PlayerPrefs.Save();
    }

    private static void Set(ref float? field, string key, float value)
    {
        field = value;
        PlayerPrefs.SetFloat(key, value);
        Changed?.Invoke();
    }
}
