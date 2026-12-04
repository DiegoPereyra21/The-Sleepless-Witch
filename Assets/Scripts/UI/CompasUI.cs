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

    // Lugares del mapa que aparecen en la brújula una vez que se pisan por primera vez
    private class ZoneMarker
    {
        public string key;
        public Vector2 center;
        public float radius;
        public string icon;
        public VisualElement element;
    }

    private const string DiscoveredKey = "Compass_DiscoveredZones";
    private const float ZoneCheckInterval = 0.5f;
    private const float ZoneIconSize = 50f;

    private readonly ZoneMarker[] zoneMarkers =
    {
        new ZoneMarker { key = "Pantano", center = new Vector2(-682f, 433f), radius = 80f, icon = "Icons/icono_pantano" },
        new ZoneMarker { key = "Lagunas", center = new Vector2(-622f, 48f), radius = 75f, icon = "Icons/icono_lagunas" },
        new ZoneMarker { key = "Cementerio", center = new Vector2(-510.5f, 550f), radius = 60f, icon = "Icons/icono_cementerio" },
        new ZoneMarker { key = "Hadas", center = new Vector2(-205f, 42f), radius = 85f, icon = "Icons/icono_hadas" }
    };

    private Transform player;
    private float nextZoneCheck;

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

        BuildZoneMarkers();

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
        UpdateZoneMarkers(northDirection, cameraAngle, width);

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

    private void BuildZoneMarkers()
    {
        VisualElement parent = houseMarker != null ? houseMarker.parent : compassRoot;

        foreach (ZoneMarker zone in zoneMarkers)
        {
            VisualElement element = new VisualElement { name = "ZoneMarker_" + zone.key, pickingMode = PickingMode.Ignore };
            element.style.position = Position.Absolute;
            element.style.top = -1f;
            element.style.width = ZoneIconSize;
            element.style.height = ZoneIconSize;
            element.style.display = DisplayStyle.None;
            element.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);

            Texture2D texture = Resources.Load<Texture2D>(zone.icon);
            if (texture != null)
                element.style.backgroundImage = new StyleBackground(texture);

            parent.Add(element);
            zone.element = element;
        }
    }

    private int DiscoveredMask => PlayerPrefs.GetInt(DiscoveredKey, 0);

    // Una zona se descubre al pisarla; queda guardada y desde entonces se ve en la brújula
    private void CheckDiscovery()
    {
        if (TutorialModeFlag.IsActive)
            return;

        if (player == null)
        {
            PlayerInventory inventory = FindFirstObjectByType<PlayerInventory>();
            player = inventory != null ? inventory.transform : null;
        }

        if (player == null)
            return;

        int mask = DiscoveredMask;
        int updated = mask;
        Vector2 position = new Vector2(player.position.x, player.position.z);

        for (int i = 0; i < zoneMarkers.Length; i++)
        {
            if ((updated & (1 << i)) != 0)
                continue;

            if (Vector2.Distance(position, zoneMarkers[i].center) <= zoneMarkers[i].radius)
                updated |= 1 << i;
        }

        if (updated == mask)
            return;

        PlayerPrefs.SetInt(DiscoveredKey, updated);
        PlayerPrefs.Save();
    }

    private void UpdateZoneMarkers(Vector3 northDirection, float cameraAngle, float width)
    {
        if (Time.time >= nextZoneCheck)
        {
            nextZoneCheck = Time.time + ZoneCheckInterval;
            CheckDiscovery();
        }

        int mask = DiscoveredMask;
        float margin = ZoneIconSize * 0.5f + 8f;

        for (int i = 0; i < zoneMarkers.Length; i++)
        {
            ZoneMarker zone = zoneMarkers[i];
            if (zone.element == null)
                continue;

            bool found = (mask & (1 << i)) != 0;
            zone.element.style.display = found ? DisplayStyle.Flex : DisplayStyle.None;

            if (!found)
                continue;

            Vector3 toZone = new Vector3(zone.center.x, 0f, zone.center.y) - new Vector3(targetCamera.transform.position.x, 0f, targetCamera.transform.position.z);
            if (toZone.sqrMagnitude < 0.001f)
                continue;

            float zoneAngle = Mathf.Repeat(Vector3.SignedAngle(northDirection, toZone, Vector3.up), 360f);
            float normalized = Mathf.Clamp(Mathf.DeltaAngle(cameraAngle, zoneAngle) / degreesVisibleEachSide, -1f, 1f);

            zone.element.style.left = Mathf.Clamp(width * 0.5f + normalized * width * 0.5f, margin, width - margin);
            zone.element.style.translate = new Translate(new Length(-50, LengthUnit.Percent), 0f);
        }
    }
}
