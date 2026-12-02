using UnityEngine;

// Luz de ambiente de un lugar (el azul sobre las lagunas, el verde del pantano). De noche se enciende,
// de día queda casi apagada, respira muy despacio y se apaga del todo cuando el jugador está lejos
[RequireComponent(typeof(Light))]
public class ZoneGlow : MonoBehaviour
{
    [SerializeField] private Light glow;
    [Tooltip("Intensidad de noche, con la luz del todo encendida")]
    [SerializeField, Min(0f)] private float intensity = 40f;
    [Tooltip("Qué parte de la intensidad queda de día")]
    [SerializeField, Range(0f, 1f)] private float dayLevel = 0.08f;
    [Tooltip("Cuánto sube y baja la luz, en proporción")]
    [SerializeField, Range(0f, 0.5f)] private float breathing = 0.14f;
    [SerializeField, Min(0f)] private float breathingSpeed = 0.45f;
    [Tooltip("Desde esta distancia al jugador se apaga para no gastar luces")]
    [SerializeField, Min(0f)] private float cullDistance = 170f;
    [SerializeField, Min(0.1f)] private float fadeSpeed = 1.2f;

    private float level;
    private float seed;

    private void Reset() => glow = GetComponent<Light>();

    private void Awake()
    {
        if (glow == null) glow = GetComponent<Light>();
        seed = Random.value * 50f;
        glow.intensity = 0f;
        glow.enabled = false;
    }

    private void Update()
    {
        float target = Target();

        if (target <= 0f && level <= 0f) return;

        level = Mathf.MoveTowards(level, target, fadeSpeed * Time.deltaTime);
        float breath = 1f + (Mathf.PerlinNoise(Time.time * breathingSpeed, seed) - 0.5f) * 2f * breathing;
        glow.intensity = intensity * level * breath;
        glow.enabled = level > 0.01f;
    }

    private float Target()
    {
        Camera view = Camera.main;
        if (view == null) return 0f;
        if ((transform.position - view.transform.position).sqrMagnitude > cullDistance * cullDistance) return 0f;

        float night = GameProgressManager.Instance != null ? 1f - GameProgressManager.Instance.NightProgress : 1f;
        return Mathf.Lerp(dayLevel, 1f, night);
    }
}
