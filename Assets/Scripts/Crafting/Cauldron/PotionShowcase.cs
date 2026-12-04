using System.Collections;
using UnityEngine;

// Presenta la poción recién hecha: sube del caldero hasta quedar frente a la cámara y vuela a la esquina
public class PotionShowcase : MonoBehaviour
{
    [SerializeField] private PotionRevealUI reveal;
    [SerializeField] private PotionTrayUI tray;

    [Header("Frente a la cámara")]
    [Tooltip("Centro de la poción en pantalla (0,0 abajo a la izquierda)")]
    [SerializeField] private Vector2 screenPoint = new Vector2(0.5f, 0.6f);
    [Tooltip("Alto de la poción respecto del alto de la pantalla")]
    [SerializeField, Range(0.1f, 0.9f)] private float screenHeight = 0.5f;
    [Tooltip("Qué fracción de la distancia al caldero queda entre la cámara y la poción")]
    [SerializeField, Range(0.2f, 1f)] private float closeness = 0.45f;

    [Header("Luz")]
    [SerializeField] private Color lightColor = new Color(1f, 0.9f, 0.82f);
    [SerializeField, Min(0f)] private float lightIntensity = 6f;

    [Header("Tiempos")]
    [SerializeField, Min(0.01f)] private float riseDuration = 0.9f;
    [SerializeField, Min(0f)] private float duration = 2.6f;
    [SerializeField, Min(0.01f)] private float flightDuration = 1f;

    [Header("Movimiento")]
    [SerializeField] private float swayAngle = 8f;
    [SerializeField] private float swaySpeed = 1.8f;
    [SerializeField] private float turnAngle = 30f;
    [Tooltip("Vaivén vertical respecto del alto de la poción")]
    [SerializeField] private float floatHeight = 0.025f;

    private Transform potionVisual;
    private Light glow;

    // Mientras dura la presentación, para que otros carteles se aparten
    public bool IsPlaying { get; private set; }

    public IEnumerator Play(PotionData potion)
    {
        IsPlaying = true;
        Camera view = Camera.main;

        if (potion.Model != null)
            potionVisual = CraftingModels.Create(potion.Model, potion.DisplayName, transform, 1f);

        tray.Hold(potion);
        reveal.Show(potion);

        // Medidas a la distancia en la que se luce
        float distance = Vector3.Dot(transform.position - view.transform.position, view.transform.forward) * closeness;
        float visibleHeight = 2f * distance * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float fullSize = visibleHeight * screenHeight;
        Vector3 showPoint = view.ViewportToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, distance));
        Vector3 startPoint = transform.position + view.transform.up * (fullSize * 0.5f);

        // Por delante y arriba, para que el vidrio no se pierda contra la mesa
        glow = CreateLight(fullSize * 3f);
        glow.transform.position = showPoint + (view.transform.up * 0.6f - view.transform.forward * 0.8f) * fullSize;

        float total = riseDuration + duration;
        Vector3 center = showPoint;

        for (float time = 0f; time < total; time += Time.deltaTime)
        {
            float rise = Mathf.SmoothStep(0f, 1f, time / riseDuration);
            Vector3 bob = view.transform.up * (Mathf.Sin(time * swaySpeed) * fullSize * floatHeight * rise);
            center = Vector3.Lerp(startPoint, showPoint, rise) + bob;

            Place(view, center, fullSize * Mathf.Lerp(0.2f, 1f, rise), time);
            glow.intensity = lightIntensity * rise;
            reveal.Animate(time);
            yield return null;
        }

        for (float time = 0f; time < flightDuration; time += Time.deltaTime)
        {
            float progress = Mathf.SmoothStep(0f, 1f, time / flightDuration);
            glow.intensity = lightIntensity * (1f - progress);

            if (tray.TryGetHeld(out Rect icon, out Rect card))
            {
                Vector2 corner = reveal.ToViewport(icon.center);
                Vector3 end = view.ViewportToWorldPoint(new Vector3(corner.x, corner.y, distance));
                float endSize = visibleHeight * reveal.ToViewportHeight(icon.height);

                // Se eleva un poco antes de bajar a la esquina
                Vector3 arc = view.transform.up * (Mathf.Sin(progress * Mathf.PI) * fullSize * 0.2f);
                Place(view, Vector3.Lerp(center, end, progress) + arc, Mathf.Lerp(fullSize, endSize, progress), total + time);
                reveal.Fly(progress, card.center);
            }

            yield return null;
        }

        Clear();
        IsPlaying = false;
    }

    // center y size en el mundo; el origen del modelo está en su base
    private void Place(Camera view, Vector3 center, float size, float time)
    {
        if (potionVisual == null) return;

        Quaternion upright = Quaternion.FromToRotation(Vector3.up, view.transform.up) * transform.rotation;
        Quaternion sway = Quaternion.AngleAxis(Mathf.Sin(time * swaySpeed * 0.8f) * swayAngle, view.transform.forward);
        Quaternion turn = Quaternion.AngleAxis(Mathf.Sin(time * swaySpeed * 0.5f) * turnAngle, view.transform.up);
        Quaternion rotation = sway * turn * upright;

        potionVisual.localScale = Vector3.one * (size / transform.lossyScale.y);
        potionVisual.SetPositionAndRotation(center - rotation * Vector3.up * (size * 0.5f), rotation);
    }

    private Light CreateLight(float range)
    {
        Light light = new GameObject("PotionLight").AddComponent<Light>();
        light.transform.SetParent(transform, false);
        light.type = LightType.Point;
        light.color = lightColor;
        light.range = range;
        light.intensity = 0f;
        return light;
    }

    private void OnDisable()
    {
        Clear();
        IsPlaying = false;
    }

    private void Clear()
    {
        if (potionVisual != null) Destroy(potionVisual.gameObject);
        potionVisual = null;

        if (glow != null) Destroy(glow.gameObject);
        glow = null;

        if (reveal != null) reveal.Hide();
        if (tray != null) tray.Release();
    }
}
