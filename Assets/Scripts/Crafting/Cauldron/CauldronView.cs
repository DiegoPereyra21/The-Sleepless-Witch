using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Muestra lo que hay en el caldero, con un lugar propio alrededor para cada ingrediente,
// y recibe los que se le sueltan
public class CauldronView : MonoBehaviour, IPointerTarget, IDropTarget, ICraftingPart
{
    private const int AuraPixels = 128;

    [SerializeField] private InteractableOutline outline;

    [Header("Ingredientes flotando")]
    [Tooltip("Centro de la boca del caldero")]
    [SerializeField] private Transform contentRoot;
    [Tooltip("Un lugar por ingrediente distinto, respecto de la boca. Se ocupan en este orden")]
    [SerializeField] private Vector3[] places =
    {
        new Vector3(-1.1f, 0.45f, -0.1f),
        new Vector3(1.1f, 0.45f, -0.1f),
        new Vector3(-0.8f, 1.85f, -0.1f),
        new Vector3(0.8f, 1.85f, -0.1f),
        new Vector3(0f, 2.95f, -0.1f)
    };

    // Un lugar propio por cada tipo que entra (la escena puede traer una lista vieja con menos)
    private static readonly Vector3[] DefaultPlaces =
    {
        new Vector3(-1.1f, 0.45f, -0.1f),
        new Vector3(1.1f, 0.45f, -0.1f),
        new Vector3(-0.8f, 1.85f, -0.1f),
        new Vector3(0.8f, 1.85f, -0.1f),
        new Vector3(0f, 2.95f, -0.1f)
    };

    private Vector3[] Places => places != null && places.Length >= CraftingService.MaxIngredientKinds ? places : DefaultPlaces;
    [SerializeField, Min(0.05f)] private float itemSize = 1f;
    [SerializeField, Min(0f)] private float bobHeight = 0.08f;
    [SerializeField] private float bobSpeed = 1.6f;
    [SerializeField] private float swayAngle = 18f;

    [Header("Resplandor detrás de cada uno")]
    [SerializeField] private Color auraColor = new Color(0.72f, 0.55f, 1f, 0.6f);
    [SerializeField, Min(0f)] private float auraSize = 1.55f;

    [Header("Al preparar")]
    [Tooltip("Cuánto más arriba de la boca pasan antes de hundirse")]
    [SerializeField] private float diveHeight = 1.2f;
    [SerializeField] private float diveDepth = 0.5f;

    [Header("Luz sobre los ingredientes")]
    [Tooltip("Sin esto los hongos, las bayas y demás quedan oscuros junto al caldero")]
    [SerializeField, Min(0f)] private float itemLightIntensity = 10f;
    [SerializeField, Min(0f)] private float itemLightRange = 9f;
    [SerializeField] private Vector3 itemLightPosition = new Vector3(0f, 1.6f, -3f);

    private readonly List<CauldronItem> items = new List<CauldronItem>();
    private CraftingService service;
    private Texture2D auraTexture;
    private Sprite auraSprite;

    public InteractableOutline Outline => outline;
    public string HoverText => null;
    public IReadOnlyList<CauldronItem> Items => items;
    public float ItemSize => itemSize;
    public bool IsSwallowing { get; private set; }

    // Disco blanco difuminado de 1 unidad, para resplandores y efectos
    public Sprite SoftCircle
    {
        get
        {
            if (auraSprite == null) CreateAuraSprite();
            return auraSprite;
        }
    }

    public void Bind(CraftingService craftingService)
    {
        service = craftingService;
        CreateItemLight();
        service.Cauldron.OnChanged += Sync;
        Sync();
    }

    private void OnDestroy()
    {
        if (service != null) service.Cauldron.OnChanged -= Sync;
        if (auraSprite != null) Destroy(auraSprite);
        if (auraTexture != null) Destroy(auraTexture);
    }

    public void SetHovered(bool hovered) { }

    public void Drop(ItemKey key) => service.AddToCauldron(key);

    public void TakeOut(CauldronItem item) => service.RemoveFromCauldron(item.Key);

    // Contornos de los ítems de un tipo (para que el tutorial los haga titilar)
    public IEnumerable<InteractableOutline> OutlinesOf(ItemKey key)
    {
        foreach (CauldronItem item in items)
        {
            if (item.Key == key && item.Outline != null)
                yield return item.Outline;
        }
    }

    // Los ingredientes giran y se hunden en el caldero, uno detrás de otro
    public IEnumerator Swallow(float duration)
    {
        IsSwallowing = true;

        float stagger = items.Count > 1 ? duration * 0.35f / (items.Count - 1) : 0f;
        float travel = duration - stagger * Mathf.Max(0, items.Count - 1);

        for (float time = 0f; time < duration; time += Time.deltaTime)
        {
            for (int i = 0; i < items.Count; i++)
                Dive(items[i], Mathf.Clamp01((time - i * stagger) / travel));

            yield return null;
        }

        foreach (CauldronItem item in items)
            item.gameObject.SetActive(false);
    }

    // Si la preparación se corta, vuelven a su lugar
    public void Restore()
    {
        IsSwallowing = false;

        foreach (CauldronItem item in items)
            item.gameObject.SetActive(true);
    }

    private void Dive(CauldronItem item, float progress)
    {
        float eased = progress * progress * (3f - 2f * progress);
        Vector3 start = PlaceOf(item.Place);
        Vector3 middle = new Vector3(start.x * 0.3f, Mathf.Max(start.y, 0f) + diveHeight, start.z * 0.3f);
        Vector3 end = Vector3.down * diveDepth;

        Vector3 position = Vector3.Lerp(Vector3.Lerp(start, middle, eased), Vector3.Lerp(middle, end, eased), eased);

        item.transform.localPosition = position;
        item.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.15f, eased * eased);
        item.Visual.localRotation = Quaternion.Euler(0f, eased * 540f, 0f);
        item.SetAura(1f - eased);
    }

    // Ajusta los modelos a lo que dice el contenedor
    private void Sync()
    {
        IReadOnlyDictionary<ItemKey, int> contents = service.Cauldron.Contents;

        for (int i = items.Count - 1; i >= 0; i--)
        {
            if (!contents.ContainsKey(items[i].Key))
                Remove(items[i]);
        }

        foreach (KeyValuePair<ItemKey, int> pair in contents)
        {
            CauldronItem item = Find(pair.Key);
            if (item == null) item = Add(pair.Key);
            if (item != null) item.SetCount(pair.Value);
        }

        if (items.Count == 0) IsSwallowing = false;
    }

    private void CreateItemLight()
    {
        if (itemLightIntensity <= 0f || contentRoot == null || contentRoot.Find("LuzIngredientes") != null) return;

        Light light = new GameObject("LuzIngredientes") { layer = contentRoot.gameObject.layer }.AddComponent<Light>();
        light.transform.SetParent(contentRoot, false);
        light.transform.localPosition = itemLightPosition;
        light.type = LightType.Point;
        light.range = itemLightRange;
        light.intensity = itemLightIntensity;
        light.color = new Color(1f, 0.95f, 0.85f);
        light.shadows = LightShadows.None;
    }

    private CauldronItem Find(ItemKey key)
    {
        foreach (CauldronItem item in items)
        {
            if (item.Key == key) return item;
        }

        return null;
    }

    private CauldronItem Add(ItemKey key)
    {
        GameObject root = new GameObject(key.DisplayName) { layer = contentRoot.gameObject.layer };
        root.transform.SetParent(contentRoot, false);

        Transform visual = CraftingModels.Create(key, root.transform, itemSize);

        if (visual == null)
        {
            Destroy(root);
            return null;
        }

        // El modelo nace apoyado en su origen: se centra para que gire sobre sí mismo
        Transform pivot = new GameObject("Giro") { layer = root.layer }.transform;
        pivot.SetParent(root.transform, false);
        visual.SetParent(pivot, false);
        visual.localPosition = Vector3.down * (CraftingModels.HeightOf(visual) * 0.5f);

        CauldronItem item = root.AddComponent<CauldronItem>();
        item.Init(key, this, FreePlace(), pivot, CreateAura(root), itemSize);
        root.transform.localPosition = PlaceOf(item.Place);
        items.Add(item);
        return item;
    }

    private void Remove(CauldronItem item)
    {
        items.Remove(item);
        item.gameObject.SetActive(false);
        Destroy(item.gameObject);
    }

    private int FreePlace()
    {
        for (int place = 0; ; place++)
        {
            if (!items.Exists(item => item.Place == place)) return place;
        }
    }

    // Una partida vieja puede traer más ingredientes que lugares: los de más van arriba
    private Vector3 PlaceOf(int place) =>
        Places[place % Places.Length] + Vector3.up * (place / Places.Length * itemSize);

    private SpriteRenderer CreateAura(GameObject parent)
    {
        if (auraSprite == null) CreateAuraSprite();

        SpriteRenderer aura = new GameObject("Resplandor").AddComponent<SpriteRenderer>();
        aura.transform.SetParent(parent.transform, false);
        aura.transform.localScale = Vector3.one * auraSize;
        aura.sprite = auraSprite;
        aura.color = auraColor;
        return aura;
    }

    private void CreateAuraSprite()
    {
        auraTexture = new Texture2D(AuraPixels, AuraPixels, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };

        Color[] pixels = new Color[AuraPixels * AuraPixels];
        Vector2 center = Vector2.one * ((AuraPixels - 1) * 0.5f);

        for (int i = 0; i < pixels.Length; i++)
        {
            float distance = Vector2.Distance(new Vector2(i % AuraPixels, i / AuraPixels), center) / center.x;
            pixels[i] = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, 1f - distance));
        }

        auraTexture.SetPixels(pixels);
        auraTexture.Apply(false, true);

        // Un píxel por unidad dividido por el tamaño: el sprite mide 1
        auraSprite = Sprite.Create(auraTexture, new Rect(0, 0, AuraPixels, AuraPixels), Vector2.one * 0.5f, AuraPixels);
    }

    private void Update()
    {
        Camera view = Camera.main;

        for (int i = 0; i < items.Count; i++)
        {
            CauldronItem item = items[i];
            if (view != null) item.FaceAura(view);
            if (IsSwallowing) continue;

            float time = Time.time * bobSpeed + item.Place * 1.7f;
            item.transform.localPosition = PlaceOf(item.Place) + Vector3.up * (Mathf.Sin(time) * bobHeight);
            item.transform.localScale = Vector3.one * item.Pulse();
            item.Visual.localRotation = Quaternion.Euler(0f, Mathf.Sin(time * 0.6f) * swayAngle, 0f);
            item.SetAura(1f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (contentRoot == null) return;

        Gizmos.color = Color.green;
        Gizmos.matrix = contentRoot.localToWorldMatrix;

        foreach (Vector3 place in Places)
            Gizmos.DrawWireSphere(place, itemSize * 0.5f);

        Gizmos.matrix = Matrix4x4.identity;
    }
}
