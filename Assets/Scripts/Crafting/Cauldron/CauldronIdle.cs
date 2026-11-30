using UnityEngine;
using Random = UnityEngine.Random;

// El caldero en reposo: el brebaje gira adentro, suelta burbujas que revientan, un poco de
// vapor y chispas que suben en espiral. Todo queda sobre la boca, sin tapar los ingredientes
public class CauldronIdle : MonoBehaviour, ICraftingPart
{
    private const int SurfacePixels = 128;
    private const int BubblePixels = 64;

    [Tooltip("De acá sale la imagen difuminada del resplandor")]
    [SerializeField] private CauldronView cauldron;
    [Tooltip("De acá sale la imagen del vapor")]
    [SerializeField] private CauldronEffects effects;
    [Tooltip("Boca del caldero. Posiciones y tamaños usan sus unidades")]
    [SerializeField] private Transform mouth;

    [Header("Brebaje")]
    [Tooltip("Cuánto más abajo de la boca está la superficie")]
    [SerializeField] private float surfaceDepth = 0.42f;
    [Tooltip("Diámetro. Los bordes quedan metidos en la pared del caldero")]
    [SerializeField, Min(0f)] private float surfaceSize = 1.16f;
    [SerializeField] private Color brewColor = new Color(0.22f, 0.36f, 0.03f, 1f);
    [SerializeField] private Color swirlColor = new Color(0.55f, 0.88f, 0.05f, 0.9f);
    [Tooltip("Grados por segundo que gira el remolino")]
    [SerializeField] private float swirlSpeed = 28f;

    [Header("Resplandor sobre la boca")]
    [SerializeField] private Color glowColor = new Color(0.45f, 0.85f, 0.05f, 0.25f);
    [SerializeField, Min(0f)] private float glowSize = 1.7f;
    [Tooltip("Latidos por segundo")]
    [SerializeField, Min(0f)] private float glowPulse = 0.35f;

    [Header("Burbujas")]
    [SerializeField, Min(0)] private int bubbleCount = 6;
    [SerializeField] private Color bubbleColor = new Color(0.68f, 0.92f, 0.18f, 0.9f);
    [SerializeField] private Vector2 bubbleSize = new Vector2(0.1f, 0.22f);
    [Tooltip("Cuánto suben desde la superficie antes de reventar")]
    [SerializeField] private Vector2 bubbleRise = new Vector2(0.15f, 0.75f);
    [SerializeField] private Vector2 bubbleLife = new Vector2(0.9f, 2.2f);

    [Header("Vapor")]
    [SerializeField, Min(0)] private int steamCount = 5;
    [SerializeField] private Color steamColor = new Color(0.45f, 0.62f, 0.12f, 0.28f);
    [SerializeField, Min(0f)] private float steamHeight = 1.5f;
    [SerializeField] private Vector2 steamLife = new Vector2(2.6f, 3.8f);

    [Header("Chispas")]
    [SerializeField, Min(0)] private int sparkCount = 7;
    [SerializeField] private Color sparkColor = new Color(0.76f, 1f, 0.22f, 1f);
    [SerializeField] private Vector2 sparkSize = new Vector2(0.14f, 0.28f);
    [Tooltip("Hasta dónde suben sobre la boca")]
    [SerializeField] private Vector2 sparkHeight = new Vector2(0.7f, 1.7f);
    [Tooltip("Cuánto se apartan del centro. Los ingredientes empiezan a unas 0,7 unidades")]
    [SerializeField, Min(0f)] private float sparkSpread = 0.5f;
    [SerializeField] private Vector2 sparkLife = new Vector2(1.8f, 3.2f);

    [Header("Mientras prepara")]
    [Tooltip("Cuánto se ven burbujas, vapor y chispas, para no competir con el estallido")]
    [SerializeField, Range(0f, 1f)] private float busyStrength = 0.15f;

    private enum Kind { Bubble, Steam, Spark }

    private class Mote
    {
        public Kind Kind;
        public SpriteRenderer Sprite;
        public Vector3 Start;
        public float Rise;
        public float Size;
        public float Life;
        public float Age;
        public float Seed;
    }

    private CraftingService service;
    private Transform root;
    private SpriteRenderer swirl;
    private SpriteRenderer glow;
    private Mote[] motes;
    private Sprite baseSprite;
    private Sprite swirlSprite;
    private Sprite bubbleSprite;
    private Sprite starSprite;
    private float strength = 1f;

    public void Bind(CraftingService craftingService) => service = craftingService;

    private void Start()
    {
        root = new GameObject("Reposo") { layer = mouth.gameObject.layer }.transform;
        root.SetParent(mouth, false);

        baseSprite = CreateSprite(SurfacePixels, BrewPixel);
        swirlSprite = CreateSprite(SurfacePixels, SwirlPixel);
        bubbleSprite = CreateSprite(BubblePixels, BubblePixel);
        starSprite = MagicSparks.CreateStarSprite();

        CreateSurface("Brebaje", baseSprite, brewColor, -2, 0f);
        swirl = CreateSurface("Remolino", swirlSprite, swirlColor, -1, 0.005f);

        glow = CreateRenderer("Resplandor", cauldron.SoftCircle, -1);
        glow.transform.localPosition = Vector3.down * (surfaceDepth * 0.4f);

        motes = new Mote[bubbleCount + steamCount + sparkCount];

        for (int i = 0; i < motes.Length; i++)
        {
            Kind kind = i < bubbleCount ? Kind.Bubble : i < bubbleCount + steamCount ? Kind.Steam : Kind.Spark;
            Sprite sprite = kind == Kind.Bubble ? bubbleSprite : kind == Kind.Steam ? effects.Wisp : starSprite;
            motes[i] = new Mote { Kind = kind, Sprite = CreateRenderer(kind.ToString(), sprite, 0) };
            Restart(motes[i]);
            // Ya empezado, repartido a lo largo de su recorrido
            motes[i].Age = motes[i].Life * Random.value;
        }
    }

    private void OnEnable()
    {
        if (root != null) root.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        if (root != null) root.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
        Release(baseSprite);
        Release(swirlSprite);
        Release(bubbleSprite);
        Release(starSprite);
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        bool busy = service != null && service.IsBusy;
        strength = Mathf.MoveTowards(strength, busy ? busyStrength : 1f, deltaTime * 2.5f);

        Camera view = Camera.main;
        Quaternion facing = view != null ? view.transform.rotation : Quaternion.identity;
        float time = Time.time;

        swirl.transform.localRotation = Quaternion.Euler(0f, time * swirlSpeed, 0f) * Quaternion.Euler(90f, 0f, 0f);

        float beat = 0.5f + 0.5f * Mathf.Sin(time * glowPulse * Mathf.PI * 2f);
        glow.transform.localScale = Vector3.one * (glowSize * Mathf.Lerp(0.92f, 1.08f, beat));
        glow.transform.rotation = facing;
        glow.color = Faded(glowColor, Mathf.Lerp(0.7f, 1f, beat));

        foreach (Mote mote in motes)
        {
            mote.Age += deltaTime;
            if (mote.Age >= mote.Life) Restart(mote);

            float progress = mote.Age / mote.Life;
            if (mote.Kind == Kind.Bubble) MoveBubble(mote, progress, facing);
            else if (mote.Kind == Kind.Steam) MoveSteam(mote, progress, facing);
            else MoveSpark(mote, progress, facing);
        }
    }

    private void Restart(Mote mote)
    {
        mote.Age = 0f;
        mote.Seed = Random.Range(0f, 100f);

        Vector3 surface = Vector3.down * surfaceDepth;
        Vector2 spot = Random.insideUnitCircle * (surfaceSize * 0.5f);

        switch (mote.Kind)
        {
            case Kind.Bubble:
                mote.Start = surface + new Vector3(spot.x, 0f, spot.y) * 0.7f;
                mote.Rise = Random.Range(bubbleRise.x, bubbleRise.y);
                mote.Size = Random.Range(bubbleSize.x, bubbleSize.y);
                mote.Life = Random.Range(bubbleLife.x, bubbleLife.y);
                break;

            case Kind.Steam:
                mote.Start = surface + new Vector3(spot.x, 0.15f, spot.y) * 0.5f;
                mote.Rise = steamHeight * Random.Range(0.8f, 1.2f);
                mote.Size = Random.Range(0.55f, 0.85f);
                mote.Life = Random.Range(steamLife.x, steamLife.y);
                break;

            default:
                mote.Start = surface + new Vector3(spot.x, 0f, spot.y) * 0.5f;
                mote.Rise = surfaceDepth + Random.Range(sparkHeight.x, sparkHeight.y);
                mote.Size = Random.Range(sparkSize.x, sparkSize.y);
                mote.Life = Random.Range(sparkLife.x, sparkLife.y);
                break;
        }
    }

    // Sube creciendo, se bambolea y al final se infla de golpe y desaparece
    private void MoveBubble(Mote mote, float progress, Quaternion facing)
    {
        const float pop = 0.82f;
        float rising = Mathf.Clamp01(progress / pop);
        float burst = Mathf.InverseLerp(pop, 1f, progress);

        Vector3 wobble = Vector3.right * (Mathf.Sin(mote.Age * 6f + mote.Seed) * 0.04f * rising);
        float size = mote.Size * Mathf.Lerp(0.35f, 1f, Mathf.Sqrt(rising)) * (1f + burst * 0.8f);

        Place(mote, mote.Start + Vector3.up * (mote.Rise * rising * rising) + wobble, size, facing,
            Faded(bubbleColor, (1f - burst) * Mathf.Clamp01(progress * 8f)));
    }

    private void MoveSteam(Mote mote, float progress, Quaternion facing)
    {
        Vector3 drift = Vector3.right * (Mathf.Sin(progress * 4f + mote.Seed) * 0.2f * progress);
        Quaternion turn = facing * Quaternion.Euler(0f, 0f, mote.Seed * 3.6f + mote.Age * 20f);

        Place(mote, mote.Start + Vector3.up * (mote.Rise * progress) + drift,
            mote.Size * Mathf.Lerp(0.6f, 1.7f, progress), turn,
            Faded(steamColor, Mathf.Sin(progress * Mathf.PI)));
    }

    // Sube en espiral, titilando
    private void MoveSpark(Mote mote, float progress, Quaternion facing)
    {
        float eased = 1f - (1f - progress) * (1f - progress);
        float angle = mote.Seed + progress * 5f;
        Vector3 circle = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (sparkSpread * eased);
        float twinkle = 0.65f + 0.35f * Mathf.Sin(mote.Age * 9f + mote.Seed);

        Place(mote, mote.Start + circle + Vector3.up * (mote.Rise * eased), mote.Size * twinkle, facing,
            Faded(sparkColor, Mathf.Clamp01(progress * 5f) * (1f - progress * progress)));
    }

    private static void Place(Mote mote, Vector3 position, float size, Quaternion rotation, Color color)
    {
        Transform body = mote.Sprite.transform;
        body.localPosition = position;
        body.localScale = Vector3.one * size;
        body.rotation = rotation;
        mote.Sprite.color = color;
    }

    private Color Faded(Color color, float amount)
    {
        color.a *= amount * strength;
        return color;
    }

    private SpriteRenderer CreateRenderer(string name, Sprite sprite, int order)
    {
        SpriteRenderer part = new GameObject(name) { layer = root.gameObject.layer }.AddComponent<SpriteRenderer>();
        part.transform.SetParent(root, false);
        part.sprite = sprite;
        part.sortingOrder = order;
        return part;
    }

    // Acostada, a la altura del brebaje
    private SpriteRenderer CreateSurface(string name, Sprite sprite, Color color, int order, float lift)
    {
        SpriteRenderer part = CreateRenderer(name, sprite, order);
        part.transform.localPosition = Vector3.down * (surfaceDepth - lift);
        part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        part.transform.localScale = Vector3.one * surfaceSize;
        part.color = color;
        return part;
    }

    // Disco parejo, más claro hacia el centro. point va de -1 a 1
    private static Color BrewPixel(Vector2 point)
    {
        float distance = point.magnitude;
        float light = Mathf.Lerp(1.25f, 0.75f, distance);
        return new Color(light, light, light, Mathf.InverseLerp(1f, 0.94f, distance));
    }

    // Dos brazos en espiral que se esfuman hacia el borde
    private static Color SwirlPixel(Vector2 point)
    {
        float distance = point.magnitude;
        float angle = Mathf.Atan2(point.y, point.x);
        float arms = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(angle * 2f + distance * 8f), 3f);
        float core = Mathf.Clamp01(1f - distance * 3f) * 0.7f;
        return new Color(1f, 1f, 1f, Mathf.Clamp01(arms + core) * Mathf.InverseLerp(1f, 0.6f, distance));
    }

    // Borde marcado, centro casi transparente y un brillo arriba a la izquierda
    private static Color BubblePixel(Vector2 point)
    {
        float distance = point.magnitude;
        float rim = Mathf.InverseLerp(0.55f, 0.82f, distance) * Mathf.InverseLerp(1f, 0.9f, distance);
        float body = Mathf.InverseLerp(1f, 0.9f, distance) * 0.2f;
        float shine = Mathf.InverseLerp(0.26f, 0.1f, Vector2.Distance(point, new Vector2(-0.35f, 0.38f)));
        return new Color(1f, 1f, 1f, Mathf.Clamp01(rim + body + shine));
    }

    // Imagen de 1 unidad armada píxel por píxel
    private static Sprite CreateSprite(int pixels, System.Func<Vector2, Color> paint)
    {
        Texture2D texture = new Texture2D(pixels, pixels, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };

        Color[] colors = new Color[pixels * pixels];

        for (int i = 0; i < colors.Length; i++)
        {
            Vector2 point = new Vector2(i % pixels + 0.5f, i / pixels + 0.5f) / pixels * 2f - Vector2.one;
            colors[i] = paint(point);
        }

        texture.SetPixels(colors);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, pixels, pixels), Vector2.one * 0.5f, pixels);
    }

    private static void Release(Sprite sprite)
    {
        if (sprite == null) return;

        Destroy(sprite.texture);
        Destroy(sprite);
    }
}
