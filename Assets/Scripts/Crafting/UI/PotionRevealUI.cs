using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

// Cartel de la poción recién creada: penumbra violeta, destellos y el nombre que aparece letra por letra.
// Los tiempos los marca PotionShowcase.
[RequireComponent(typeof(UIDocument))]
public class PotionRevealUI : MonoBehaviour
{
    private const int TextureSize = 128;

    [SerializeField, Min(0)] private int sparkleCount = 26;
    [SerializeField, Min(0.01f)] private float fadeIn = 0.7f;
    [SerializeField] private float letterDelay = 0.045f;
    [SerializeField, Min(0.01f)] private float letterFade = 0.5f;
    [Tooltip("Tamaño del nombre al llegar a la esquina")]
    [SerializeField, Range(0.1f, 1f)] private float cornerScale = 0.28f;

    private VisualElement reveal;
    private VisualElement veil;
    private VisualElement banner;
    private VisualElement sparkleLayer;
    private Label caption;
    private Label title;

    private Sparkle[] sparkles;
    private Texture2D veilTexture;
    private Texture2D glowTexture;
    private Texture2D starTexture;
    private string potionName = "";
    private float shownTime;

    private struct Sparkle
    {
        public VisualElement Element;
        public Vector2 Position;
        public float Phase;
        public float Speed;
    }

    private void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        reveal = root.Q<VisualElement>("PotionReveal");
        veil = root.Q<VisualElement>("RevealVeil");
        banner = root.Q<VisualElement>("RevealBanner");
        sparkleLayer = root.Q<VisualElement>("RevealSparkles");
        caption = root.Q<Label>("RevealCaption");
        title = root.Q<Label>("RevealName");

        CreateTextures();

        veil.style.backgroundImage = veilTexture;
        root.Q<VisualElement>("RevealHalo").style.backgroundImage = glowTexture;
        root.Q<VisualElement>("RevealStarLeft").style.backgroundImage = starTexture;
        root.Q<VisualElement>("RevealStarRight").style.backgroundImage = starTexture;

        CreateSparkles();
        Hide();
    }

    private void OnDestroy()
    {
        Destroy(veilTexture);
        Destroy(glowTexture);
        Destroy(starTexture);
    }

    // En pausa se esconde para no tapar el menú
    private void LateUpdate() =>
        reveal.style.visibility = Time.timeScale > 0f ? Visibility.Visible : Visibility.Hidden;

    public void Show(PotionData potion)
    {
        potionName = potion.DisplayName;
        caption.text = GameText.Pick("Creaste", "You brewed");

        banner.style.translate = new Translate(0f, 0f);
        reveal.style.display = DisplayStyle.Flex;
        Animate(0f);
    }

    public void Animate(float time)
    {
        shownTime = time;
        float appear = Mathf.SmoothStep(0f, 1f, time / fadeIn);

        veil.style.opacity = appear;
        banner.style.opacity = appear;
        caption.style.opacity = 1f;
        float breathe = 1f + Mathf.Sin(time * 1.6f) * 0.015f;
        banner.style.scale = new Scale(Vector2.one * (Mathf.Lerp(0.85f, 1f, appear) * breathe));
        banner.style.translate = new Translate(0f, (1f - appear) * 40f + Mathf.Sin(time * 1.9f) * 6f);

        title.text = RevealedName(time);
        AnimateSparkles(time, appear);
    }

    // target: centro de la tarjeta de la esquina, en coordenadas de la interfaz
    public void Fly(float progress, Vector2 target)
    {
        shownTime += Time.deltaTime;
        float fade = 1f - Mathf.SmoothStep(0f, 1f, progress * 1.8f);

        veil.style.opacity = fade;
        caption.style.opacity = fade;
        title.text = potionName;

        Vector2 offset = target - banner.layout.center;
        banner.style.translate = new Translate(offset.x * progress, offset.y * progress);
        banner.style.scale = new Scale(Vector2.one * Mathf.Lerp(1f, cornerScale, progress));
        banner.style.opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, progress));

        AnimateSparkles(shownTime, fade);
    }

    public void Hide()
    {
        if (reveal != null) reveal.style.display = DisplayStyle.None;
    }

    // Punto de la interfaz expresado como punto de pantalla de la cámara
    public Vector2 ToViewport(Vector2 point)
    {
        Rect screen = reveal.parent.layout;
        return new Vector2(point.x / screen.width, 1f - point.y / screen.height);
    }

    public float ToViewportHeight(float height) => height / reveal.parent.layout.height;

    // Las letras todavía ocultas ocupan su lugar, así el nombre no se mueve al aparecer
    private string RevealedName(float time)
    {
        StringBuilder text = new StringBuilder();

        for (int i = 0; i < potionName.Length; i++)
        {
            float alpha = Mathf.Clamp01((time - fadeIn * 0.4f - i * letterDelay) / letterFade);
            text.Append("<alpha=#").Append(Mathf.RoundToInt(alpha * 255f).ToString("X2")).Append('>').Append(potionName[i]);
        }

        return text.ToString();
    }

    private void CreateSparkles()
    {
        sparkleLayer.Clear();
        sparkles = new Sparkle[sparkleCount];
        System.Random random = new System.Random(7);

        for (int i = 0; i < sparkleCount; i++)
        {
            VisualElement element = new VisualElement { pickingMode = PickingMode.Ignore };
            element.AddToClassList("reveal__sparkle");
            element.style.backgroundImage = i % 3 == 0 ? glowTexture : starTexture;

            float size = Mathf.Lerp(14f, 46f, (float)random.NextDouble());
            element.style.width = size;
            element.style.height = size;

            // En anillo alrededor de la poción, sin taparla
            float angle = (i + (float)random.NextDouble() * 0.6f) / sparkleCount * Mathf.PI * 2f;
            float radius = Mathf.Lerp(0.8f, 1.35f, (float)random.NextDouble());

            sparkles[i] = new Sparkle
            {
                Element = element,
                Position = new Vector2(50f + Mathf.Cos(angle) * radius * 17f, 42f + Mathf.Sin(angle) * radius * 28f),
                Phase = (float)random.NextDouble() * Mathf.PI * 2f,
                Speed = Mathf.Lerp(1.5f, 3.5f, (float)random.NextDouble())
            };

            sparkleLayer.Add(element);
        }
    }

    private void AnimateSparkles(float time, float strength)
    {
        foreach (Sparkle sparkle in sparkles)
        {
            float twinkle = 0.5f + 0.5f * Mathf.Sin(time * sparkle.Speed + sparkle.Phase);

            sparkle.Element.style.left = Length.Percent(sparkle.Position.x + Mathf.Sin(time * 0.7f + sparkle.Phase) * 0.8f);
            sparkle.Element.style.top = Length.Percent(sparkle.Position.y - time * sparkle.Speed * 0.7f);
            sparkle.Element.style.opacity = strength * twinkle;
            sparkle.Element.style.scale = new Scale(Vector2.one * Mathf.Lerp(0.5f, 1.1f, twinkle));
            sparkle.Element.style.rotate = new Rotate(Mathf.Sin(time * 0.9f + sparkle.Phase) * 25f);
        }
    }

    private void CreateTextures()
    {
        if (veilTexture != null) return;

        // Penumbra en los bordes, con el centro limpio para que la poción se vea entera
        veilTexture = CreateTexture((x, y) =>
        {
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1.2f, Mathf.Sqrt(x * x + y * y)));
            return new Color(0.07f, 0.02f, 0.14f, Mathf.Lerp(0.12f, 0.88f, edge));
        });

        glowTexture = CreateTexture((x, y) =>
        {
            float falloff = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y));
            return new Color(1f, 1f, 1f, falloff * falloff);
        });

        // Estrella de cuatro puntas
        starTexture = CreateTexture((x, y) =>
        {
            float rays = Mathf.Clamp01(1f - (Mathf.Sqrt(Mathf.Abs(x)) + Mathf.Sqrt(Mathf.Abs(y))));
            float core = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) * 3f);
            return new Color(1f, 0.95f, 0.82f, Mathf.Clamp01(rays * 2.5f + core * core));
        });
    }

    // paint recibe la posición entre -1 y 1
    private static Texture2D CreateTexture(System.Func<float, float, Color> paint)
    {
        Texture2D texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };

        Color[] pixels = new Color[TextureSize * TextureSize];

        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
                pixels[y * TextureSize + x] = paint(x / (TextureSize - 1f) * 2f - 1f, y / (TextureSize - 1f) * 2f - 1f);
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
