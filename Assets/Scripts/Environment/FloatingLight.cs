using UnityEngine;

// Luciérnaga: vuela sin rumbo fijo alrededor de su lugar y titila a su ritmo
public class FloatingLight : MonoBehaviour
{
    [Tooltip("Cuánto se aleja de su lugar en cada eje, en unidades locales")]
    [SerializeField] private Vector3 range = new Vector3(0.35f, 0.22f, 0.35f);
    [SerializeField] private float speed = 0.22f;
    [Tooltip("Cuánto se achica al apagarse (0 = no titila)")]
    [SerializeField, Range(0f, 1f)] private float flicker = 0.45f;
    [SerializeField] private float flickerSpeed = 1.6f;

    private Vector3 origin;
    private Vector3 size;
    private float seed;

    private void Awake()
    {
        origin = transform.localPosition;
        size = transform.localScale;
        seed = Random.value * 100f;
    }

    private void Update()
    {
        float t = Time.time * speed;
        Vector3 wander = new Vector3(Noise(seed, t), Noise(seed + 17f, t * 1.3f), Noise(seed + 41f, t));
        transform.localPosition = origin + Vector3.Scale(wander, range);

        float dim = Mathf.Sin(Time.time * flickerSpeed + seed) * 0.5f + 0.5f;
        transform.localScale = size * (1f - flicker * dim * dim);
    }

    // Ruido suave entre -1 y 1
    private static float Noise(float x, float y) => Mathf.Clamp((Mathf.PerlinNoise(x, y) - 0.5f) * 2.4f, -1f, 1f);
}
