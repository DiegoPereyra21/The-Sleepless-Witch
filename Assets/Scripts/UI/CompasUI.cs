using System.Collections;
using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class CompassUI : MonoBehaviour
{
    [Header("Camara")]
    [SerializeField] private Camera targetCamera;

    [Header("Configuracion")]
    [SerializeField] private float degreesVisibleEachSide = 90f;

    private const float NORTH_ROTATION_Y = -42.68f;

    private UIDocument uiDocument;
    private VisualElement compassRoot;
    private VisualElement compassViewport;
    private Label houseMarker;
    private Transform house;
    private float nextHouseSearch;
    private DirectionElement[] directions;
    private bool initialized;

    private class DirectionElement
    {
        public VisualElement element;
        public float angle;

        public DirectionElement(VisualElement element, float angle)
        {
            this.element = element;
            this.angle = angle;
        }
    }

    private void Awake()
    {
        uiDocument = GetComponent<UIDocument>();

        if (targetCamera == null)
            targetCamera = Camera.main;
    }

    private void OnEnable()
    {
        StartCoroutine(InitializeCompass());
    }

    private IEnumerator InitializeCompass()
    {
        yield return null;

        if (initialized)
            yield break;

        if (uiDocument == null)
        {
            Debug.LogError("CompassUI: No se encontro UIDocument.");
            yield break;
        }

        VisualElement root = uiDocument.rootVisualElement;

        if (root == null)
        {
            Debug.LogError("CompassUI: rootVisualElement es null.");
            yield break;
        }

        compassViewport = root.Q<VisualElement>("CompassViewport");
        houseMarker = root.Q<Label>("HouseDirection");
        //if (houseMarker != null) houseMarker.text = GameText.Pick("Casa", "Home");
        // Si el diseño tiene un contenedor, se esconde entero (marcador incluido)
        compassRoot = root.Q<VisualElement>("CompassRoot") ?? compassViewport;

        if (compassViewport == null)
        {
            Debug.LogError("CompassUI: No encontre CompassViewport.");
            yield break;
        }

        directions = new DirectionElement[]
        {
            new DirectionElement(root.Q<VisualElement>("Direction_N"), 0f),
            new DirectionElement(root.Q<VisualElement>("Direction_NE"), 45f),
            new DirectionElement(root.Q<VisualElement>("Direction_E"), 90f),
            new DirectionElement(root.Q<VisualElement>("Direction_SE"), 135f),
            new DirectionElement(root.Q<VisualElement>("Direction_S"), 180f),
            new DirectionElement(root.Q<VisualElement>("Direction_SW"), 225f),
            new DirectionElement(root.Q<VisualElement>("Direction_W"), 270f),
            new DirectionElement(root.Q<VisualElement>("Direction_NW"), 315f)
        };

        initialized = true;

        Debug.Log("CompassUI: Brújula inicializada.");
    }

    private void Update()
    {
        if (!initialized)
            return;

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null || compassViewport == null)
            return;

        if (GameProgressManager.Instance != null &&
            !GameProgressManager.Instance.IsOutside)
        {
            compassRoot.style.display = DisplayStyle.None;
            return;
        }

        compassRoot.style.display = DisplayStyle.Flex;

        float width = compassViewport.resolvedStyle.width;
        float height = compassViewport.resolvedStyle.height;

        if (width <= 0f || height <= 0f)
            return;

        Vector3 cameraForward = targetCamera.transform.forward;
        cameraForward.y = 0f;

        if (cameraForward.sqrMagnitude < 0.001f)
        {
            cameraForward = targetCamera.transform.up;
            cameraForward.y = 0f;
        }

        if (cameraForward.sqrMagnitude < 0.001f)
            return;

        cameraForward.Normalize();

        Vector3 northDirection = Quaternion.Euler(0f, NORTH_ROTATION_Y, 0f) * Vector3.forward;

        float cameraAngle = Vector3.SignedAngle(northDirection, cameraForward, Vector3.up);

        cameraAngle = Mathf.Repeat(cameraAngle, 360f);

        UpdateHouseMarker(northDirection, cameraAngle, width);

        foreach (DirectionElement direction in directions)
        {
            if (direction.element == null)
                continue;

            float difference = Mathf.DeltaAngle(cameraAngle, direction.angle);

            bool visible = Mathf.Abs(difference) <= degreesVisibleEachSide;

            direction.element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

            if (!visible)
                continue;

            float normalized = difference / degreesVisibleEachSide;

            float xPosition = width * 0.5f + normalized * width * 0.5f;

            direction.element.style.left = xPosition;

            direction.element.style.translate = new Translate(new Length(-50, LengthUnit.Percent), new Length(-50, LengthUnit.Percent));

            direction.element.style.top = height * 0.5f;
        }
    }

    // La casa es la puerta de entrada. Si queda fuera del arco visible, el cartel se pega al borde
    private void UpdateHouseMarker(Vector3 northDirection, float cameraAngle, float width)
    {
        if (houseMarker == null)
            return;

        if (house == null && Time.time >= nextHouseSearch)
        {
            nextHouseSearch = Time.time + 1f;
            DoorInteraction door = FindFirstObjectByType<DoorInteraction>();
            house = door != null ? door.transform : null;
        }

        houseMarker.style.display = house != null ? DisplayStyle.Flex : DisplayStyle.None;

        if (house == null)
            return;

        Vector3 toHouse = house.position - targetCamera.transform.position;
        toHouse.y = 0f;

        if (toHouse.sqrMagnitude < 0.001f)
            return;

        float houseAngle = Mathf.Repeat(Vector3.SignedAngle(northDirection, toHouse, Vector3.up), 360f);
        float normalized = Mathf.Clamp(Mathf.DeltaAngle(cameraAngle, houseAngle) / degreesVisibleEachSide, -1f, 1f);

        float margin = 40f;
        houseMarker.style.left = Mathf.Clamp(width * 0.5f + normalized * width * 0.5f, margin, width - margin);
        houseMarker.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0f);
    }
}
