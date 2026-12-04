using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Lleva el aspecto de la escena del amanecer al día: cielo, sol, luz ambiente, niebla y un poco de color.
// La noche es la que trae cada escena (cielo, ambiente y niebla guardados); el día se mezcla encima.
// Adentro de la casa el día entra más tenue: el sol casi no pasa y el ambiente sube poco
public class DayNightLighting : MonoBehaviour
{
    [Header("Cielo")]
    [Tooltip("Material que mezcla el cielo de día con el de noche. Se usa una copia: el original no se toca")]
    [SerializeField] private Material skyboxBlend;
    [SerializeField] private float nightSkyRotationSpeed = 5f;
    [SerializeField] private float daySkyRotationSpeed = 1.2f;
    [SerializeField, Range(0.5f, 2f)] private float daySkyExposure = 1.1f;

    [Header("Sol")]
    [SerializeField] private Color sunLowColor = new Color(1f, 0.66f, 0.38f);
    [SerializeField] private Color sunHighColor = new Color(1f, 0.95f, 0.84f);
    [SerializeField, Min(0f)] private float sunIntensity = 1.9f;
    [Tooltip("Cuánto del sol llega adentro de la casa")]
    [SerializeField, Range(0f, 1f)] private float sunIndoors = 0.12f;
    [SerializeField, Range(0f, 1f)] private float sunShadowStrength = 0.75f;
    [Tooltip("Altura del sol al romper el día y al final del día, en grados")]
    [SerializeField] private float dawnElevation = 14f;
    [SerializeField] private float noonElevation = 52f;
    [Tooltip("Dirección horizontal del sol al amanecer y al final del día")]
    [SerializeField] private float dawnAzimuth = 100f;
    [SerializeField] private float noonAzimuth = 175f;

    [Header("Ambiente")]
    [Tooltip("Intensidad de la luz ambiente de día, afuera y adentro")]
    [SerializeField, Min(0f)] private float dayAmbientOutdoor = 1.35f;
    [SerializeField, Min(0f)] private float dayAmbientIndoor = 0.7f;
    [SerializeField, Min(0f)] private float dayReflection = 1f;

    [Header("Niebla")]
    [Tooltip("Color de la bruma de día: clara, para que el horizonte se vea abierto")]
    [SerializeField] private Color dayFogColor = new Color(0.66f, 0.8f, 0.82f);
    [Tooltip("Color que asoma al amanecer entre la noche y el día")]
    [SerializeField] private Color dawnFogColor = new Color(0.95f, 0.72f, 0.6f);
    [SerializeField, Range(0.1f, 1f)] private float dayFogDensityScale = 0.55f;

    [Header("Color")]
    [SerializeField] private float dayPostExposure = 0.3f;
    [SerializeField, Range(-100f, 100f)] private float daySaturation = 16f;
    [SerializeField, Range(-100f, 100f)] private float dayContrast = 8f;
    [SerializeField] private Color dayColorFilter = new Color(1f, 0.97f, 0.9f);

    // Para ZoneFog: el color y el espesor de la niebla base según el momento del día
    public static bool Active { get; private set; }
    public static Color FogColor { get; private set; }
    public static float FogDensityScale { get; private set; } = 1f;
    // Lo marca ZoneFog cuando es quien aplica la niebla; si no, la aplica este script
    public static bool FogDrivenElsewhere { get; set; }

    private static readonly int CubemapTransitionId = Shader.PropertyToID("_CubemapTransition");
    private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    private static readonly int RotationId = Shader.PropertyToID("_Rotation");
    private static readonly int RotationSpeedId = Shader.PropertyToID("_RotationSpeed");

    private Material sky;
    private Light sun;
    private bool createdSun;
    private Volume grade;
    private VolumeProfile gradeProfile;
    private ColorAdjustments adjustments;

    private AmbientMode nightAmbientMode;
    private float nightAmbientIntensity;
    private float nightReflection;
    private Color nightFogColor;
    private float baseExposure = 1f;

    private float skyAngle;
    private float outdoor;
    private float lastProbeDaylight = -1f;
    private float nextProbeTime;

    private void Awake()
    {
        nightAmbientMode = RenderSettings.ambientMode;
        nightAmbientIntensity = RenderSettings.ambientIntensity;
        nightReflection = RenderSettings.reflectionIntensity;
        nightFogColor = RenderSettings.fogColor;

        SetUpSky();
        SetUpSun();
        SetUpGrade();

        outdoor = IsOutside() ? 1f : 0f;
        Active = true;
        FogColor = nightFogColor;
        FogDensityScale = 1f;
    }

    private void OnDestroy()
    {
        Active = false;
        FogDrivenElsewhere = false;
        FogDensityScale = 1f;

        if (sky != null) Destroy(sky);
        if (gradeProfile != null) Destroy(gradeProfile);
        if (createdSun && sun != null) Destroy(sun.gameObject);
    }

    private void SetUpSky()
    {
        Material source = skyboxBlend != null ? skyboxBlend : RenderSettings.skybox;
        if (source == null || !source.HasProperty(CubemapTransitionId)) return;

        sky = new Material(source) { name = source.name + " (runtime)", hideFlags = HideFlags.DontSave };
        if (sky.HasProperty(ExposureId)) baseExposure = sky.GetFloat(ExposureId);
        // La rotación la lleva este script para que cambiar de velocidad no dé saltos
        sky.SetFloat(RotationSpeedId, 0f);
        RenderSettings.skybox = sky;
    }

    private void SetUpSun()
    {
        sun = RenderSettings.sun;

        if (sun == null)
        {
            foreach (Light candidate in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (candidate.type != LightType.Directional) continue;
                sun = candidate;
                break;
            }
        }

        if (sun == null)
        {
            GameObject holder = new GameObject("Sol");
            holder.transform.SetParent(transform, false);
            sun = holder.AddComponent<Light>();
            sun.type = LightType.Directional;
            createdSun = true;
        }

        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = sunShadowStrength;
        RenderSettings.sun = sun;
    }

    private void SetUpGrade()
    {
        gradeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
        adjustments = gradeProfile.Add<ColorAdjustments>();
        adjustments.postExposure.Override(dayPostExposure);
        adjustments.saturation.Override(daySaturation);
        adjustments.contrast.Override(dayContrast);
        adjustments.colorFilter.Override(dayColorFilter);

        GameObject holder = new GameObject("Color del día");
        holder.transform.SetParent(transform, false);
        grade = holder.AddComponent<Volume>();
        grade.isGlobal = true;
        grade.priority = 10f;
        grade.weight = 0f;
        grade.sharedProfile = gradeProfile;
    }

    private static bool IsOutside() => GameProgressManager.Instance != null && GameProgressManager.Instance.IsOutside;

    private void Update()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (progress == null) return;

        // 0 de noche, 1 de día; el amanecer es la subida entre los dos
        float daylight = Mathf.SmoothStep(0f, 1f, progress.NightProgress);
        float dawn = Mathf.Sin(daylight * Mathf.PI);
        // Qué tan avanzado va el día una vez que ya amaneció
        float dayClock = progress.IsNightActive ? 0f : Mathf.SmoothStep(0f, 1f, progress.DayProgress);

        outdoor = Mathf.MoveTowards(outdoor, progress.IsOutside ? 1f : 0f, Time.deltaTime * 1.5f);

        UpdateSky(daylight);
        UpdateSun(daylight, dayClock);
        UpdateAmbient(daylight);
        UpdateFog(daylight, dawn);
        UpdateGrade(daylight);
    }

    private void UpdateSky(float daylight)
    {
        if (sky == null) return;

        sky.SetFloat(CubemapTransitionId, 1f - daylight);
        sky.SetFloat(ExposureId, Mathf.Lerp(baseExposure, baseExposure * daySkyExposure, daylight));

        skyAngle += Mathf.Lerp(nightSkyRotationSpeed, daySkyRotationSpeed, daylight) * Time.deltaTime;
        skyAngle = Mathf.Repeat(skyAngle, 360f);
        sky.SetFloat(RotationId, skyAngle);
    }

    private void UpdateSun(float daylight, float dayClock)
    {
        if (sun == null) return;

        // Sale por debajo del horizonte al amanecer, sube hasta el mediodía y ahí espera a que se duerma
        float elevation = Mathf.Lerp(-10f, dawnElevation, daylight);
        elevation = Mathf.Lerp(elevation, noonElevation, dayClock);
        float azimuth = Mathf.Lerp(dawnAzimuth, noonAzimuth, dayClock);
        sun.transform.rotation = Quaternion.Euler(elevation, azimuth, 0f);

        float height = Mathf.InverseLerp(dawnElevation * 0.5f, noonElevation, elevation);
        sun.color = Color.Lerp(sunLowColor, sunHighColor, height);

        float exposure = Mathf.Lerp(sunIndoors, 1f, outdoor);
        sun.intensity = sunIntensity * daylight * exposure;
        sun.enabled = sun.intensity > 0.01f;
    }

    private void UpdateAmbient(float daylight)
    {
        float dayAmbient = Mathf.Lerp(dayAmbientIndoor, dayAmbientOutdoor, outdoor);
        RenderSettings.ambientIntensity = Mathf.Lerp(nightAmbientIntensity, dayAmbient, daylight);
        RenderSettings.reflectionIntensity = Mathf.Lerp(nightReflection, dayReflection, daylight);

        // La luz ambiente sale del cielo: hay que pedirle que se vuelva a leer mientras cambia
        if (nightAmbientMode != AmbientMode.Skybox) return;
        if (Time.unscaledTime < nextProbeTime) return;
        if (Mathf.Abs(daylight - lastProbeDaylight) < 0.01f) return;

        lastProbeDaylight = daylight;
        nextProbeTime = Time.unscaledTime + 0.25f;
        DynamicGI.UpdateEnvironment();
    }

    private void UpdateFog(float daylight, float dawn)
    {
        Color color = Color.Lerp(nightFogColor, dayFogColor, daylight);
        color = Color.Lerp(color, dawnFogColor, dawn * 0.35f);

        FogColor = color;
        FogDensityScale = Mathf.Lerp(1f, dayFogDensityScale, daylight);

        if (!FogDrivenElsewhere) RenderSettings.fogColor = color;
    }

    private void UpdateGrade(float daylight)
    {
        // Adentro el color del día no se aplica entero: la casa sigue siendo acogedora
        grade.weight = daylight * Mathf.Lerp(0.5f, 1f, outdoor);
    }
}
