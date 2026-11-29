using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// La poción que se empaqueta sola: llega el papel, se arma la caja, entra la poción,
// se tapa, se ata y el paquete vuela a la esquina
public class PackingShow : MonoBehaviour
{
    [SerializeField] private PackageModel packagePrefab;
    [Tooltip("Centro de la tapa de la mesa. La flecha azul apunta hacia quien mira")]
    [SerializeField] private Transform surface;
    [SerializeField] private PotionTrayUI tray;

    [Header("Medidas (unidades de mundo)")]
    [Tooltip("Ancho de la caja")]
    [SerializeField, Min(0.1f)] private float size = 1.1f;
    [Tooltip("Alto de la poción respecto del ancho de la caja")]
    [SerializeField, Range(0.2f, 1.5f)] private float potionScale = 0.75f;

    [Header("Cosas de la mesa que dan vueltas mientras se arma")]
    [Tooltip("Se levantan, giran alrededor de la caja y vuelven a su lugar")]
    [SerializeField] private Transform[] tableProps;
    [Tooltip("Radio de la vuelta respecto del ancho de la caja")]
    [SerializeField, Min(0.5f)] private float orbitRadius = 1.8f;

    [Header("Luz")]
    [Tooltip("Ilumina la mesa mientras se arma, para que se vea también de noche")]
    [SerializeField] private Color lightColor = new Color(1f, 0.86f, 0.68f);
    [SerializeField, Min(0f)] private float lightIntensity = 16f;

    [Header("Destellos")]
    [SerializeField] private Color sparkleColor = new Color(1f, 0.86f, 0.5f);
    [SerializeField, Min(0)] private int sparkleCount = 18;

    [Header("Tiempos")]
    [Tooltip("Multiplica la duración de todo el armado")]
    [SerializeField, Min(0.1f)] private float pace = 0.85f;
    [SerializeField, Min(0.1f)] private float flightDuration = 1f;

    private readonly List<Prop> props = new List<Prop>();
    private PackageModel package;
    private Light glow;
    private MagicSparks sparks;
    private float orbitFade; // 1 giran, 0 volvieron a la mesa

    // Dónde estaba cada cosa de la mesa, para devolverla
    private struct Prop
    {
        public Transform Item;
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Center;
    }

    private void Awake() => sparks = gameObject.AddComponent<MagicSparks>();

    // Aparta el lugar del paquete en la bandeja hasta que llegue volando
    public void Reserve(PotionData potion) => tray.Hold(potion, true);

    public IEnumerator Play(PotionData potion)
    {
        package = Instantiate(packagePrefab, surface.position, surface.rotation);
        package.transform.localScale = Vector3.one * size;
        Transform box = package.transform;

        if (package.LabelImage != null) FitLabel(package.LabelImage, potion.Image);

        // Todo empieza escondido; cada pieza aparece cuando le toca llegar
        Pose paper = Hide(package.Paper);
        Pose bottom = Hide(package.Bottom);
        Pose lid = Hide(package.Lid);
        Pose bow = Hide(package.Bow);
        Pose label = Hide(package.Label);
        Pose[] walls = HideAll(package.Walls);
        Pose[] straws = HideAll(package.Straws);
        Pose[] strings = HideAll(package.Strings);

        glow = CreateLight();
        StartCoroutine(Dim(0f, lightIntensity, 0.6f));

        orbitFade = 1f;
        Coroutine orbit = StartCoroutine(Orbit());

        // 1. Papel y cartón
        StartCoroutine(Arrive(package.Paper, paper, new Vector3(-2.2f, 1.2f, 0.4f), 0.7f, 1f));
        yield return Wait(0.35f);
        StartCoroutine(Arrive(package.Bottom, bottom, new Vector3(2.2f, 1.5f, -0.3f), 0.6f, 1f));
        yield return Wait(0.25f);

        for (int i = 0; i < walls.Length; i++)
        {
            // Llegan acostadas hacia afuera
            Pose flat = walls[i];
            Vector3 outward = new Vector3(flat.Position.x, 0f, flat.Position.z).normalized;
            flat.Rotation = Quaternion.FromToRotation(Vector3.up, outward) * flat.Rotation;
            Vector3 from = outward * 2f + Vector3.up * 1.4f;
            StartCoroutine(Arrive(package.Walls[i], flat, from, 0.55f, 1f));
            yield return Wait(0.1f);
        }

        yield return Wait(0.6f);

        // 2. Se levantan los lados
        for (int i = 0; i < walls.Length; i++)
        {
            StartCoroutine(Turn(package.Walls[i], walls[i].Rotation, 0.35f));
            yield return Wait(0.12f);
        }

        yield return Wait(0.3f);

        // 3. El relleno
        for (int i = 0; i < straws.Length; i++)
        {
            float angle = i * 137.5f * Mathf.Deg2Rad;
            Vector3 from = new Vector3(Mathf.Cos(angle) * 1.2f, 1.6f, Mathf.Sin(angle) * 1.2f);
            StartCoroutine(Arrive(package.Straws[i], straws[i], from, 0.5f, 2f));
            yield return Wait(0.04f);
        }

        yield return Wait(0.3f);

        // 4. La poción aparece, gira y se acomoda adentro
        yield return DropPotion(potion);

        // 5. La tapa
        yield return Arrive(package.Lid, lid, new Vector3(1.4f, 2.2f, -0.5f), 0.75f, 1f);
        sparks.Burst(box.position + box.up * (lid.Position.y * size), size, sparkleCount / 2, sparkleColor);
        yield return Squash(box, 0.25f);

        // 6. El hilo, el moño y la etiqueta
        for (int i = 0; i < strings.Length; i++)
            yield return Grow(package.Strings[i], strings[i].Scale, new Vector3(0f, 0f, 1f), 0.35f);

        yield return Grow(package.Bow, bow.Scale, Vector3.zero, 0.3f);
        yield return Arrive(package.Label, label, new Vector3(-1.8f, 1.6f, 0.8f), 0.5f, 1f);

        sparks.Burst(box.position + box.up * (size * 0.5f), size, sparkleCount, sparkleColor);

        // Las cosas de la mesa vuelven a su lugar
        for (float time = 0f; time < 0.9f * pace; time += Time.deltaTime)
        {
            orbitFade = 1f - time / (0.9f * pace);
            yield return null;
        }

        StopCoroutine(orbit);
        PutPropsBack();
        yield return Hop(box, 0.5f);
        yield return Wait(0.35f);
        StartCoroutine(Dim(lightIntensity, 0f, flightDuration));
        yield return FlyToTray(box);

        Clear();
    }

    private Light CreateLight()
    {
        Light light = new GameObject("PackingLight").AddComponent<Light>();
        light.transform.SetParent(transform, false);
        light.transform.position = surface.position + Vector3.up * (size * 2.4f) + surface.forward * size;
        light.type = LightType.Point;
        light.color = lightColor;
        light.range = size * 9f;
        light.intensity = 0f;
        return light;
    }

    private IEnumerator Dim(float from, float to, float seconds)
    {
        foreach (float progress in Steps(seconds))
        {
            if (glow == null) yield break;
            glow.intensity = Mathf.Lerp(from, to, progress);
            yield return null;
        }
    }

    // ---------- Movimientos ----------

    private struct Pose
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;
    }

    private static Pose Hide(Transform part)
    {
        Pose pose = new Pose { Position = part.localPosition, Rotation = part.localRotation, Scale = part.localScale };
        part.gameObject.SetActive(false);
        return pose;
    }

    private static Pose[] HideAll(Transform[] parts)
    {
        Pose[] poses = new Pose[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            poses[i] = Hide(parts[i]);

        return poses;
    }

    private WaitForSeconds Wait(float seconds) => new WaitForSeconds(seconds * pace);

    // Avance de 0 a 1 en esos segundos
    private IEnumerable<float> Steps(float seconds)
    {
        float length = seconds * pace;
        for (float time = 0f; time < length; time += Time.deltaTime)
            yield return time / length;

        yield return 1f;
    }

    // Vuela desde un costado, girando, hasta su lugar. from es relativo a ese lugar
    private IEnumerator Arrive(Transform part, Pose pose, Vector3 from, float seconds, float turns)
    {
        part.gameObject.SetActive(true);
        Vector3 axis = Vector3.Cross(from, Vector3.up).normalized;
        if (axis == Vector3.zero) axis = Vector3.forward;

        foreach (float progress in Steps(seconds))
        {
            float eased = 1f - Mathf.Pow(1f - progress, 3f);
            Vector3 arc = Vector3.up * (Mathf.Sin(progress * Mathf.PI) * 0.45f);

            part.localPosition = pose.Position + from * (1f - eased) + arc;
            part.localRotation = Quaternion.AngleAxis(360f * turns * (1f - eased), axis) * pose.Rotation;
            part.localScale = pose.Scale * Mathf.Clamp01(progress * 3f);
            yield return null;
        }
    }

    private IEnumerator Turn(Transform part, Quaternion target, float seconds)
    {
        Quaternion start = part.localRotation;

        foreach (float progress in Steps(seconds))
        {
            part.localRotation = Quaternion.SlerpUnclamped(start, target, Overshoot(progress));
            yield return null;
        }
    }

    // from: qué fracción del tamaño tiene al empezar, por eje
    private IEnumerator Grow(Transform part, Vector3 scale, Vector3 from, float seconds)
    {
        part.gameObject.SetActive(true);

        foreach (float progress in Steps(seconds))
        {
            part.localScale = Vector3.Scale(scale, Vector3.LerpUnclamped(from, Vector3.one, Overshoot(progress)));
            yield return null;
        }
    }

    private IEnumerator Squash(Transform box, float seconds)
    {
        Vector3 scale = box.localScale;

        foreach (float progress in Steps(seconds))
        {
            float press = Mathf.Sin(progress * Mathf.PI) * 0.18f;
            box.localScale = Vector3.Scale(scale, new Vector3(1f + press * 0.6f, 1f - press, 1f + press * 0.6f));
            yield return null;
        }

        box.localScale = scale;
    }

    private IEnumerator Hop(Transform box, float seconds)
    {
        Vector3 start = box.position;

        foreach (float progress in Steps(seconds))
        {
            box.position = start + box.up * (Mathf.Sin(progress * Mathf.PI) * size * 0.4f);
            yield return null;
        }

        box.position = start;
        yield return Squash(box, 0.2f);
    }

    private IEnumerator DropPotion(PotionData potion)
    {
        if (potion.Model == null) yield break;

        Transform model = CraftingModels.Create(potion.Model, potion.DisplayName, package.PotionSpot, potionScale);
        Vector3 high = Vector3.up * 1.5f;

        foreach (float progress in Steps(0.9f))
        {
            model.localPosition = high + Vector3.up * (Mathf.Sin(progress * Mathf.PI * 2f) * 0.08f);
            model.localRotation = Quaternion.Euler(0f, progress * 360f, 0f);
            model.localScale = Vector3.one * Mathf.Clamp01(Overshoot(progress * 2f));
            yield return null;
        }

        sparks.Burst(model.position + package.transform.up * (size * potionScale * 0.5f), size, sparkleCount / 2, sparkleColor);

        foreach (float progress in Steps(0.55f))
        {
            model.localPosition = Vector3.Lerp(high, Vector3.zero, progress * progress);
            yield return null;
        }

        yield return Squash(package.transform, 0.18f);
    }

    private IEnumerator FlyToTray(Transform box)
    {
        Camera view = Camera.main;
        if (view == null) yield break;

        Vector3 start = box.position;
        Vector3 startScale = box.localScale;
        Quaternion startRotation = box.rotation;
        float distance = Vector3.Dot(start - view.transform.position, view.transform.forward);
        float visibleHeight = 2f * distance * Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);

        foreach (float progress in Steps(flightDuration))
        {
            if (!tray.TryGetHeldViewport(out Vector2 corner, out float height))
            {
                yield return null;
                continue;
            }

            float eased = Mathf.SmoothStep(0f, 1f, progress);
            Vector3 end = view.ViewportToWorldPoint(new Vector3(corner.x, corner.y, distance));
            Vector3 arc = view.transform.up * (Mathf.Sin(eased * Mathf.PI) * size);

            box.position = Vector3.Lerp(start, end, eased) + arc;
            box.rotation = Quaternion.AngleAxis(360f * eased, view.transform.up) * startRotation;
            box.localScale = startScale * Mathf.Lerp(1f, visibleHeight * height / size, eased);
            yield return null;
        }
    }

    private IEnumerator Orbit()
    {
        TakeProps();

        for (float time = 0f; props.Count > 0; time += Time.deltaTime / pace)
        {
            for (int i = 0; i < props.Count; i++)
            {
                Prop prop = props[i];
                float enter = Mathf.Clamp01((time - i * 0.25f) / 1f);
                float lifted = Mathf.SmoothStep(0f, 1f, Mathf.Min(enter, orbitFade));
                float angle = i * Mathf.PI * 2f / props.Count + time * 1.5f;
                float radius = size * orbitRadius;
                float height = size * (1.1f + 0.35f * Mathf.Sin(time * 2.3f + i * 1.9f));

                Vector3 around = surface.position + Vector3.up * height
                    + surface.right * (Mathf.Cos(angle) * radius)
                    + surface.forward * (Mathf.Sin(angle) * radius * 0.65f);

                Quaternion spin = Quaternion.Euler(
                    Mathf.Sin(time * 2f + i) * 35f, time * 140f + i * 50f, Mathf.Cos(time * 1.7f + i) * 35f);
                Quaternion delta = Quaternion.Slerp(Quaternion.identity, spin, lifted);
                Vector3 center = Vector3.Lerp(prop.Center, around, lifted);

                // Gira sobre su centro, aunque el pivote del modelo esté en otro lado
                prop.Item.SetPositionAndRotation(center + delta * (prop.Position - prop.Center), delta * prop.Rotation);
            }

            yield return null;
        }
    }

    private void TakeProps()
    {
        PutPropsBack();
        if (tableProps == null) return;

        foreach (Transform item in tableProps)
        {
            if (item == null) continue;

            Renderer part = item.GetComponentInChildren<Renderer>();
            props.Add(new Prop
            {
                Item = item,
                Position = item.position,
                Rotation = item.rotation,
                Center = part != null ? part.bounds.center : item.position
            });
        }
    }

    private void PutPropsBack()
    {
        foreach (Prop prop in props)
        {
            if (prop.Item != null)
                prop.Item.SetPositionAndRotation(prop.Position, prop.Rotation);
        }

        props.Clear();
    }

    private static float Overshoot(float progress)
    {
        const float strength = 1.7f;
        float t = Mathf.Clamp01(progress) - 1f;
        return 1f + t * t * ((strength + 1f) * t + strength);
    }

    // ---------- Etiqueta ----------

    // La imagen de la poción, del tamaño que ocupaba la de muestra
    private static void FitLabel(SpriteRenderer image, Sprite sprite)
    {
        if (sprite == null || image.sprite == null) return;

        Vector3 before = image.sprite.bounds.size;
        Vector3 after = sprite.bounds.size;
        float factor = Mathf.Max(before.x, before.y) / Mathf.Max(0.0001f, Mathf.Max(after.x, after.y));

        image.sprite = sprite;
        image.transform.localScale *= factor;
    }

    private void OnDisable() => Clear();

    private void Clear()
    {
        if (package != null) Destroy(package.gameObject);
        package = null;

        if (sparks != null) sparks.Clear();
        if (glow != null) Destroy(glow.gameObject);
        glow = null;
        PutPropsBack();
        if (tray != null) tray.Release();
    }
}
