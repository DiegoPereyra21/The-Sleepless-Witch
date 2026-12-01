using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.UIElements;

// Panel de opciones del menú principal y del de pausa: controles, imagen, textos y los valores
// junto a cada barra. El volumen lo maneja AudioSettingsUI y el idioma LanguageSettingsUI,
// sobre el mismo documento. Volver lo conecta cada menú.
public class OptionsView
{
    private static readonly string[] AudioRows = { "General", "Music", "Ambient", "SFX", "Menu" };

    private readonly VisualElement panel;
    private readonly AudioSettingsUI audio;
    private readonly SliderInt sensitivity;
    private readonly SliderInt fieldOfView;
    private readonly SliderInt brightness;
    private readonly SliderInt vignette;

    public OptionsView(VisualElement root, AudioSettingsUI audio)
    {
        this.audio = audio;
        panel = root.Q<VisualElement>("OptionsPanel");

        sensitivity = panel.Q<SliderInt>("SensitivitySlider");
        fieldOfView = panel.Q<SliderInt>("FovSlider");
        brightness = panel.Q<SliderInt>("BrightnessSlider");
        vignette = panel.Q<SliderInt>("VignetteSlider");

        // Las barras trabajan en enteros: sensibilidad, brillo y viñeta en porcentaje, FOV en grados
        sensitivity.RegisterValueChangedCallback(evt =>
        {
            GameSettings.Sensitivity = evt.newValue / 100f;
            ShowValue("Sensitivity", $"{evt.newValue}%");
        });
        fieldOfView.RegisterValueChangedCallback(evt =>
        {
            GameSettings.FieldOfView = evt.newValue;
            ShowValue("Fov", $"{evt.newValue}°");
        });
        brightness.RegisterValueChangedCallback(evt =>
        {
            GameSettings.Brightness = evt.newValue / 100f;
            ShowValue("Brightness", Signed(evt.newValue));
        });
        vignette.RegisterValueChangedCallback(evt =>
        {
            GameSettings.VignetteIntensity = evt.newValue / 100f;
            ShowValue("Vignette", $"{evt.newValue}%");
        });
        panel.Q<Button>("VignettePreviousButton").clicked += () => CycleVignette(-1);
        panel.Q<Button>("VignetteNextButton").clicked += () => CycleVignette(1);

        foreach (string row in AudioRows)
        {
            string name = row;
            panel.Q<Slider>($"{name}Slider").RegisterValueChangedCallback(
                evt => ShowValue(name, $"{Mathf.RoundToInt(evt.newValue)}"));
        }

        panel.Q<Button>("OptionsResetButton").clicked += ResetToDefaults;
    }

    public void Open()
    {
        Refresh();
        ApplyTexts();
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        panel.style.display = DisplayStyle.Flex;
    }

    public void Close()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        panel.style.display = DisplayStyle.None;
        // En la web las preferencias solo quedan si se guardan a mano
        PlayerPrefs.Save();
    }

    // Pone cada control con lo que está guardado
    private void Refresh()
    {
        int sensitivityValue = Mathf.RoundToInt(GameSettings.Sensitivity * 100f);
        int fovValue = Mathf.RoundToInt(GameSettings.FieldOfView);
        int brightnessValue = Mathf.RoundToInt(GameSettings.Brightness * 100f);

        sensitivity.SetValueWithoutNotify(sensitivityValue);
        fieldOfView.SetValueWithoutNotify(fovValue);
        brightness.SetValueWithoutNotify(brightnessValue);
        int vignetteValue = Mathf.RoundToInt(GameSettings.VignetteIntensity * 100f);
        vignette.SetValueWithoutNotify(vignetteValue);

        ShowValue("Sensitivity", $"{sensitivityValue}%");
        ShowValue("Fov", $"{fovValue}°");
        ShowValue("Brightness", Signed(brightnessValue));
        ShowValue("Vignette", $"{vignetteValue}%");
        ShowVignetteStyle();

        foreach (string row in AudioRows)
            ShowValue(row, $"{Mathf.RoundToInt(panel.Q<Slider>($"{row}Slider").value)}");

        bool spanish = GameText.Pick("es", "en") == "es";
        panel.Q<Toggle>("SpanishToggle").SetValueWithoutNotify(spanish);
        panel.Q<Toggle>("EnglishToggle").SetValueWithoutNotify(!spanish);
    }

    private void ApplyTexts()
    {
        Text("OptionsTitle", "Opciones", "Options");
        Text("ControlsHeader", "Controles", "Controls");
        Text("SensitivityName", "Sensibilidad", "Sensitivity");
        Text("ImageHeader", "Imagen", "Display");
        Text("FovName", "Campo de visión", "Field of view");
        Text("BrightnessName", "Brillo", "Brightness");
        Text("VignetteStyleName", "Viñeta", "Vignette");
        Text("VignetteName", "Intensidad", "Strength");
        ShowVignetteStyle();
        Text("LanguageHeader", "Idioma", "Language");
        Text("AudioHeader", "Audio", "Audio");
        Text("GeneralName", "General", "Master");
        Text("MusicName", "Música", "Music");
        Text("AmbientName", "Ambiente", "Ambience");
        Text("SFXName", "Efectos", "Effects");
        Text("MenuName", "Menús", "Menus");
        Text("OptionsResetButton", "Restablecer", "Reset");
        Text("OptionsBackButton", "Volver", "Back");
    }

    private void OnLocaleChanged(Locale locale) => ApplyTexts();

    // Pasa al estilo anterior o al siguiente, dando la vuelta en las puntas
    private void CycleVignette(int step)
    {
        int count = VignetteStyle.All.Length;
        GameSettings.VignetteStyle = (GameSettings.VignetteStyle + step + count) % count;
        ShowVignetteStyle();
    }

    private void ShowVignetteStyle()
    {
        int style = GameSettings.VignetteStyle;
        Text("VignetteStyleLabel", VignetteStyle.All[style].Spanish, VignetteStyle.All[style].English);
        // Sin viñeta no hay intensidad que ajustar
        vignette.SetEnabled(style > 0);
    }

    private void ResetToDefaults()
    {
        audio.ResetToDefaults();
        GameSettings.ResetToDefaults();
        Refresh();
    }

    private void Text(string element, string spanish, string english) =>
        panel.Q<TextElement>(element).text = GameText.Pick(spanish, english);

    private void ShowValue(string row, string value) => panel.Q<Label>($"{row}Value").text = value;

    private static string Signed(int value) => value > 0 ? $"+{value}" : value.ToString();
}
