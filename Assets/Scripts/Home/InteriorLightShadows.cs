using UnityEngine;

// Cada sombra en tiempo real vuelve a dibujar todo lo que cae en el alcance de la luz en cada cuadro,
// así que solo se dejan las que se pueden ver desde donde está el jugador:
// - las luces del interior proyectan sombra solo con el jugador adentro y en el piso que alcanzan
// - las luces de afuera, solo con el jugador afuera
public class InteriorLightShadows : MonoBehaviour
{
    [SerializeField] private Light[] lights;
    [SerializeField] private Light[] outdoorLights;
    [SerializeField] private float checkInterval = 0.25f;

    private LightShadows[] original;
    private LightShadows[] outdoorOriginal;
    private float nextCheck;

    private void Awake()
    {
        original = Capture(lights);
        outdoorOriginal = Capture(outdoorLights);
    }

    private void OnEnable()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (progress == null) return;

        progress.OnWentOutside += Refresh;
        progress.OnWentInside += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (progress == null) return;

        progress.OnWentOutside -= Refresh;
        progress.OnWentInside -= Refresh;
    }

    // Adentro, el piso en que está el jugador cambia al subir o bajar la escalera
    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + checkInterval;

        GameProgressManager progress = GameProgressManager.Instance;
        if (progress != null && !progress.IsOutside) Refresh();
    }

    private void Refresh()
    {
        bool outside = GameProgressManager.Instance.IsOutside;

        for (int i = 0; i < lights.Length; i++)
            lights[i].shadows = !outside && ReachesViewer(lights[i]) ? original[i] : LightShadows.None;

        for (int i = 0; i < outdoorLights.Length; i++)
            outdoorLights[i].shadows = outside ? outdoorOriginal[i] : LightShadows.None;
    }

    // Una luz solo ilumina lo que está dentro de su alcance, y los pisos están separados por el suelo
    private static bool ReachesViewer(Light light)
    {
        Camera cam = Camera.main;
        if (cam == null) return true;

        return Mathf.Abs(cam.transform.position.y - light.transform.position.y) <= light.range;
    }

    private static LightShadows[] Capture(Light[] source)
    {
        LightShadows[] result = new LightShadows[source.Length];
        for (int i = 0; i < source.Length; i++) result[i] = source[i].shadows;
        return result;
    }
}
