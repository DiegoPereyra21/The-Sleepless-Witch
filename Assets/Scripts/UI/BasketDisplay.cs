using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Administra el canasto: abrirlo, tirar cosas y acomodar cada ingrediente en su lugar.
// Los iguales forman un montoncito propio, según su forma: los largos van acostados en un haz,
// los demás en racimo. No hay física, cada uno tiene un sitio fijo.
[DefaultExecutionOrder(920)] // después de que el canasto se movió
public class BasketDisplay : MonoBehaviour
{
    [SerializeField] private PlayerInput playerInput;
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private PlayerInventory inventory;
    [Tooltip("Capa de los ítems del canasto. Los modelos se pasan a esta capa al aparecer.")]
    [SerializeField] private LayerMask basketItemLayer;
    //para activar desactivar segun si esta dentro o fuera de la casa
    [SerializeField] private GameObject basketRoot;
    [SerializeField] private FloatingBasket basket;
    [SerializeField] private BasketSparkles sparkles;
    [Tooltip("Centro del fondo del canasto. Los lugares se miden desde acá: X a lo largo, Z hacia atrás")]
    [SerializeField] private Transform contents;

    [Header("Lugares")]
    [Tooltip("Espacio útil adentro: largo (X) y fondo (Z), en unidades de Contents")]
    [SerializeField] private Vector2 area = new Vector2(2.62f, 1.62f);
    [SerializeField, Min(1)] private int columns = 6;
    [SerializeField, Min(1)] private int rows = 4;
    [Tooltip("Cuánto más alta queda cada fila hacia atrás, para que se vean todas")]
    [SerializeField, Min(0f)] private float rowStep = 0.15f;
    [Tooltip("Cuánto de su lugar ocupa cada ingrediente")]
    [SerializeField, Range(0.3f, 1.4f)] private float fill = 1.12f;
    [Tooltip("Alto máximo de un ingrediente")]
    [SerializeField, Min(0.05f)] private float maxItemHeight = 0.55f;

    [Header("Movimiento")]
    [Tooltip("Segundos que tarda un ingrediente en volar hasta su lugar")]
    [SerializeField, Min(0.05f)] private float flightTime = 1.2f;
    [Tooltip("Altura del arco, en unidades de mundo")]
    [SerializeField, Min(0f)] private float flightArc = 6f;
    [Tooltip("Cuánto se abre el arco hacia la derecha de Faunita, para que ella no lo tape")]
    [SerializeField, Min(0f)] private float flightBow = 5f;
    [Tooltip("Cuánto más grande se ve mientras viaja, parecido a como estaba en el mundo")]
    [SerializeField, Min(1f)] private float flightScale = 4.5f;
    [Tooltip("Segundos entre uno y otro cuando llegan varios juntos")]
    [SerializeField, Min(0f)] private float flightGap = 0.15f;
    [Tooltip("Segundos que tarda en correrse a otro lugar")]
    [SerializeField, Min(0.01f)] private float rearrangeTime = 0.25f;
    [Tooltip("Cuánto se levanta el que se señala con el mouse")]
    [SerializeField, Min(0f)] private float hoverLift = 0.18f;
    [Tooltip("Grados que se recuestan hacia atrás al abrirlo, para verlos más de frente")]
    [SerializeField, Range(0f, 45f)] private float openLean = 22f;

    private const float LandingTime = 0.35f;
    private const float LeavingTime = 0.55f;
    private const float ClickableBlend = 0.8f; // antes de esto todavía está viajando

    private class Stored
    {
        public ItemData Item;
        public Transform Holder;
        public Vector3 From;      // de dónde sale volando, en el mundo
        public float Delay;
        public float Flight;      // 0 sale, 1 llegó
        public float Landing;     // segundos que le quedan de rebote
        public float Lift;
        public float TrailTimer;
        public Vector3 Position;  // lugar actual dentro del canasto, sin el levantado
        public Vector3 Velocity;
        public Vector3 Size;      // medidas ya ajustadas al canasto
        public float Yaw;         // giro que le toca en su montoncito
        public float YawNow;
        public float YawVelocity;
        public float Shrink = 1f; // se achica si no entran todos
        public float ShrinkNow = 1f;
    }

    private class Cluster
    {
        public readonly List<Vector3> Offsets = new List<Vector3>(); // x, altura, z
        public readonly List<float> Yaws = new List<float>();
        public float Width;
        public float Depth;
    }

    private class Leaving
    {
        public Transform Holder;
        public Vector3 Start;
        public float Age;
    }

    private readonly List<Stored> stored = new List<Stored>(); // los iguales siempre seguidos
    private readonly List<Leaving> leaving = new List<Leaving>();
    private readonly List<Vector3> places = new List<Vector3>();
    private Stored hovered;
    private bool isAvailable;

    public event System.Action OnOpened;
    public event System.Action OnClosed;

    private InputAction toggleAction;
    private bool isOpen;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        toggleAction = playerInput.actions["Inventory"];
    }

    private void OnEnable() => toggleAction.performed += OnToggle;
    private void OnDisable() => toggleAction.performed -= OnToggle;

    private void Update()
    {
        hovered = null;
        if (!isOpen || Time.timeScale <= 0f) return;

        // La pausa vuelve a trabar el mouse al cerrarse
        if (Cursor.lockState != CursorLockMode.None) SetCursorLocked(false);

        if (basket.ViewBlend < ClickableBlend || Mouse.current == null || Camera.main == null) return;

        hovered = FindUnderPointer(Mouse.current.position.ReadValue());

        if (hovered != null && Mouse.current.leftButton.wasPressedThisFrame)
            TryRemove(hovered);
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;
        if (deltaTime <= 0f) return;

        for (int i = 0; i < stored.Count; i++)
        {
            Stored entry = stored[i];

            if (entry.Flight < 1f) Fly(entry, places[i], deltaTime);
            else Rest(entry, places[i], deltaTime);
        }

        for (int i = leaving.Count - 1; i >= 0; i--)
        {
            Leaving entry = leaving[i];
            entry.Age += deltaTime;
            float progress = Mathf.Clamp01(entry.Age / LeavingTime);

            entry.Holder.localPosition = entry.Start + Vector3.up * (Mathf.SmoothStep(0f, 1f, progress) * 1.2f);
            entry.Holder.localRotation = Quaternion.Euler(0f, progress * 240f, 0f);
            entry.Holder.localScale = Vector3.one * (1f - progress * progress);

            if (progress < 1f) continue;

            sparkles.Burst(entry.Holder.position, 10);
            Destroy(entry.Holder.gameObject);
            leaving.RemoveAt(i);
        }
    }

    private void Fly(Stored entry, Vector3 place, float deltaTime)
    {
        if (entry.Delay > 0f)
        {
            entry.Delay -= deltaTime;
            if (entry.Delay > 0f) return;

            entry.Holder.gameObject.SetActive(true);
            sparkles.Burst(entry.From, 8);
        }

        entry.Flight = Mathf.Min(1f, entry.Flight + deltaTime / flightTime);
        float progress = Mathf.SmoothStep(0f, 1f, entry.Flight);

        // Arco desde donde estaba hasta su lugar, aunque el canasto se siga moviendo
        Vector3 target = contents.TransformPoint(place);
        Vector3 control = Vector3.Lerp(entry.From, target, 0.5f)
            + Vector3.up * flightArc + playerMovement.transform.right * flightBow;
        Vector3 first = Vector3.Lerp(entry.From, control, progress);
        Vector3 second = Vector3.Lerp(control, target, progress);

        entry.Holder.position = Vector3.Lerp(first, second, progress);
        entry.Holder.localRotation = Quaternion.Euler(0f, (1f - progress) * 360f + entry.Yaw, 0f);
        // Viaja grande, para que se lo vea, y se achica recién al llegar
        entry.Holder.localScale = Vector3.one * Mathf.Lerp(flightScale, entry.Shrink, progress * progress);

        entry.TrailTimer -= deltaTime;
        if (entry.TrailTimer <= 0f)
        {
            entry.TrailTimer = 0.04f;
            sparkles.Trail(entry.Holder.position);
        }

        if (entry.Flight < 1f) return;

        entry.Position = place;
        entry.Velocity = Vector3.zero;
        entry.Landing = LandingTime;
        entry.Holder.localPosition = place;
        entry.YawNow = entry.Yaw;
        entry.YawVelocity = 0f;
        entry.ShrinkNow = entry.Shrink;
        entry.Holder.localRotation = Quaternion.Euler(0f, entry.Yaw, 0f);
        sparkles.Burst(entry.Holder.position, 6);
    }

    private void Rest(Stored entry, Vector3 place, float deltaTime)
    {
        entry.Position = Vector3.SmoothDamp(entry.Position, place, ref entry.Velocity, rearrangeTime);
        entry.Lift = Mathf.MoveTowards(entry.Lift, entry == hovered ? hoverLift : 0f, deltaTime * 1.5f);

        // Al cambiar de lugar pasa flotando por encima de los demás
        Vector3 pending = place - entry.Position;
        pending.y = 0f;
        float hop = Mathf.Min(pending.magnitude, 0.5f) * 0.8f;

        entry.Holder.localPosition = entry.Position + Vector3.up * (hop + entry.Lift);
        entry.YawNow = Mathf.SmoothDampAngle(entry.YawNow, entry.Yaw, ref entry.YawVelocity, rearrangeTime);
        entry.Holder.localRotation = Quaternion.Euler(openLean * basket.ViewBlend, 0f, 0f)
            * Quaternion.Euler(0f, entry.YawNow, 0f);

        // Rebote al caer: se aplasta y se recupera
        entry.Landing = Mathf.Max(0f, entry.Landing - deltaTime);
        float bounce = entry.Landing / LandingTime;
        float squash = Mathf.Sin(bounce * Mathf.PI * 2f) * 0.22f * bounce;
        entry.ShrinkNow = Mathf.MoveTowards(entry.ShrinkNow, entry.Shrink, deltaTime * 0.8f);
        entry.Holder.localScale = new Vector3(1f + squash * 0.6f, 1f - squash, 1f + squash * 0.6f) * entry.ShrinkNow;
    }

    private Stored FindUnderPointer(Vector2 screenPosition)
    {
        Ray ray = Camera.main.ScreenPointToRay(screenPosition);

        if (!Physics.Raycast(ray, out RaycastHit hit, 100f, basketItemLayer, QueryTriggerInteraction.Collide)) return null;

        ItemVisual visual = hit.collider.GetComponentInParent<ItemVisual>();
        if (visual == null || visual.Owner != this) return null;

        return stored.Find(entry => entry.Flight >= 1f && entry.Holder == visual.transform.parent);
    }

    private void TryRemove(Stored entry)
    {
        if (entry.Item.IsKeyItem)
        {
            DialogueUI.Instance.ShowMessage("Ofelia", "Necesito hacer la poción con esto, no puedo tirarlo.");
            return;
        }

        if (!inventory.TryRemove(entry.Item)) return;

        stored.Remove(entry);
        Arrange();

        // Ya no se puede volver a señalar mientras se va
        foreach (Collider collider in entry.Holder.GetComponentsInChildren<Collider>())
            collider.enabled = false;

        sparkles.Burst(entry.Holder.position, 6);
        leaving.Add(new Leaving { Holder = entry.Holder, Start = entry.Holder.localPosition });
    }

    private void OnToggle(InputAction.CallbackContext ctx)
    {
        if (!isAvailable || Time.timeScale <= 0f) return;

        if (isOpen)
        {
            Close();
            return;
        }

        if (playerMovement.IsPickupInProgress || playerMovement.IsAutoWalking || !playerMovement.IsFollowView) return;

        isOpen = true;
        playerMovement.SetFrozen(true);
        SetCursorLocked(false);
        basket.SetViewing(true);
        OnOpened?.Invoke();
    }

    private void Close()
    {
        isOpen = false;
        playerMovement.SetFrozen(false);
        SetCursorLocked(true);
        basket.SetViewing(false);
        OnClosed?.Invoke();
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    public void SetAvailable(bool available)
    {
        isAvailable = available;

        if (!available && isOpen) Close();

        basketRoot.SetActive(available);
    }

    // Manda volando un ingrediente desde un punto del mundo hasta su lugar en el canasto.
    // Usa el modelo crudo del ítem, ajustado para que entre en su lugar.
    public void Drop(ItemData item, Vector3 from)
    {
        if (item == null) return;

        GameObject model = item.GetModel(ItemState.Raw);
        if (model == null)
        {
            Debug.LogWarning($"BasketDisplay: '{item.name}' no tiene modelo crudo.", this);
            return;
        }

        int waiting = 0;
        int index = stored.Count;

        for (int i = 0; i < stored.Count; i++)
        {
            if (stored[i].Flight <= 0f) waiting++;
            if (stored[i].Item == item) index = i + 1; // junto a los iguales
        }

        Transform holder = CreateVisual(item, model, out Vector3 size);

        Stored entry = new Stored
        {
            Item = item,
            Holder = holder,
            Size = size,
            From = from,
            Delay = 0.001f + waiting * flightGap
        };

        stored.Insert(index, entry);
        Arrange();
    }

    // El objeto contenedor tiene el origen en la base del modelo, así se apoya y rebota bien
    private Transform CreateVisual(ItemData item, GameObject model, out Vector3 size)
    {
        Transform holder = new GameObject(item.name).transform;

        Quaternion rotation = Quaternion.Euler(item.BasketRotation) * model.transform.rotation;
        GameObject go = Instantiate(model, Vector3.zero, rotation);
        go.transform.localScale = model.transform.localScale;

        // Quieto: sin física ni los colisionadores del modelo, que empujarían a Faunita
        foreach (Rigidbody body in go.GetComponentsInChildren<Rigidbody>())
        {
            body.isKinematic = true;
            Destroy(body);
        }

        foreach (Collider collider in go.GetComponentsInChildren<Collider>())
            collider.enabled = false;

        Bounds bounds = MeshBounds(go);

        // Caja para señalarlo con el mouse. Va en la raíz del modelo, donde la busca HoverOutline
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        FitBox(box, bounds);

        float cell = Mathf.Min(ColumnWidth, area.y / rows);
        float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
        float scale = Mathf.Min(cell * fill / Mathf.Max(footprint, 0.0001f),
            maxItemHeight / Mathf.Max(bounds.size.y, 0.0001f)) * item.BasketScale;

        Vector3 bottom = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        go.transform.SetParent(holder, false);
        go.transform.localPosition = -bottom * scale;
        go.transform.localScale = model.transform.localScale * scale;
        size = bounds.size * scale;

        SetLayerRecursively(holder.gameObject, GetLayerFromMask(basketItemLayer));
        go.AddComponent<ItemVisual>().Init(ItemKey.Raw(item), this);

        holder.SetParent(contents, false);
        holder.gameObject.SetActive(false); // aparece cuando le toca salir
        return holder;
    }

    private static Bounds MeshBounds(GameObject go)
    {
        Bounds bounds = new Bounds(go.transform.position, Vector3.zero);
        bool found = false;

        foreach (Renderer part in go.GetComponentsInChildren<Renderer>())
        {
            if (!(part is MeshRenderer || part is SkinnedMeshRenderer)) continue;

            if (found) bounds.Encapsulate(part.bounds);
            else bounds = part.bounds;
            found = true;
        }

        return bounds;
    }

    // Pasa la caja del mundo a las medidas propias del objeto
    private static void FitBox(BoxCollider box, Bounds world)
    {
        Bounds local = new Bounds(box.transform.InverseTransformPoint(world.center), Vector3.zero);

        for (int corner = 0; corner < 8; corner++)
        {
            Vector3 sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f, (corner & 4) == 0 ? -1f : 1f);
            local.Encapsulate(box.transform.InverseTransformPoint(world.center + Vector3.Scale(world.extents, sign)));
        }

        box.center = local.center;
        box.size = local.size;
    }

    // Calcula el lugar de cada ingrediente. Cada clase arma su montoncito y los montoncitos
    // se reparten en hileras de adelante hacia atrás, cada hilera centrada
    private void Arrange()
    {
        places.Clear();

        List<Cluster> clusters = new List<Cluster>();
        int start = 0;

        while (start < stored.Count)
        {
            int end = start + 1;
            while (end < stored.Count && stored[end].Item == stored[start].Item) end++;

            clusters.Add(BuildCluster(start, end));
            start = end;
        }

        // Hileras: se pasa a la siguiente cuando no entra otro montoncito al lado
        List<List<Cluster>> shelves = new List<List<Cluster>>();
        List<float> shelfWidth = new List<float>();
        List<float> shelfDepth = new List<float>();

        foreach (Cluster cluster in clusters)
        {
            int last = shelves.Count - 1;

            if (last < 0 || shelfWidth[last] + ClusterGap + cluster.Width > area.x)
            {
                shelves.Add(new List<Cluster>());
                shelfWidth.Add(0f);
                shelfDepth.Add(0f);
                last++;
            }

            if (shelves[last].Count > 0) shelfWidth[last] += ClusterGap;
            shelves[last].Add(cluster);
            shelfWidth[last] += cluster.Width;
            shelfDepth[last] = Mathf.Max(shelfDepth[last], cluster.Depth);
        }

        float totalDepth = ClusterGap * Mathf.Max(0, shelves.Count - 1);
        float widest = 0f;

        for (int i = 0; i < shelves.Count; i++)
        {
            totalDepth += shelfDepth[i];
            widest = Mathf.Max(widest, shelfWidth[i]);
        }

        // Si no entra, se achican y se acercan todos por igual
        float squeeze = Mathf.Min(1f, area.x / Mathf.Max(widest, 0.0001f), area.y / Mathf.Max(totalDepth, 0.0001f));
        float depthCursor = -totalDepth * 0.5f;
        int next = 0;

        for (int i = 0; i < shelves.Count; i++)
        {
            float cursor = -shelfWidth[i] * 0.5f;
            float rowCenter = depthCursor + shelfDepth[i] * 0.5f;

            foreach (Cluster cluster in shelves[i])
            {
                float centerX = cursor + cluster.Width * 0.5f;

                for (int k = 0; k < cluster.Offsets.Count; k++, next++)
                {
                    Vector3 offset = cluster.Offsets[k];
                    float x = (centerX + offset.x) * squeeze;
                    float z = (rowCenter + offset.z) * squeeze;
                    float row = z / (area.y / rows) + (rows - 1) * 0.5f;

                    places.Add(new Vector3(x, Mathf.Max(0f, row) * rowStep + offset.y, z));
                    stored[next].Yaw = cluster.Yaws[k];
                    stored[next].Shrink = squeeze;
                }

                cursor += cluster.Width + ClusterGap;
            }

            depthCursor += shelfDepth[i] + ClusterGap;
        }
    }

    private const float ClusterGap = 0.05f;

    // Montoncito de los ingredientes iguales stored[start..end), centrado en el origen
    private Cluster BuildCluster(int start, int end)
    {
        Cluster cluster = new Cluster();
        Stored sample = stored[start];
        int count = end - start;
        float sizeX = Mathf.Max(sample.Size.x, 0.02f);
        float sizeZ = Mathf.Max(sample.Size.z, 0.02f);

        bool longAlongX = sizeX >= sizeZ;
        float longSide = Mathf.Max(sizeX, sizeZ);
        float shortSide = Mathf.Min(sizeX, sizeZ);

        if (longSide > shortSide * 1.7f)
        {
            // Largos: acostados y parejos, como un ramo atado. Cada capa se apoya entre
            // los huecos de la de abajo
            float spacing = Mathf.Max(shortSide * 0.9f, 0.07f);
            float thickness = Mathf.Max(sample.Size.y * 0.75f, 0.03f);
            const int perLayer = 4;
            int placed = 0;

            for (int layer = 0; placed < count; layer++)
            {
                int inLayer = Mathf.Min(count - placed, layer % 2 == 0 ? perLayer : perLayer - 1);

                for (int i = 0; i < inLayer; i++, placed++)
                {
                    float across = (i - (inLayer - 1) * 0.5f) * spacing;
                    float along = (Hash(start + placed, sample.Item) - 0.5f) * longSide * 0.12f;
                    float yaw = (Hash(start + placed + 31, sample.Item) - 0.5f) * 12f;

                    cluster.Offsets.Add(longAlongX
                        ? new Vector3(along, layer * thickness, across)
                        : new Vector3(across, layer * thickness, along));
                    cluster.Yaws.Add(yaw);
                }
            }
        }
        else
        {
            // Redondos o parados: racimo apretado, el primero al medio y los demás alrededor
            float spacing = Mathf.Max(Mathf.Max(sizeX, sizeZ) * 0.82f, 0.08f);
            List<Vector2> spots = new List<Vector2>();

            for (int q = -3; q <= 3; q++)
            {
                for (int r = -3; r <= 3; r++)
                {
                    if (Mathf.Abs(q + r) > 3) continue;
                    spots.Add(new Vector2(q + r * 0.5f, r * 0.866f));
                }
            }

            spots.Sort((a, b) =>
            {
                int byRing = Mathf.RoundToInt(a.magnitude * 100f).CompareTo(Mathf.RoundToInt(b.magnitude * 100f));
                if (byRing != 0) return byRing;
                return Mathf.Atan2(a.y, a.x).CompareTo(Mathf.Atan2(b.y, b.x));
            });

            Vector2 centroid = Vector2.zero;
            int used = Mathf.Min(count, spots.Count);
            for (int i = 0; i < used; i++) centroid += spots[i];
            centroid /= Mathf.Max(used, 1);

            for (int i = 0; i < count; i++)
            {
                Vector2 spot = (i < spots.Count ? spots[i] : spots[i % spots.Count]) - centroid;
                float lift = i < spots.Count ? 0f : sample.Size.y * 0.7f;
                float jitterX = (Hash(start + i, sample.Item) - 0.5f) * spacing * 0.15f;
                float jitterZ = (Hash(start + i + 17, sample.Item) - 0.5f) * spacing * 0.15f;

                cluster.Offsets.Add(new Vector3(spot.x * spacing + jitterX, lift, spot.y * spacing + jitterZ));
                cluster.Yaws.Add((Hash(start + i + 31, sample.Item) - 0.5f) * 50f);
            }
        }

        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;

        foreach (Vector3 offset in cluster.Offsets)
        {
            minX = Mathf.Min(minX, offset.x - sizeX * 0.5f);
            maxX = Mathf.Max(maxX, offset.x + sizeX * 0.5f);
            minZ = Mathf.Min(minZ, offset.z - sizeZ * 0.5f);
            maxZ = Mathf.Max(maxZ, offset.z + sizeZ * 0.5f);
        }

        // Se recentra para que Offsets quede alrededor del medio del montoncito
        Vector2 middle = new Vector2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);

        for (int i = 0; i < cluster.Offsets.Count; i++)
        {
            Vector3 offset = cluster.Offsets[i];
            cluster.Offsets[i] = new Vector3(offset.x - middle.x, offset.y, offset.z - middle.y);
        }

        cluster.Width = maxX - minX;
        cluster.Depth = maxZ - minZ;
        return cluster;
    }

    // Número entre 0 y 1 siempre igual para el mismo ingrediente y posición, así no cambia al reacomodar
    private static float Hash(int index, ItemData item)
    {
        float seed = index * 12.9898f + item.name.Length * 78.233f + (item.name.Length > 0 ? item.name[0] : 0) * 3.1f;
        float value = Mathf.Sin(seed) * 43758.5453f;
        return value - Mathf.Floor(value);
    }

    private float ColumnWidth => area.x / columns;

    // Solo para los gizmos
    private Vector3 Place(float column, float row, int layer)
    {
        float x = (column - (columns - 1) * 0.5f) * ColumnWidth;
        float z = (row - (rows - 1) * 0.5f) * (area.y / rows);
        return new Vector3(x, row * rowStep + layer * maxItemHeight * 0.8f, z);
    }

    private static int GetLayerFromMask(LayerMask mask)
    {
        int value = mask.value;
        for (int layer = 0; layer < 32; layer++)
            if ((value & (1 << layer)) != 0) return layer;

        return 0;
    }

    private static void SetLayerRecursively(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform child in go.transform)
            SetLayerRecursively(child.gameObject, layer);
    }

    //para visualizar los lugares del canasto
    private void OnDrawGizmosSelected()
    {
        if (contents == null) return;

        Gizmos.color = Color.yellow;
        Gizmos.matrix = contents.localToWorldMatrix;

        for (int column = 0; column < columns; column++)
        {
            for (int row = 0; row < rows; row++)
            {
                Gizmos.DrawWireCube(Place(column, row, 0),
                    new Vector3(ColumnWidth, 0.01f, area.y / rows));
            }
        }
    }

    //para que al guardar en el homestorage se borre todo lo que este en el canasto
    public void ClearAll()
    {
        foreach (Stored entry in stored) Destroy(entry.Holder.gameObject);
        foreach (Leaving entry in leaving) Destroy(entry.Holder.gameObject);

        stored.Clear();
        leaving.Clear();
        places.Clear();
        hovered = null;
    }
}
