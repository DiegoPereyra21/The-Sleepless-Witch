using System.Collections.Generic;
using UnityEngine;

// La magia que sostiene al canasto: un halo debajo, motas que se desprenden y chispazos al guardar o tirar algo
[DefaultExecutionOrder(950)] // después de que el canasto se movió
public class BasketSparkles : MonoBehaviour
{
    [Tooltip("Dónde nace la magia: debajo del canasto")]
    [SerializeField] private Transform source;
    [Tooltip("Medio ancho y medio fondo de la zona donde nacen las motas, en unidades de ese punto")]
    [SerializeField] private Vector2 spread = new Vector2(1.2f, 0.8f);

    [Header("Colores")]
    [SerializeField] private Color gold = new Color(1f, 0.84f, 0.45f, 0.9f);
    [SerializeField] private Color violet = new Color(0.74f, 0.55f, 1f, 0.85f);

    [Header("Motas")]
    [Tooltip("Cuántas nacen por segundo")]
    [SerializeField, Min(0f)] private float rate = 9f;
    [Tooltip("Tamaño respecto del largo del canasto")]
    [SerializeField, Min(0f)] private float moteSize = 0.09f;
    [SerializeField, Min(0.1f)] private float moteLife = 1.4f;

    [Header("Resplandor de lo que vuela")]
    [Tooltip("Tamaño respecto del largo del canasto")]
    [SerializeField, Min(0f)] private float auraSize = 0.75f;
    [SerializeField, Range(0f, 1f)] private float auraAlpha = 0.4f;

    [Header("Halo")]
    [Tooltip("Tamaño respecto del largo del canasto. En 0 no hay halo")]
    [SerializeField, Min(0f)] private float haloSize = 1.35f;
    [SerializeField, Range(0f, 1f)] private float haloAlpha = 0.28f;

    private const int Pixels = 64;
    private const int MaxMotes = 90;

    private class Mote
    {
        public SpriteRenderer Sprite;
        public Vector3 Velocity;
        public float Size;
        public float Life;
        public float Age;
        public Color Color;
    }

    private readonly List<Mote> motes = new List<Mote>();
    private readonly Stack<SpriteRenderer> pool = new Stack<SpriteRenderer>();
    private Texture2D texture;
    private Sprite circle;
    private SpriteRenderer halo;
    private Transform holder;
    private float pending;

    // Largo del canasto en el mundo
    private float Scale => source.lossyScale.x * spread.x * 2f;

    private void OnEnable()
    {
        EnsureAssets();
        holder.gameObject.SetActive(true);
    }

    private void OnDisable()
    {
        for (int i = motes.Count - 1; i >= 0; i--) Recycle(i);

        pending = 0f;
        if (holder != null) holder.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (holder != null) Destroy(holder.gameObject);
        if (circle != null) Destroy(circle);
        if (texture != null) Destroy(texture);
    }

    // Un chispazo en un punto del mundo
    public void Burst(Vector3 position, int count)
    {
        if (!isActiveAndEnabled) return;

        float scale = Scale;

        for (int i = 0; i < count; i++)
        {
            Vector3 direction = Random.onUnitSphere;
            direction.y = Mathf.Abs(direction.y);
            Add(position, direction * (scale * Random.Range(0.25f, 0.6f)),
                scale * moteSize * Random.Range(0.8f, 1.5f), Random.Range(0.4f, 0.8f));
        }
    }

    // La estela de lo que va volando: un resplandor que lo envuelve, para verlo de noche, y una mota que queda atrás
    public void Trail(Vector3 position)
    {
        if (!isActiveAndEnabled) return;

        float scale = Scale;
        Color glow = gold;
        glow.a = auraAlpha;
        Add(position, Vector3.zero, scale * auraSize, 0.14f, glow);
        Add(position + Random.insideUnitSphere * (scale * 0.04f), Vector3.down * (scale * 0.08f),
            scale * moteSize * Random.Range(1.5f, 2.6f), Random.Range(0.45f, 0.75f));
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        float scale = Scale;

        pending += rate * deltaTime;
        while (pending >= 1f)
        {
            pending -= 1f;
            Vector3 point = source.TransformPoint(Random.Range(-spread.x, spread.x), 0f, Random.Range(-spread.y, spread.y));
            Add(point, Vector3.down * (scale * Random.Range(0.08f, 0.22f)),
                scale * moteSize * Random.Range(0.5f, 1f), moteLife * Random.Range(0.7f, 1.2f));
        }

        Camera view = Camera.main;

        halo.enabled = haloSize > 0f;
        if (halo.enabled)
        {
            float pulse = 0.85f + Mathf.Sin(Time.time * 2.3f) * 0.15f;
            Color color = violet;
            color.a = haloAlpha * pulse;
            halo.color = color;
            halo.transform.SetPositionAndRotation(source.position, source.rotation * Quaternion.Euler(90f, 0f, 0f));
            halo.transform.localScale = Vector3.one * (scale * haloSize * pulse);
        }

        for (int i = motes.Count - 1; i >= 0; i--)
        {
            Mote mote = motes[i];
            mote.Age += deltaTime;

            if (mote.Age >= mote.Life)
            {
                Recycle(i);
                continue;
            }

            float progress = mote.Age / mote.Life;
            mote.Velocity *= Mathf.Exp(-2f * deltaTime);

            Transform body = mote.Sprite.transform;
            body.position += mote.Velocity * deltaTime;
            body.localScale = Vector3.one * (mote.Size * (1f - progress * 0.6f));
            if (view != null) body.rotation = view.transform.rotation;

            // Aparece, titila y se apaga
            Color color = mote.Color;
            color.a *= Mathf.Sin(progress * Mathf.PI) * (0.75f + 0.25f * Mathf.Sin(mote.Age * 17f + i));
            mote.Sprite.color = color;
        }
    }

    private void Add(Vector3 position, Vector3 velocity, float size, float life) =>
        Add(position, velocity, size, life, Random.value < 0.6f ? gold : violet);

    private void Add(Vector3 position, Vector3 velocity, float size, float life, Color color)
    {
        if (motes.Count >= MaxMotes) Recycle(0);

        SpriteRenderer sprite = pool.Count > 0 ? pool.Pop() : CreateSprite("Mota");
        sprite.gameObject.SetActive(true);
        sprite.transform.position = position;
        sprite.transform.localScale = Vector3.zero;

        motes.Add(new Mote
        {
            Sprite = sprite,
            Velocity = velocity,
            Size = size,
            Life = life,
            Color = color
        });
    }

    private void Recycle(int index)
    {
        SpriteRenderer sprite = motes[index].Sprite;
        motes.RemoveAt(index);
        if (sprite == null) return;

        sprite.gameObject.SetActive(false);
        pool.Push(sprite);
    }

    private SpriteRenderer CreateSprite(string name)
    {
        SpriteRenderer sprite = new GameObject(name).AddComponent<SpriteRenderer>();
        sprite.transform.SetParent(holder, false);
        sprite.sprite = circle;
        return sprite;
    }

    private void EnsureAssets()
    {
        if (circle != null) return;

        texture = new Texture2D(Pixels, Pixels, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };

        Color[] colors = new Color[Pixels * Pixels];

        for (int y = 0; y < Pixels; y++)
        {
            for (int x = 0; x < Pixels; x++)
            {
                Vector2 point = new Vector2(x, y) / (Pixels - 1);
                float fade = Mathf.Clamp01(1f - Vector2.Distance(point, Vector2.one * 0.5f) * 2f);
                colors[y * Pixels + x] = new Color(1f, 1f, 1f, fade * fade);
            }
        }

        texture.SetPixels(colors);
        texture.Apply(false, true);
        circle = Sprite.Create(texture, new Rect(0, 0, Pixels, Pixels), Vector2.one * 0.5f, Pixels);

        // Sueltas en la escena: las motas quedan atrás cuando el canasto avanza
        holder = new GameObject("MagiaCanasto").transform;
        halo = CreateSprite("Halo");
    }
}
