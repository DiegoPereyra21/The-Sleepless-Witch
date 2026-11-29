using UnityEngine;

// La hoja de envolver: una sola malla fina que se arruga, se curva y cierra sus puntas, como papel.
// X es el largo de la caja y Z lo que le da la vuelta. Las medidas son respecto del largo de la caja
[RequireComponent(typeof(MeshFilter))]
public class PaperSheet : MonoBehaviour
{
    private const int BodyColumns = 28;
    private const int EndColumns = 18;
    private const int Columns = BodyColumns + EndColumns * 2 + 2;
    private const int HalfRows = 52;

    [Header("Medidas")]
    [SerializeField] private float length = 1.54f;
    [Tooltip("Desde el centro hasta donde el papel empieza a subir")]
    [SerializeField] private float halfBase = 0.298f;
    [SerializeField] private float side = 0.52f;
    [SerializeField] private float lid = 0.31f;
    [Tooltip("Desde el centro hasta donde termina la caja: de ahí para afuera son las puntas")]
    [SerializeField] private float halfBox = 0.495f;

    [Header("Dobleces")]
    [Tooltip("Largo de la curva mientras el papel se está doblando")]
    [SerializeField] private float softBend = 0.28f;
    [Tooltip("Largo de la curva cuando el doblez ya quedó marcado")]
    [SerializeField] private float crease = 0.03f;
    [Tooltip("Grados que la punta se queda atrás mientras sube")]
    [SerializeField] private float curl = 65f;
    [Tooltip("Cuánto se adelanta un extremo del otro")]
    [SerializeField, Range(0f, 1f)] private float sweep = 0.5f;
    [Tooltip("La última tapa cae más pareja, para que no se retuerza sobre la otra")]
    [SerializeField, Range(0f, 1f)] private float lastLidSoftness = 0.25f;
    [Tooltip("Grados que las puntas se quedan atrás mientras se cierran")]
    [SerializeField] private float endCurl = 14f;

    [Header("Textura del papel")]
    [Tooltip("Alto de las arrugas")]
    [SerializeField] private float wrinkle = 0.026f;
    [Tooltip("Alto de las ondas mientras viene volando")]
    [SerializeField] private float flutterHeight = 0.14f;
    [SerializeField] private float textureScale = 0.81f;

    private readonly Vector2[] path = new Vector2[HalfRows + 1];
    private Mesh mesh;
    private Vector3[] vertices;

    // Avance de cada doblez, de 0 (abierto) a 1 (cerrado)
    public float FrontSide { get; set; }
    public float BackSide { get; set; }
    public float FrontLid { get; set; }
    public float BackLid { get; set; }

    // Las puntas, en el orden en que se cierran: los costados, la de abajo y la de arriba
    public float EndSides { get; set; }
    public float EndBottom { get; set; }
    public float EndTop { get; set; }

    // 1 ondea entera, 0 está quieta
    public float Flutter { get; set; }

    private void Awake() => Build();

    private void LateUpdate() => Shape();

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }

    private void Build()
    {
        int perFace = (Columns + 1) * (HalfRows * 2 + 1);
        vertices = new Vector3[perFace * 2];
        Vector2[] uv = new Vector2[perFace * 2];
        int[] triangles = new int[Columns * HalfRows * 2 * 6 * 2];
        float reach = halfBase + side + lid;
        int next = 0;

        for (int face = 0; face < 2; face++)
        {
            for (int row = 0; row <= HalfRows * 2; row++)
            {
                for (int column = 0; column <= Columns; column++)
                {
                    float s = (row / (float)HalfRows - 1f) * reach;
                    uv[face * perFace + Index(column, row)] = new Vector2(ColumnX(column), s) * textureScale;
                }
            }

            for (int row = 0; row < HalfRows * 2; row++)
            {
                for (int column = 0; column < Columns; column++)
                {
                    int a = face * perFace + Index(column, row);
                    int b = a + 1;
                    int c = a + Columns + 1;
                    int d = c + 1;

                    // La segunda cara mira para el otro lado
                    int[] quad = face == 0 ? new[] { a, c, b, b, c, d } : new[] { a, b, c, b, d, c };
                    foreach (int vertex in quad)
                        triangles[next++] = vertex;
                }
            }
        }

        mesh = new Mesh { name = "Hoja" };
        mesh.MarkDynamic();
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        GetComponent<MeshFilter>().sharedMesh = mesh;
        Shape();
    }

    private static int Index(int column, int row) => row * (Columns + 1) + column;

    // En cada borde de la caja hay dos columnas juntas: así la luz no suaviza el doblez y queda marcado
    private float ColumnX(int column)
    {
        float half = length * 0.5f;
        if (column <= EndColumns) return Mathf.Lerp(-half, -halfBox, column / (float)EndColumns);

        column -= EndColumns + 1;
        if (column <= BodyColumns) return Mathf.Lerp(-halfBox, halfBox, column / (float)BodyColumns);

        column -= BodyColumns + 1;
        return Mathf.Lerp(halfBox, half, column / (float)EndColumns);
    }

    private void Shape()
    {
        int perFace = vertices.Length / 2;

        for (int column = 0; column <= Columns; column++)
        {
            float x = ColumnX(column);
            float across = x / length + 0.5f;
            ShapeHalf(column, x, 1f, Progress(FrontSide, across, sweep), Progress(FrontLid, across, sweep), curl);
            // El de atrás arranca por la otra punta
            float soft = lastLidSoftness;
            ShapeHalf(column, x, -1f, Progress(BackSide, 1f - across, sweep),
                Progress(BackLid, 1f - across, sweep * soft), curl * soft);
        }

        System.Array.Copy(vertices, 0, vertices, perFace, perFace);
        mesh.vertices = vertices;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
    }

    // Recorre una columna desde el centro hacia un borde, girando en cada doblez
    private void ShapeHalf(int column, float x, float direction, float sideProgress, float lidProgress, float lidCurl)
    {
        float reach = halfBase + side + lid;
        float step = reach / HalfRows;

        // x: distancia al centro, y: altura
        path[0] = Vector2.zero;
        for (int i = 1; i <= HalfRows; i++)
        {
            float middle = Angle((i - 0.5f) * step, sideProgress, lidProgress, lidCurl) * Mathf.Deg2Rad;
            path[i] = path[i - 1] + new Vector2(Mathf.Cos(middle), Mathf.Sin(middle)) * step;
        }

        // Dónde quedaron la pared y el techo: contra eso se cierran las puntas
        float wall = path[Mathf.RoundToInt((halfBase + side * 0.5f) / step)].x;
        float roof = path[HalfRows].y;
        bool ending = Mathf.Abs(x) > halfBox && EndSides + EndBottom + EndTop > 0f;

        for (int i = 0; i <= HalfRows; i++)
        {
            float u = i * step;
            float radians = Angle(u, sideProgress, lidProgress, lidCurl) * Mathf.Deg2Rad;
            Vector2 outward = new Vector2(Mathf.Sin(radians), -Mathf.Cos(radians));
            float s = u * direction;

            // Bajo la caja casi no se arruga, para no asomar adentro
            bool covered = u < halfBase + 0.03f && Mathf.Abs(x) < halfBox;
            // Se arruga más mientras se mueve y se alisa al quedar ajustado
            float moving = Mathf.Sin(sideProgress * Mathf.PI) + Mathf.Sin(lidProgress * Mathf.PI);
            float depth = wrinkle * (covered ? 0.15f : Mathf.Lerp(1f, 0.35f, sideProgress) + 0.6f * moving);
            // Las puntas se alisan al plegarse, para que los quiebres salgan limpios
            if (Mathf.Abs(x) > halfBox) depth *= 1f - 0.9f * Mathf.Clamp01(EndSides * 3f);
            // La segunda tapa queda apenas por encima de la primera
            float overlap = direction < 0f ? 0.008f * lidProgress * Mathf.Clamp01((u - halfBase - side) / 0.05f) : 0f;
            Vector2 place = path[i] + outward * (Noise(x, s) * depth + overlap);

            float edge = Mathf.Max(Mathf.Abs(x) / (length * 0.5f), u / reach);
            float wave = Mathf.Sin(x * 5f + s * 3.5f - Time.time * 13f) * flutterHeight * Flutter * edge * edge;

            Vector3 point = new Vector3(x, place.y + wave, place.x * direction);
            if (ending) point = Tuck(point, u, wall, roof);

            vertices[Index(column, HalfRows + (int)direction * i)] = point;
        }
    }

    private static float Progress(float fold, float order, float lead) =>
        Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fold * (1f + lead) - lead * order));

    // Hacia dónde sigue el papel a esa distancia del centro, en grados desde la horizontal
    private float Angle(float u, float sideProgress, float lidProgress, float lidCurl)
    {
        float angle = 90f * sideProgress * Bend(u, halfBase, sideProgress)
            + 90f * lidProgress * Bend(u, halfBase + side, lidProgress);

        float sideTip = Mathf.Clamp01((u - halfBase) / (side + lid));
        float lidTip = Mathf.Clamp01((u - halfBase - side) / lid);
        angle -= curl * Mathf.Sin(sideProgress * Mathf.PI) * sideTip
            + lidCurl * Mathf.Sin(lidProgress * Mathf.PI) * lidTip;

        return Mathf.Max(0f, angle);
    }

    // Curva amplia mientras se mueve, que al final se marca
    private float Bend(float u, float at, float progress)
    {
        float width = Mathf.Lerp(softBend, crease, Mathf.InverseLerp(0.6f, 1f, progress));
        return Mathf.SmoothStep(0f, 1f, (u - at + crease * 0.5f) / width);
    }

    // ---------- Puntas ----------

    // Lo que sobresale de la caja se pliega contra su extremo, como al envolver un regalo:
    // primero entran los costados, que arrastran las esquinas, y después bajan las tapas
    private Vector3 Tuck(Vector3 point, float u, float wall, float roof)
    {
        float far = Mathf.Abs(point.x) - halfBox;
        float along = far / (length * 0.5f - halfBox);
        float across = Mathf.Abs(point.z);
        Vector3 folded;

        if (u > halfBase && u <= halfBase + side)
        {
            folded = SideEnd(far, along, across, point.y, roof);
        }
        else
        {
            bool top = u > halfBase + side;
            float fold = Mathf.SmoothStep(0f, 1f, top ? EndTop : EndBottom);
            float corner = top ? roof : 0f;

            folded = CapEnd(far, along, across, point.y, fold, top);

            // Mientras no baja, sus esquinas siguen pegadas a los costados, con un quiebre en diagonal
            float pull = far > 0f ? Mathf.Clamp01((across - (wall - far)) / far) : 0f;
            Vector3 gap = SideEnd(far, along, wall, corner, roof) - CapEnd(far, along, wall, corner, fold, top);
            folded += gap * ((1f - fold) * pull);
        }

        return new Vector3(folded.x * Mathf.Sign(point.x), folded.y, folded.z * Mathf.Sign(point.z));
    }

    // Un costado: se mete hacia adentro y termina en triángulo
    private Vector3 SideEnd(float far, float along, float across, float height, float roof)
    {
        float fold = Mathf.SmoothStep(0f, 1f, EndSides);
        float angle = EndAngle(along, fold);

        return new Vector3(halfBox + far * Mathf.Cos(angle) + 0.003f * fold,
            Mathf.Lerp(height, roof * 0.5f, along * fold),
            across - far * Mathf.Sin(angle));
    }

    // La de abajo o la de arriba: gira sobre su borde y se afina hacia la punta
    private Vector3 CapEnd(float far, float along, float across, float height, float fold, bool top)
    {
        float angle = EndAngle(along, fold);
        float layer = top ? 0.012f : 0.007f;

        return new Vector3(halfBox + far * Mathf.Cos(angle) + layer * fold,
            height + far * Mathf.Sin(angle) * (top ? -1f : 1f),
            across * (1f - 0.3f * along * fold));
    }

    private float EndAngle(float along, float fold) =>
        Mathf.Max(0f, 90f * fold - endCurl * Mathf.Sin(fold * Mathf.PI) * along) * Mathf.Deg2Rad;

    // Ondas suaves y, encima, quiebres marcados como los de un papel que ya se usó
    private static float Noise(float x, float s)
    {
        float wave = Mathf.PerlinNoise(x * 3.5f + 11.7f, s * 3.5f + 3.1f) - 0.5f;
        float fold = Mathf.Abs(Mathf.PerlinNoise((x + s) * 5f + 5.3f, (s - x * 0.4f) * 5f + 17.9f) - 0.5f);
        return wave + fold * 1.2f - 0.2f;
    }
}
