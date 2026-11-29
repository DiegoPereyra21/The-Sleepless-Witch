using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Administra el canasto: abrirlo, tirar cosas y acomodar cada ingrediente en su lugar.
// Los iguales van juntos en su propia columna; no hay física, cada uno tiene un sitio fijo.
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
    private readonly List<int> groups = new List<int>();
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
        entry.Holder.localRotation = Quaternion.Euler(0f, (1f - progress) * 360f, 0f);
        // Viaja grande, para que se lo vea, y se achica recién al llegar
        entry.Holder.localScale = Vector3.one * Mathf.Lerp(flightScale, 1f, progress * progress);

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
        entry.Holder.localRotation = Quaternion.identity;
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
        entry.Holder.localRotation = Quaternion.Euler(openLean * basket.ViewBlend, 0f, 0f);

        // Rebote al caer: se aplasta y se recupera
        entry.Landing = Mathf.Max(0f, entry.Landing - deltaTime);
        float bounce = entry.Landing / LandingTime;
        float squash = Mathf.Sin(bounce * Mathf.PI * 2f) * 0.22f * bounce;
        entry.Holder.localScale = new Vector3(1f + squash * 0.6f, 1f - squash, 1f + squash * 0.6f);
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

        Stored entry = new Stored
        {
            Item = item,
            Holder = CreateVisual(item, model),
            From = from,
            Delay = 0.001f + waiting * flightGap
        };

        stored.Insert(index, entry);
        Arrange();
    }

    // El objeto contenedor tiene el origen en la base del modelo, así se apoya y rebota bien
    private Transform CreateVisual(ItemData item, GameObject model)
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

    // Calcula el lugar de cada ingrediente. Cada clase ocupa sus propias columnas, centradas;
    // si no alcanzan, se llena todo seguido en zigzag, que igual deja juntos a los iguales
    private void Arrange()
    {
        places.Clear();
        groups.Clear();

        for (int i = 0; i < stored.Count; i++)
        {
            if (i > 0 && stored[i].Item == stored[i - 1].Item) groups[groups.Count - 1]++;
            else groups.Add(1);
        }

        int needed = 0;
        foreach (int size in groups) needed += Mathf.CeilToInt(size / (float)rows);

        if (needed <= columns)
        {
            float column = (columns - needed) * 0.5f;

            foreach (int size in groups)
            {
                for (int done = 0; done < size; done += rows, column++)
                {
                    int inColumn = Mathf.Min(rows, size - done);

                    for (int i = 0; i < inColumn; i++)
                        places.Add(Place(column, (rows - inColumn) * 0.5f + i, 0));
                }
            }

            return;
        }

        int perLayer = columns * rows;

        for (int i = 0; i < stored.Count; i++)
        {
            int inLayer = i % perLayer;
            int column = inLayer / rows;
            int row = column % 2 == 0 ? inLayer % rows : rows - 1 - inLayer % rows;
            places.Add(Place(column, row, i / perLayer));
        }
    }

    private float ColumnWidth => area.x / columns;

    private Vector3 Place(float column, float row, int layer)
    {
        float x = (column - (columns - 1) * 0.5f) * ColumnWidth;
        float z = (row - (rows - 1) * 0.5f) * (area.y / rows);
        // Si hubiera más que lugares, los que sobran van apilados encima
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
