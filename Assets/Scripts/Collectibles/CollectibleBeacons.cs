using System.Collections.Generic;
using UnityEngine;

namespace Game.Collectibles
{
    // Lo que se puede recoger se hace notar al acercarse: un resplandor que respira detrás del ingrediente y
    // motas que suben de él. Crece a medida que el jugador se aproxima y se aviva cuando ya lo tiene al alcance.
    // Dibuja sobre cualquier Collectible disponible, sin tocar sus materiales ni prefabs.
    [DefaultExecutionOrder(950)]
    public class CollectibleBeacons : MonoBehaviour
    {
        [Header("Alcance")]
        [Tooltip("Desde esta distancia empieza a notarse")]
        [SerializeField, Min(0f)] private float farDistance = 45f;
        [Tooltip("Desde esta distancia o menos se ve con toda su fuerza")]
        [SerializeField, Min(0f)] private float nearDistance = 14f;
        [Tooltip("Cuando ya se puede recoger, se aviva")]
        [SerializeField, Min(0f)] private float reachDistance = 2.4f;
        [SerializeField, Min(0.1f)] private float fadeSpeed = 2.2f;
        [SerializeField, Min(1)] private int maxBeacons = 90;

        [Header("Resplandor")]
        [Tooltip("Color de los ítems que no tienen ícono")]
        [SerializeField] private Color haloColor = new Color(1f, 0.88f, 0.5f, 1f);
        [SerializeField, Range(0f, 1f)] private float haloAlpha = 0.13f;
        [Tooltip("Cuánto se aclara el color del ítem hacia el blanco, para que se lea como luz")]
        [SerializeField, Range(0f, 1f)] private float whiten = 0.12f;
        [Tooltip("Saturación mínima del color: evita que los ítems opacos queden grises")]
        [SerializeField, Range(0f, 1f)] private float minSaturation = 0.5f;
        [Tooltip("Diámetro del resplandor respecto del tamaño del ingrediente")]
        [SerializeField, Min(0f)] private float haloScale = 2f;
        [SerializeField, Min(0f)] private float pulseSpeed = 2.6f;
        [Tooltip("Cuánto se aviva al tenerlo al alcance")]
        [SerializeField, Min(0f)] private float reachBoost = 0.25f;
        [Tooltip("Cuánto crece por cada metro de distancia, para que de lejos no sea un punto")]
        [SerializeField, Min(0f)] private float distanceGrowth = 0.02f;
        [Tooltip("Tamaño mínimo y máximo que se toma del ingrediente")]
        [SerializeField] private Vector2 radiusRange = new Vector2(0.3f, 0.7f);

        [Header("Motas")]
        [Tooltip("Cuánto se aclaran las motas respecto del color del ítem")]
        [SerializeField, Range(0f, 1f)] private float moteWhiten = 0.35f;
        [Tooltip("Cuántas nacen por segundo con todo el brillo")]
        [SerializeField, Min(0f)] private float moteRate = 2f;
        [SerializeField, Min(0f)] private float moteSize = 0.09f;
        [SerializeField] private Vector2 moteLife = new Vector2(1.2f, 2f);
        [SerializeField, Min(0f)] private float moteRise = 0.45f;
        [SerializeField, Min(1)] private int maxMotes = 360;

        private const int Pixels = 64;

        private static readonly List<Collectible> all = new List<Collectible>();
        private static CollectibleBeacons instance;

        private class Beacon
        {
            public SpriteRenderer Halo;
            public Color Tint;
            public readonly List<Renderer> Renderers = new List<Renderer>();
            public float Level;
            public float Phase;
            public float MotePending;
            public bool Stale = true;
        }

        private class Mote
        {
            public SpriteRenderer Sprite;
            public Vector3 Velocity;
            public float Size;
            public float Life;
            public float Age;
            public Color Color;
        }

        private readonly Dictionary<ItemData, Color> tints = new Dictionary<ItemData, Color>();
        private readonly Dictionary<Collectible, Beacon> beacons = new Dictionary<Collectible, Beacon>();
        private readonly List<Mote> motes = new List<Mote>();
        private readonly Stack<SpriteRenderer> haloPool = new Stack<SpriteRenderer>();
        private readonly Stack<SpriteRenderer> motePool = new Stack<SpriteRenderer>();
        private Texture2D texture;
        private Sprite circle;
        private Sprite star;
        private Transform holder;
        private Transform player;
        private Camera view;
        private float nextPlayerSearch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all.Clear();
            instance = null;
        }

        public static void Register(Collectible collectible)
        {
            if (collectible == null || all.Contains(collectible)) return;
            all.Add(collectible);

            if (instance == null)
                new GameObject("Resplandor de recolectables").AddComponent<CollectibleBeacons>();
        }

        public static void Unregister(Collectible collectible)
        {
            all.Remove(collectible);
            if (instance != null) instance.Release(collectible);
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            BuildAssets();
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
            if (holder != null) Destroy(holder.gameObject);
            if (circle != null) Destroy(circle);
            if (texture != null) Destroy(texture);
            if (star != null)
            {
                Destroy(star.texture);
                Destroy(star);
            }
        }

        private void LateUpdate()
        {
            if (instance != this) return;

            float deltaTime = Time.deltaTime;
            float night = GameProgressManager.Instance != null ? 1f - GameProgressManager.Instance.NightProgress : 1f;

            if (view == null) view = Camera.main;
            if (player == null && Time.unscaledTime >= nextPlayerSearch)
            {
                nextPlayerSearch = Time.unscaledTime + 1f;
                PlayerCollector found = FindFirstObjectByType<PlayerCollector>();
                if (found != null) player = found.transform;
            }

            Transform origin = player != null ? player : view != null ? view.transform : null;

            if (origin != null)
                UpdateBeacons(origin.position, night, deltaTime);

            UpdateMotes(deltaTime);
        }

        private void UpdateBeacons(Vector3 viewer, float night, float deltaTime)
        {
            float farSqr = farDistance * farDistance;

            for (int i = 0; i < all.Count; i++)
            {
                Collectible collectible = all[i];
                if (collectible == null) continue;

                float distance = 0f;
                bool wanted = night > 0f && collectible.IsAvailable;
                if (wanted)
                {
                    Vector3 offset = collectible.transform.position - viewer;
                    wanted = offset.sqrMagnitude < farSqr;
                    if (wanted) distance = offset.magnitude;
                }

                beacons.TryGetValue(collectible, out Beacon beacon);

                if (beacon == null)
                {
                    if (!wanted || beacons.Count >= maxBeacons) continue;
                    beacon = Create(collectible);
                }

                float near = 1f - Mathf.InverseLerp(nearDistance, farDistance, distance);
                float target = wanted ? Mathf.SmoothStep(0f, 1f, near) * night : 0f;
                beacon.Level = Mathf.MoveTowards(beacon.Level, target, fadeSpeed * deltaTime);

                if (beacon.Level <= 0f && !wanted)
                {
                    Release(collectible);
                    continue;
                }

                float reach = wanted ? 1f - Mathf.InverseLerp(reachDistance, reachDistance + 1.5f, distance) : 0f;
                Draw(collectible, beacon, reach, distance, deltaTime);
            }
        }

        private void Draw(Collectible collectible, Beacon beacon, float reach, float distance, float deltaTime)
        {
            if (!TryGetBounds(collectible, beacon, out Bounds bounds))
            {
                beacon.Halo.enabled = false;
                return;
            }

            float radius = Mathf.Clamp(bounds.extents.magnitude, radiusRange.x, radiusRange.y);
            float boost = 1f + reachBoost * reach;
            float growth = 1f + distance * distanceGrowth;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed * (1f + 0.5f * reach) + beacon.Phase);
            float level = beacon.Level;

            Vector3 center = bounds.center;
            Vector3 viewPosition = view != null ? view.transform.position : center + Vector3.up;

            // Un poco hacia la cámara: así no se hunde en el suelo ni en el propio ingrediente
            Vector3 toView = (viewPosition - center).normalized;
            Transform halo = beacon.Halo.transform;
            halo.position = center + toView * (radius * 0.5f);
            halo.localScale = Vector3.one * (radius * haloScale * growth * (0.6f + 0.4f * level) * (0.88f + 0.24f * pulse));
            if (view != null) halo.rotation = view.transform.rotation;

            Color color = beacon.Tint;
            color.a = Mathf.Clamp01(haloAlpha * level * (0.72f + 0.28f * pulse) * boost);
            beacon.Halo.color = color;
            beacon.Halo.enabled = true;

            // Motas que se desprenden y suben
            beacon.MotePending += moteRate * level * boost * deltaTime;
            while (beacon.MotePending >= 1f)
            {
                beacon.MotePending -= 1f;

                Vector3 spread = Random.insideUnitSphere * radius;
                Vector3 start = center + new Vector3(spread.x, -Mathf.Abs(spread.y) * 0.5f, spread.z);
                Vector3 drift = new Vector3(Random.Range(-0.12f, 0.12f), moteRise * Random.Range(0.7f, 1.3f), Random.Range(-0.12f, 0.12f));
                AddMote(start, drift, moteSize * (1f + (growth - 1f) * 0.5f) * Random.Range(0.6f, 1.2f), Random.Range(moteLife.x, moteLife.y),
                    Color.Lerp(beacon.Tint, Color.white, moteWhiten));
            }
        }

        private static bool TryGetBounds(Collectible collectible, Beacon beacon, out Bounds bounds)
        {
            bounds = default;

            if (beacon.Stale)
            {
                beacon.Renderers.Clear();
                collectible.GetComponentsInChildren(beacon.Renderers);
                beacon.Stale = false;
            }

            bool found = false;
            for (int i = 0; i < beacon.Renderers.Count; i++)
            {
                Renderer part = beacon.Renderers[i];

                // El modelo se cambió (variante, día y noche): hay que volver a buscarlo
                if (part == null)
                {
                    beacon.Stale = true;
                    continue;
                }

                if (!part.enabled || part is ParticleSystemRenderer) continue;

                if (found) bounds.Encapsulate(part.bounds);
                else bounds = part.bounds;
                found = true;
            }

            if (!found)
            {
                bounds = new Bounds(collectible.transform.position + Vector3.up * 0.3f, Vector3.one * 0.4f);
                found = true;
            }

            return found;
        }

        private Beacon Create(Collectible collectible)
        {
            SpriteRenderer halo = haloPool.Count > 0 ? haloPool.Pop() : CreateSprite("Resplandor", circle);
            halo.gameObject.SetActive(true);
            halo.enabled = false;

            Beacon beacon = new Beacon { Halo = halo, Tint = collectible.TryGetBeaconTint(out Color own) ? own : TintOf(collectible.Item), Phase = Random.value * Mathf.PI * 2f };
            beacons[collectible] = beacon;
            return beacon;
        }

        // El color del ítem sale de su ícono, así cada hongo y flor se reconoce por su luz
        private Color TintOf(ItemData item)
        {
            if (item == null) return haloColor;
            if (tints.TryGetValue(item, out Color known)) return known;

            Color tint = haloColor;
            Sprite icon = item.GetIcon(ItemState.Raw);
            if (icon != null && TryAverageColor(icon, out Color average))
            {
                Color.RGBToHSV(average, out float hue, out float saturation, out _);

                // Lo casi blanco se queda blanco; el resto se aviva para que se lea como luz
                if (saturation > 0.12f) saturation = Mathf.Max(saturation, minSaturation);
                tint = Color.HSVToRGB(hue, saturation, 1f);
                tint = Color.Lerp(tint, Color.white, whiten);
            }

            tint.a = 1f;
            tints[item] = tint;
            return tint;
        }

        // Promedio del color del ícono, dando más peso a lo vistoso que al fondo
        private static bool TryAverageColor(Sprite icon, out Color average)
        {
            average = Color.white;

            Texture source = icon.texture;
            if (source == null) return false;

            const int side = 16;
            Rect rect = icon.textureRect;
            RenderTexture target = RenderTexture.GetTemporary(side, side, 0, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            Texture2D readable = new Texture2D(side, side, TextureFormat.RGBA32, false);

            Graphics.Blit(source, target,
                new Vector2(rect.width / source.width, rect.height / source.height),
                new Vector2(rect.x / source.width, rect.y / source.height));

            RenderTexture.active = target;
            readable.ReadPixels(new Rect(0, 0, side, side), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);

            Color[] pixels = readable.GetPixels();
            Destroy(readable);

            Vector3 sum = Vector3.zero;
            float weights = 0f;
            Vector3 plainSum = Vector3.zero;
            float plainWeights = 0f;

            foreach (Color pixel in pixels)
            {
                if (pixel.a < 0.5f) continue;

                Color.RGBToHSV(pixel, out _, out float saturation, out float value);
                float weight = saturation * saturation * value;
                sum += new Vector3(pixel.r, pixel.g, pixel.b) * weight;
                weights += weight;

                plainSum += new Vector3(pixel.r, pixel.g, pixel.b) * value;
                plainWeights += value;
            }

            // Sin nada con color (una flor blanca): vale el promedio de lo claro
            Vector3 result;
            if (weights > 0.05f) result = sum / weights;
            else if (plainWeights > 0.01f) result = plainSum / plainWeights;
            else return false;

            average = new Color(result.x, result.y, result.z, 1f);
            return true;
        }

        private void Release(Collectible collectible)
        {
            if (collectible == null || !beacons.TryGetValue(collectible, out Beacon beacon)) return;

            beacons.Remove(collectible);
            if (beacon.Halo == null) return;

            beacon.Halo.gameObject.SetActive(false);
            haloPool.Push(beacon.Halo);
        }

        private void UpdateMotes(float deltaTime)
        {
            for (int i = motes.Count - 1; i >= 0; i--)
            {
                Mote mote = motes[i];
                mote.Age += deltaTime;

                if (mote.Age >= mote.Life)
                {
                    RecycleMote(i);
                    continue;
                }

                float progress = mote.Age / mote.Life;
                Transform body = mote.Sprite.transform;
                body.position += mote.Velocity * deltaTime;
                body.localScale = Vector3.one * (mote.Size * (1f - progress * 0.5f));
                if (view != null) body.rotation = view.transform.rotation;

                // Aparece, titila y se apaga
                Color color = mote.Color;
                color.a *= Mathf.Sin(progress * Mathf.PI) * (0.7f + 0.3f * Mathf.Sin(mote.Age * 14f + i));
                mote.Sprite.color = color;
            }
        }

        private void AddMote(Vector3 position, Vector3 velocity, float size, float life, Color color)
        {
            if (motes.Count >= maxMotes) RecycleMote(0);

            SpriteRenderer sprite = motePool.Count > 0 ? motePool.Pop() : CreateSprite("Mota", star);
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

        private void RecycleMote(int index)
        {
            SpriteRenderer sprite = motes[index].Sprite;
            motes.RemoveAt(index);
            if (sprite == null) return;

            sprite.gameObject.SetActive(false);
            motePool.Push(sprite);
        }

        private SpriteRenderer CreateSprite(string spriteName, Sprite image)
        {
            SpriteRenderer sprite = new GameObject(spriteName).AddComponent<SpriteRenderer>();
            sprite.transform.SetParent(holder, false);
            sprite.sprite = image;
            return sprite;
        }

        private void BuildAssets()
        {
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
            star = MagicSparks.CreateStarSprite();

            // Sueltas en la escena: las motas quedan atrás cuando el jugador se mueve
            holder = new GameObject("Luces de recolectables").transform;
        }
    }
}
