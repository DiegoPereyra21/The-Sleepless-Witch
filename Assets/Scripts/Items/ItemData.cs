using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Game Data/Item")]
public class ItemData : GameDataAsset
{
    [TextArea(2, 4)]
    [SerializeField] private string description;

    [TextArea(2, 4)]
    [SerializeField] private string harvestDescription;

    [Header("Mesa")]
    [SerializeField] private TableType table;
    [Tooltip("Si está desactivado, el ítem solo existe crudo.")]
    [SerializeField] private bool processable = true;
    [Tooltip("No se puede tirar del canasto.")]
    [SerializeField] private bool isKeyItem;
    [Header("Mesa de crafteo")]
    [Tooltip("Agranda o achica el modelo crudo en la mesa.")]
    [SerializeField, Min(0.1f)] private float rawTableScale = 1f;
    [Tooltip("Agranda o achica el modelo procesado en la mesa.")]
    [SerializeField, Min(0.1f)] private float processedTableScale = 1f;

    [Header("Crudo")]
    [SerializeField] private Sprite rawIcon;
    [Tooltip("Modelo en la mesa y el caldero.")]
    [SerializeField] private GameObject rawModel;
    [Tooltip("Agranda o achica el modelo crudo dentro del canasto, que ya se ajusta solo a su lugar.")]
    [SerializeField, Min(0.01f)] private float basketScale = 1f;
    [Tooltip("Giro extra dentro del canasto, para que muestre su mejor lado")]
    [SerializeField] private Vector3 basketRotation;

    [Header("Procesado (solo si es procesable)")]
    [SerializeField] private string processedName;
    [SerializeField] private Sprite processedIcon;
    [SerializeField] private GameObject processedModel;

    [Header("Grimorio")]
    [Tooltip("Las tres llevan descripción, nota de Ofelia, nota de procesado y recolección. B no tiene imagen cortada (pensado para los que no se cortan).")]
    [SerializeField] private GrimoireTemplate grimoireTemplate;
    [Tooltip("Imagen principal o general. Si está vacía se usa el ícono crudo.")]
    [SerializeField] private Sprite grimoireImage;
    [Tooltip("Imagen del ingrediente cortado (A y C). Si está vacía se usa el ícono procesado.")]
    [SerializeField] private Sprite grimoireCutImage;
    [Tooltip("Nota corta de Ofelia sobre el ingrediente.")]
    [TextArea(2, 4)]
    [SerializeField] private string ofeliaNote;
    [Tooltip("Nota de procesado. Si está vacía se arma sola según la mesa.")]
    [TextArea(2, 4)]
    [SerializeField] private string processedNote;
    [Tooltip("Texto de cómo se recolecta.")]
    [TextArea(2, 4)]
    [SerializeField] private string harvestNote;
    [Tooltip("Dibujo de cómo se recolecta.")]
    [SerializeField] private Sprite harvestImage;

    public string Description => description;

    public string HarvestDescription => harvestDescription;
    public TableType Table => table;
    public bool Processable => processable;
    public bool IsKeyItem => isKeyItem;
    public float BasketScale => basketScale;
    public Vector3 BasketRotation => basketRotation;
    public float GetTableScale(ItemState state) => state == ItemState.Raw ? rawTableScale : processedTableScale;

    public bool IsGrindable => processable && table == TableType.Mortar;
    public bool IsCuttable => processable && table == TableType.CuttingBoard;

    public GrimoireTemplate GrimoireTemplate => grimoireTemplate;
    public Sprite GrimoireImage => grimoireImage != null ? grimoireImage : rawIcon;
    public Sprite GrimoireCutImage => grimoireCutImage != null ? grimoireCutImage : processedIcon;
    public string OfeliaNote => ofeliaNote;
    public string HarvestNote => harvestNote;
    public Sprite HarvestImage => harvestImage;

    public string ProcessedNote
    {
        get
        {
            if (!string.IsNullOrEmpty(processedNote)) return processedNote;
            if (IsGrindable) return $"Se muele en el mortero: {processedName}.";
            if (IsCuttable) return $"Se corta en la tabla: {processedName}.";
            return "No se procesa, se usa entero.";
        }
    }

    public bool HasState(ItemState state) => state == ItemState.Raw || processable;

    public string GetName(ItemState state)
    {
        if (state == ItemState.Raw) return DisplayName;
        return processable ? processedName : null;
    }

    public Sprite GetIcon(ItemState state)
    {
        if (state == ItemState.Raw) return rawIcon;
        return processable ? processedIcon : null;
    }

    public GameObject GetModel(ItemState state)
    {
        if (state == ItemState.Raw) return rawModel;
        return processable ? processedModel : null;
    }
}