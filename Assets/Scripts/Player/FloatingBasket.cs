using UnityEngine;

// El canasto flota solo junto a Faunita y, al abrirlo, se acerca a la cámara para mostrar lo que lleva.
// Solo mueve su propio transform: qué hay adentro lo maneja BasketDisplay.
[DefaultExecutionOrder(900)] // después de Cinemachine, para colocarse según la cámara ya movida
public class FloatingBasket : MonoBehaviour
{
    [SerializeField] private PlayerMovement player;
    [SerializeField] private PlayerCameraRig cameraRig;
    [Tooltip("Luz que alumbra el contenido. Crece junto con el canasto")]
    [SerializeField] private Light glow;
    [Tooltip("Largo del canasto en unidades propias, para calcular cuánto ocupa en pantalla")]
    [SerializeField, Min(0.1f)] private float width = 3.3f;

    [Header("Compañía")]
    [Tooltip("Grados respecto del frente de Faunita. 180 = detrás de ella")]
    [SerializeField, Range(-180f, 180f)] private float followAngle = 180f;
    [SerializeField, Min(0.5f)] private float followDistance = 3.5f;
    [Tooltip("Nunca se le acerca más que esto, ni cuando ella retrocede o tiene una pared atrás")]
    [SerializeField, Min(0f)] private float minGap = 2.8f;
    [Tooltip("Altura respecto del centro de Faunita")]
    [SerializeField] private float followHeight = 0.9f;

    [Header("Seguimiento")]
    [Tooltip("Inclinación hacia quien lo mira, para que se vea el contenido")]
    [SerializeField, Range(0f, 45f)] private float followTilt = 10f;
    [Tooltip("Segundos que tarda en alcanzarla al moverse")]
    [SerializeField, Min(0.01f)] private float positionSmoothTime = 0.16f;
    [Tooltip("Segundos que tarda en rodearla cuando ella gira")]
    [SerializeField, Min(0.01f)] private float turnSmoothTime = 0.45f;
    [Tooltip("Lo máximo que puede quedarse atrás")]
    [SerializeField, Min(0f)] private float maxLag = 1.5f;

    [Header("Flotación")]
    [SerializeField, Min(0f)] private float bobHeight = 0.18f;
    [SerializeField, Min(0f)] private float bobSpeed = 1.7f;
    [SerializeField, Min(0f)] private float swayAngle = 4f;
    [Tooltip("Grados que se ladea al desplazarse")]
    [SerializeField, Min(0f)] private float moveLean = 8f;

    [Header("Obstáculos")]
    [SerializeField] private LayerMask groundLayer = 1 << 7;
    [SerializeField] private LayerMask obstacleLayers = ~((1 << 2) | (1 << 6) | (1 << 8) | (1 << 9));
    [SerializeField, Min(0.1f)] private float bodyRadius = 0.9f;
    [Tooltip("Altura mínima sobre el suelo")]
    [SerializeField, Min(0f)] private float groundClearance = 1.2f;

    [Header("Al abrirlo")]
    [Tooltip("Distancia a la cámara")]
    [SerializeField, Min(1f)] private float viewDistance = 3f;
    [Tooltip("Cuánto de la pantalla ocupa a lo ancho")]
    [SerializeField, Range(0.2f, 0.95f)] private float viewWidth = 0.62f;
    [Tooltip("Corrimiento vertical, en alturas de pantalla")]
    [SerializeField, Range(-0.4f, 0.4f)] private float viewOffset = -0.04f;
    [Tooltip("Cuánto se inclina hacia la cámara")]
    [SerializeField, Range(0f, 85f)] private float viewTilt = 45f;
    [Tooltip("En 1ra persona viene por la derecha de Faunita, para no pasar a través de la cámara")]
    [SerializeField, Min(0f)] private float openSwing = 4.5f;
    [Tooltip("Malla del canasto")]
    [SerializeField] private MeshFilter model;
    [Tooltip("La que se usa al abrirlo: sin asa, para que no tape el contenido")]
    [SerializeField] private Mesh openMesh;
    [SerializeField] private BasketSparkles sparkles;
    [SerializeField, Min(0.05f)] private float openDuration = 0.9f;
    [SerializeField, Min(0.05f)] private float closeDuration = 0.7f;

    private const float SnapDistance = 15f; // más lejos que esto es un teletransporte
    private const float NearDistance = 2f;  // con la cámara a esta distancia queda en su tamaño mínimo
    private const float FarDistance = 7f;   // y desde esta, en el normal
    private const float NearSize = 0.3f;
    private const float MinViewDistance = 0.8f;
    private const float ViewDepth = 1.25f; // el fondo del canasto queda un poco más lejos que su centro
    private const float HandleBlend = 0.45f; // a mitad de camino se desvanece el asa

    private static readonly RaycastHit[] hits = new RaycastHit[16];

    private Vector3 baseScale;
    private Vector3 center;        // posición suavizada de Faunita
    private Vector3 centerVelocity;
    private float heading;
    private float headingVelocity;
    private float distance;
    private float distanceVelocity;
    private float glowRange;
    private float glowIntensity;
    private float lift;            // lo que sube para no tocar el suelo
    private float liftVelocity;
    private float viewBlend;
    private bool viewing;
    private bool initialized;
    private Mesh closedMesh;

    // 0 acompañando, 1 abierto frente a la cámara
    public float ViewBlend => viewBlend;

    private void Awake() => Initialize();

    private void Initialize()
    {
        if (initialized) return;

        initialized = true;
        baseScale = transform.localScale;
        if (model != null) closedMesh = model.sharedMesh;

        if (glow == null) return;
        glowRange = glow.range;
        glowIntensity = glow.intensity;
    }

    private void OnEnable()
    {
        Initialize();
        Snap();
    }

    private void OnDisable()
    {
        viewing = false;
        viewBlend = 0f;
        transform.localScale = baseScale;
        Glow(1f);
        SetHandle(true);
    }

    public void SetViewing(bool value) => viewing = value;

    // Lo coloca de golpe en su lugar: al aparecer o cuando Faunita se teletransporta
    public void Snap()
    {
        if (player == null) return;

        Transform owner = player.transform;
        center = owner.position;
        centerVelocity = Vector3.zero;
        heading = owner.eulerAngles.y + followAngle;
        headingVelocity = 0f;
        distance = followDistance;
        distanceVelocity = 0f;
        lift = 0f;
        liftVelocity = 0f;
        Place(0f);
    }

    private bool IsFirstPerson => cameraRig != null && cameraRig.IsFirstPerson;

    private void LateUpdate()
    {
        if (player == null) return;

        if ((center - player.transform.position).sqrMagnitude > SnapDistance * SnapDistance) Snap();

        Place(Time.deltaTime);
    }

    private void Place(float deltaTime)
    {
        Transform owner = player.transform;
        transform.localScale = baseScale;

        if (deltaTime > 0f)
        {
            center = Vector3.SmoothDamp(center, owner.position, ref centerVelocity, positionSmoothTime);
            center = owner.position + Vector3.ClampMagnitude(center - owner.position, maxLag);
            heading = Mathf.SmoothDampAngle(heading, owner.eulerAngles.y + followAngle, ref headingVelocity, turnSmoothTime);

            viewBlend = Mathf.MoveTowards(viewBlend, viewing ? 1f : 0f,
                deltaTime / (viewing ? openDuration : closeDuration));
        }

        Vector3 outward = Quaternion.Euler(0f, heading, 0f) * Vector3.forward;
        Vector3 anchor = center + Vector3.up * followHeight;

        // Si hay una pared en el camino se arrima a Faunita
        float free = Mathf.Max(minGap, FreeDistance(anchor, outward, followDistance, bodyRadius));
        distance = deltaTime > 0f
            ? Mathf.SmoothDamp(distance, free, ref distanceVelocity, free < distance ? 0.08f : 0.35f)
            : free;

        Vector3 position = KeepApart(anchor + outward * distance, outward);

        float needed = 0f;
        if (Physics.Raycast(position + Vector3.up * 6f, Vector3.down, out RaycastHit ground, 20f, groundLayer, QueryTriggerInteraction.Ignore))
            needed = Mathf.Max(0f, ground.point.y + groundClearance - position.y);

        lift = deltaTime > 0f ? Mathf.SmoothDamp(lift, needed, ref liftVelocity, 0.2f) : needed;

        float time = Time.time * bobSpeed;
        position.y += lift + Mathf.Sin(time) * bobHeight;

        Vector3 localVelocity = Quaternion.Euler(0f, -owner.eulerAngles.y, 0f) * centerVelocity;
        float speed = Mathf.Max(1f, player.RunSpeed);
        float roll = Mathf.Sin(time * 0.63f) * swayAngle - Mathf.Clamp(localVelocity.x / speed, -1f, 1f) * moveLean;
        float pitch = Mathf.Sin(time * 0.81f + 1.7f) * swayAngle * 0.5f
            + Mathf.Clamp(localVelocity.z / speed, -1f, 1f) * moveLean - followTilt;

        // Queda alineado con Faunita, así el contenido se lee igual desde donde lo mira ella
        Quaternion rotation = Quaternion.Euler(0f, heading - followAngle, 0f) * Quaternion.Euler(pitch, 0f, roll);

        // Si la cámara queda casi encima (una pared detrás de ella) se achica para no taparle la vista
        Camera view = Camera.main;
        float size = view == null ? 1f
            : Mathf.Lerp(NearSize, 1f, Mathf.InverseLerp(NearDistance, FarDistance, Vector3.Distance(view.transform.position, position)));

        if (viewBlend > 0f && view != null)
        {
            ViewPose(view, out Vector3 shownPosition, out Quaternion shownRotation, out float shownScale);

            float blend = Mathf.SmoothStep(0f, 1f, viewBlend);
            // Sube en un arco suave mientras viaja
            Vector3 arc = Vector3.up * (Mathf.Sin(blend * Mathf.PI) * 0.6f);
            if (IsFirstPerson) arc += owner.right * (Mathf.Sin(blend * Mathf.PI) * openSwing);
            position = Vector3.Lerp(position, shownPosition, blend) + arc;
            rotation = Quaternion.Slerp(rotation, shownRotation, blend);
            size = Mathf.Lerp(size, shownScale, blend);
        }

        transform.localScale = baseScale * size;
        transform.SetPositionAndRotation(position, rotation);
        Glow(size);
        SetHandle(viewBlend < HandleBlend);
    }

    // Aunque venga rezagado, no se le mete adentro
    private Vector3 KeepApart(Vector3 position, Vector3 outward)
    {
        Vector3 offset = position - player.transform.position;
        float height = offset.y;
        offset.y = 0f;
        if (offset.magnitude >= minGap) return position;

        Vector3 away = offset.sqrMagnitude > 0.01f ? offset.normalized : outward;
        return player.transform.position + away * minGap + Vector3.up * height;
    }

    // El asa aparece y desaparece con un chispazo a lo largo de su arco
    private void SetHandle(bool visible)
    {
        if (model == null || openMesh == null) return;

        Mesh mesh = visible ? closedMesh : openMesh;
        if (model.sharedMesh == mesh) return;

        model.sharedMesh = mesh;
        if (sparkles == null || !isActiveAndEnabled) return;

        // El arco cruza el canasto a lo ancho y sube hasta lo más alto de la malla
        Bounds full = closedMesh.bounds;
        float rim = openMesh.bounds.max.y;

        for (int i = -3; i <= 3; i++)
        {
            float side = i / 3f;
            Vector3 point = new Vector3(full.center.x + full.extents.x * side,
                Mathf.Lerp(full.max.y, rim, side * side), full.center.z);
            sparkles.Burst(model.transform.TransformPoint(point), 3);
        }
    }

    // Una luz puntual cae con el cuadrado de la distancia: así alumbra igual a cualquier tamaño
    private void Glow(float size)
    {
        if (glow == null) return;

        glow.range = glowRange * size;
        glow.intensity = glowIntensity * size * size;
    }

    private void ViewPose(Camera view, out Vector3 position, out Quaternion rotation, out float scale)
    {
        Transform eye = view.transform;

        // El tamaño sale de la distancia: si algo estorba se acerca y se achica, y en pantalla se ve igual
        float halfHeight = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad);
        // En pantallas muy anchas lo limita el alto
        float aspect = Mathf.Min(view.aspect, 1.78f);
        float away = RoomAhead(eye, halfHeight * aspect * viewWidth, halfHeight * 0.45f);
        // Con la cámara detrás de Faunita queda bien delante de ella, para que no la atraviese
        if (!IsFirstPerson)
            away = Mathf.Min(away, Vector3.Dot(player.transform.position - eye.position, eye.forward) * 0.4f);
        away = Mathf.Max(MinViewDistance, away);
        float screenHeight = 2f * away * halfHeight;
        float screenWidth = screenHeight * aspect;

        float parentScale = transform.parent != null ? transform.parent.lossyScale.x : 1f;
        scale = screenWidth * viewWidth / (width * baseScale.x * parentScale);

        float breathing = Mathf.Sin(Time.time * bobSpeed) * 0.006f;
        position = eye.position + eye.forward * away + eye.up * (screenHeight * (viewOffset + breathing));
        rotation = eye.rotation * Quaternion.Euler(-viewTilt, 0f, 0f);
    }

    // A qué distancia entra entero delante de la cámara: se tantea el centro y sus bordes,
    // porque una pared al costado también lo cortaría
    private float RoomAhead(Transform eye, float halfWidth, float halfHeight)
    {
        float away = viewDistance;

        for (int x = -1; x <= 1; x++)
        {
            for (int y = -1; y <= 1; y++)
            {
                Vector3 toward = eye.forward + eye.right * (x * halfWidth) + eye.up * (y * halfHeight);
                float length = toward.magnitude;
                float free = FreeDistance(eye.position, toward / length, viewDistance * ViewDepth * length, 0.15f);
                away = Mathf.Min(away, free / (length * ViewDepth));
            }
        }

        return away;
    }

    // Hasta dónde se puede avanzar sin atravesar nada
    private float FreeDistance(Vector3 origin, Vector3 direction, float length, float radius)
    {
        int count = Physics.SphereCastNonAlloc(origin, radius, direction, hits, length, obstacleLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = hits[i];

            if (hit.distance <= 0f || hit.transform.IsChildOf(player.transform)) continue;
            // el suelo no cuenta: para eso está la altura mínima
            if (hit.normal.y > 0.7f) continue;

            length = Mathf.Min(length, hit.distance);
        }

        return length;
    }
}
