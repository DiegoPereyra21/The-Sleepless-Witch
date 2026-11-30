using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

// Lo que se ve al terminar de revolver: el caldero tiembla y revienta en humo y chispas,
// con unos colores si sale una poción y otros si la mezcla se arruina, y ahí sube una calavera
public class CauldronEffects : MonoBehaviour
{
    [Serializable]
    private struct Palette
    {
        public Color smoke;
        [Tooltip("El estallido mezcla el humo con este tono")]
        public Color smokeShade;
        public Color spark;
        public Color flash;
    }

    [Tooltip("De acá sale la imagen difuminada del humo y las chispas")]
    [SerializeField] private CauldronView cauldron;
    [Tooltip("Lo que tiembla. Gira alrededor de su base")]
    [SerializeField] private Transform shaken;
    [Tooltip("Boca del caldero. Los tamaños de los efectos usan sus unidades")]
    [SerializeField] private Transform mouth;

    [Header("Temblor")]
    [SerializeField, Min(0.05f)] private float rumbleTime = 0.9f;
    [SerializeField] private float rumbleAngle = 5f;
    [SerializeField, Min(0f)] private float rumbleOffset = 0.12f;

    [Header("Colores")]
    [SerializeField] private Palette success = new Palette
    {
        smoke = new Color(0.78f, 0.62f, 1f, 0.8f),
        smokeShade = new Color(1f, 0.7f, 0.85f, 0.8f),
        spark = new Color(1f, 0.85f, 0.4f, 1f),
        flash = new Color(1f, 0.78f, 0.45f)
    };
    [SerializeField] private Palette failure = new Palette
    {
        smoke = new Color(0.55f, 0.62f, 0.4f, 0.9f),
        smokeShade = new Color(0.35f, 0.24f, 0.45f, 0.9f),
        spark = new Color(0.75f, 1f, 0.35f, 1f),
        flash = new Color(0.6f, 1f, 0.3f)
    };

    [Header("Humo y chispas")]
    [SerializeField, Min(0)] private int smokeCount = 28;
    [SerializeField, Min(0)] private int sparkCount = 18;

    [Header("Calavera, si la mezcla se arruina")]
    [SerializeField] private Sprite skullSprite;
    [Tooltip("La hace moverse como humo, formarse y disiparse")]
    [SerializeField] private Material skullMaterial;
    [SerializeField, Min(0.1f)] private float skullSize = 3.2f;
    [Tooltip("Hasta dónde sube sobre la boca")]
    [SerializeField, Min(0f)] private float skullHeight = 2.2f;
    [SerializeField, Min(0.5f)] private float skullTime = 3f;
    [Tooltip("Jirones que salen en círculo cuando se dispersa")]
    [SerializeField, Min(0)] private int scatterCount = 16;

    [Header("Destello")]
    [SerializeField, Min(0f)] private float flashIntensity = 8f;
    [SerializeField, Min(0.05f)] private float flashTime = 0.8f;

    private const int WispPixels = 128;
    private static readonly int Reveal = Shader.PropertyToID("_Reveal");
    private static readonly int Spread = Shader.PropertyToID("_Spread");
    private static readonly int Margin = Shader.PropertyToID("_Margin");

    private class Particle
    {
        public SpriteRenderer Sprite;
        public Vector3 Velocity;
        public float Gravity;
        public float StartSize;
        public float EndSize;
        public float Life;
        public float Age;
        public Color Color;
        public float Angle;
    }

    private readonly List<Particle> particles = new List<Particle>();
    private Light flash;
    private float flashLeft;
    private bool shaking;
    private Vector3 restPosition;
    private Quaternion restRotation;
    private Palette current;
    private SpriteRenderer skull;
    private Material skullInstance;
    private Texture2D wispTexture;
    private Sprite wisp;

    // Bocanada irregular de 1 unidad
    public Sprite Wisp
    {
        get
        {
            if (wisp == null) CreateWispSprite();
            return wisp;
        }
    }

    // Tiembla cada vez más y larga bocanadas. succeeded elige los colores de todo lo que sigue
    public IEnumerator Rumble(bool succeeded)
    {
        current = succeeded ? success : failure;
        restPosition = shaken.localPosition;
        restRotation = shaken.localRotation;
        shaking = true;

        float nextWisp = 0f;

        for (float time = 0f; time < rumbleTime; time += Time.deltaTime)
        {
            float strength = time / rumbleTime;
            shaken.localRotation = restRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(time * 38f) * rumbleAngle * strength);
            shaken.localPosition = restPosition + Vector3.right * (Mathf.Sin(time * 57f) * rumbleOffset * strength);
            Glow(flashIntensity * 0.5f * strength);

            if (time >= nextWisp)
            {
                Vector3 offset = new Vector3(Random.Range(-0.6f, 0.6f), 0f, -0.3f);
                Add(offset, new Vector3(offset.x * 0.5f, Random.Range(1f, 2f), 0f), 0f, 0.3f, 1.1f, 0.7f, current.smoke);
                nextWisp += Mathf.Lerp(0.2f, 0.06f, strength);
            }

            yield return null;
        }

        Settle();
    }

    public void Burst()
    {
        for (int i = 0; i < smokeCount; i++)
        {
            Vector3 direction = new Vector3(Random.Range(-1f, 1f), Random.Range(0.2f, 1f), Random.Range(-0.5f, 0.1f));
            Color color = Color.Lerp(current.smoke, current.smokeShade, Random.value);
            Add(direction * 0.5f, direction * Random.Range(1.2f, 3.2f), 0f,
                Random.Range(0.6f, 1.2f), Random.Range(2f, 3.4f), Random.Range(1f, 1.8f), color);
        }

        for (int i = 0; i < sparkCount; i++)
        {
            Vector3 velocity = new Vector3(Random.Range(-5f, 5f), Random.Range(3f, 7.5f), Random.Range(-1.5f, 0f));
            Add(Vector3.zero, velocity, 11f, Random.Range(0.25f, 0.45f), 0.05f, Random.Range(0.7f, 1.2f), current.spark);
        }

        flashLeft = flashTime;
    }

    // Una calavera de humo se forma sobre el caldero y se dispersa hacia todos lados
    public IEnumerator FloatSkull()
    {
        skull = new GameObject("Calavera") { layer = mouth.gameObject.layer }.AddComponent<SpriteRenderer>();
        skull.transform.SetParent(mouth, false);
        skull.sprite = skullSprite;
        skull.sortingOrder = 1; // por delante de las bocanadas
        skullInstance = new Material(skullMaterial);
        skull.sharedMaterial = skullInstance;
        float margin = skullInstance.GetFloat(Margin);

        float nextWisp = 0f;
        int wisps = 0;
        bool scattered = false;

        for (float time = 0f; time < skullTime; time += Time.deltaTime)
        {
            float rise = Mathf.SmoothStep(0f, 1f, time / (skullTime * 0.35f));
            float leave = Mathf.InverseLerp(skullTime * 0.55f, skullTime, time);
            // Primero se abre y recién después se borra
            skullInstance.SetFloat(Reveal, rise * (1f - Mathf.SmoothStep(0.2f, 1f, leave)));
            skullInstance.SetFloat(Spread, Mathf.SmoothStep(0f, 1f, leave));

            // Sube al formarse y después se queda abriéndose en el lugar
            Transform body = skull.transform;
            body.localPosition = new Vector3(0f, skullHeight * rise + time * 0.05f, -0.6f);
            body.localScale = Vector3.one
                * (skullSize * margin * (Mathf.Lerp(0.7f, 1f, rise) + time * 0.03f + leave * 0.1f));

            Camera view = Camera.main;
            if (view != null) body.rotation = view.transform.rotation;

            if (time >= nextWisp && leave < 0.4f)
            {
                // Uno de cada tres pasa por delante y la vela
                bool front = wisps++ % 3 == 0;

                // Mientras se forma suben desde la boca; después se escapan de ella hacia cualquier lado
                if (rise < 1f)
                {
                    Vector3 start = new Vector3(Random.Range(-0.8f, 0.8f), Random.Range(0f, 0.8f), -0.3f);
                    Drift(start, new Vector3(-start.x * 0.4f, Random.Range(1f, 2.2f), 0f), front);
                }
                else
                {
                    Vector3 direction = Around(Random.Range(0f, 360f));
                    Drift(body.localPosition + direction * Random.Range(0.3f, 0.8f),
                        direction * Random.Range(1.2f, 2.6f), front);
                }

                nextWisp += 0.08f;
            }

            // Al empezar a irse suelta una corona entera
            if (!scattered && leave > 0f)
            {
                scattered = true;

                for (int i = 0; i < scatterCount; i++)
                {
                    Vector3 direction = Around((i + Random.Range(-0.3f, 0.3f)) * 360f / scatterCount);
                    Drift(body.localPosition + direction * 0.7f, direction * Random.Range(2.4f, 3.8f), i % 3 == 0);
                }
            }

            yield return null;
        }

        RemoveSkull();
    }

    // Dirección en el plano que mira a la cámara
    private static Vector3 Around(float degrees) => Quaternion.Euler(0f, 0f, degrees) * Vector3.up;

    // Un jirón de la calavera, por delante o por detrás de ella
    private void Drift(Vector3 position, Vector3 velocity, bool front)
    {
        position.z = front ? -1f : -0.3f;
        Color color = current.smoke;
        color.a *= front ? 0.35f : 0.6f;

        Particle added = AddWisp(position, velocity, 0.7f, Random.Range(1.5f, 2.2f), 1.3f, color);
        if (front) added.Sprite.sortingOrder = 2;
    }

    private void RemoveSkull()
    {
        if (skull != null) Destroy(skull.gameObject);
        if (skullInstance != null) Destroy(skullInstance);
        skull = null;
        skullInstance = null;
    }

    // Corta todo y deja el caldero quieto
    public void Stop()
    {
        Settle();
        RemoveSkull();

        foreach (Particle particle in particles)
        {
            if (particle.Sprite != null) Destroy(particle.Sprite.gameObject);
        }

        particles.Clear();
        flashLeft = 0f;
        Glow(0f);
    }

    private void OnDisable() => Stop();

    private void OnDestroy()
    {
        if (wisp != null) Destroy(wisp);
        if (wispTexture != null) Destroy(wispTexture);
    }

    private void Settle()
    {
        if (!shaking) return;

        shaking = false;
        shaken.localPosition = restPosition;
        shaken.localRotation = restRotation;
    }

    // Bocanada irregular y girada, para que no se vea como una burbuja
    private Particle AddWisp(Vector3 position, Vector3 velocity, float startSize, float endSize, float life, Color color)
    {
        Add(position, velocity, 0f, startSize, endSize, life, color);

        Particle added = particles[particles.Count - 1];
        added.Sprite.sprite = Wisp;
        added.Angle = Random.Range(0f, 360f);
        return added;
    }

    private void CreateWispSprite()
    {
        wispTexture = new Texture2D(WispPixels, WispPixels, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };

        Color[] pixels = new Color[WispPixels * WispPixels];

        for (int y = 0; y < WispPixels; y++)
        {
            for (int x = 0; x < WispPixels; x++)
            {
                Vector2 point = new Vector2(x, y) / (WispPixels - 1);
                float fade = Mathf.SmoothStep(0f, 1f, 1f - Vector2.Distance(point, Vector2.one * 0.5f) * 2f);
                float noise = Mathf.PerlinNoise(point.x * 4f, point.y * 4f) * 0.65f
                    + Mathf.PerlinNoise(point.x * 11f + 5f, point.y * 11f) * 0.35f;
                pixels[y * WispPixels + x] = new Color(1f, 1f, 1f, fade * Mathf.InverseLerp(0.25f, 0.75f, noise));
            }
        }

        wispTexture.SetPixels(pixels);
        wispTexture.Apply(false, true);
        wisp = Sprite.Create(wispTexture, new Rect(0, 0, WispPixels, WispPixels), Vector2.one * 0.5f, WispPixels);
    }

    // position y velocity en unidades de la boca
    private void Add(Vector3 position, Vector3 velocity, float gravity, float startSize, float endSize, float life, Color color)
    {
        SpriteRenderer sprite = new GameObject("Efecto") { layer = mouth.gameObject.layer }.AddComponent<SpriteRenderer>();
        sprite.transform.SetParent(mouth, false);
        sprite.transform.localPosition = position;
        sprite.transform.localScale = Vector3.one * startSize;
        sprite.sprite = cauldron.SoftCircle;
        sprite.color = color;

        particles.Add(new Particle
        {
            Sprite = sprite,
            Velocity = velocity,
            Gravity = gravity,
            StartSize = startSize,
            EndSize = endSize,
            Life = life,
            Color = color
        });
    }

    private void Update()
    {
        if (flashLeft > 0f)
        {
            flashLeft = Mathf.Max(0f, flashLeft - Time.deltaTime);
            Glow(flashIntensity * flashLeft / flashTime);
        }

        Camera view = Camera.main;

        for (int i = particles.Count - 1; i >= 0; i--)
        {
            Particle particle = particles[i];
            particle.Age += Time.deltaTime;

            if (particle.Age >= particle.Life)
            {
                Destroy(particle.Sprite.gameObject);
                particles.RemoveAt(i);
                continue;
            }

            float progress = particle.Age / particle.Life;
            particle.Velocity += Vector3.down * (particle.Gravity * Time.deltaTime);
            // El humo (sin gravedad) se va frenando
            if (particle.Gravity <= 0f) particle.Velocity *= Mathf.Exp(-1.5f * Time.deltaTime);

            Transform body = particle.Sprite.transform;
            body.localPosition += particle.Velocity * Time.deltaTime;
            body.localScale = Vector3.one * Mathf.Lerp(particle.StartSize, particle.EndSize, progress);
            if (view != null) body.rotation = view.transform.rotation * Quaternion.Euler(0f, 0f, particle.Angle);

            Color color = particle.Color;
            color.a *= 1f - progress * progress;
            particle.Sprite.color = color;
        }
    }

    private void Glow(float intensity)
    {
        if (flash == null)
        {
            if (intensity <= 0f) return;

            flash = new GameObject("Destello").AddComponent<Light>();
            flash.transform.SetParent(mouth, false);
            flash.transform.localPosition = new Vector3(0f, 1f, -1.2f);
            flash.type = LightType.Point;
            flash.range = 9f * mouth.lossyScale.y;
        }

        flash.color = current.flash;
        flash.intensity = intensity;
        flash.enabled = intensity > 0f;
    }
}
