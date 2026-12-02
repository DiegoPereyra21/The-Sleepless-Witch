using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pone sapitos en una laguna: los reparte entre la orilla y el agua y les da los
/// puntos a los que ir. Se coloca en el objeto de la laguna (el que tiene la malla del agua).
/// </summary>
[DisallowMultipleComponent]
public class PondFrogColony : MonoBehaviour
{
    [Header("Sapos")]
    [SerializeField] private PondFrog frogPrefab;
    [SerializeField, Min(0)] private int frogCount = 5;
    [Tooltip("Variación del tamaño de cada sapo respecto del prefab")]
    [SerializeField] private Vector2 sizeVariation = new Vector2(0.75f, 1.3f);
    [Tooltip("Cuántos nacen ya dentro del agua, del total")]
    [SerializeField, Range(0f, 1f)] private float startInWater = 0.3f;

    [Header("Zona")]
    [Tooltip("Hasta qué distancia del agua se alejan los sapos por la orilla")]
    [SerializeField, Min(1f)] private float shoreWidth = 6f;
    [Tooltip("Qué tan por debajo del agua tiene que estar el piso para contar como agua (nadan)")]
    [SerializeField, Min(0.01f)] private float minWaterDepth = 0.2f;
    [Tooltip("Cuánto puede subir la orilla sobre el agua para que sea camino de sapos")]
    [SerializeField, Min(0.1f)] private float maxBankHeight = 1.2f;
    [SerializeField, Range(0.5f, 1f)] private float minGroundNormalY = 0.82f;
    [SerializeField, Min(0.5f)] private float gridStep = 1.5f;

    [Header("Capas")]
    [SerializeField] private LayerMask groundLayer = 1 << 7;
    [Tooltip("Lo que frena a un sapo: rocas, troncos, árboles. No cuenta el piso, el jugador ni los coleccionables")]
    [SerializeField] private LayerMask obstacleLayers = ~((1 << 2) | (1 << 4) | (1 << 5) | (1 << 6) | (1 << 7) | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11));

    private readonly List<Vector3> waterPoints = new List<Vector3>();
    private readonly List<Vector3> shorePoints = new List<Vector3>();
    private readonly List<PondFrog> frogs = new List<PondFrog>();
    private float waterY;

    public float WaterY => waterY;
    public float MinWaterDepth => minWaterDepth;
    public LayerMask GroundLayer => groundLayer;
    public bool HasZone => waterPoints.Count > 0 && shorePoints.Count > 0;

    private void Start()
    {
        MeshRenderer water = GetComponent<MeshRenderer>();
        if (frogPrefab == null || water == null)
        {
            enabled = false;
            return;
        }

        BuildZone(water.bounds);
        if (!HasZone)
            return;

        for (int i = 0; i < frogCount; i++)
        {
            bool inWater = Random.value < startInWater;
            Vector3 point = Pick(inWater ? waterPoints : shorePoints);
            PondFrog frog = Instantiate(frogPrefab, point, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
            frog.name = frogPrefab.name + "_" + (i + 1);
            frog.transform.localScale *= Random.Range(sizeVariation.x, sizeVariation.y);
            frog.Setup(this);
            frogs.Add(frog);
        }
    }

    private void BuildZone(Bounds bounds)
    {
        waterY = bounds.center.y;

        float margin = shoreWidth + gridStep;
        int nx = Mathf.CeilToInt((bounds.size.x + margin * 2f) / gridStep);
        int nz = Mathf.CeilToInt((bounds.size.z + margin * 2f) / gridStep);
        float x0 = bounds.min.x - margin;
        float z0 = bounds.min.z - margin;

        // 0 nada, 1 agua, 2 tierra transitable
        byte[,] cells = new byte[nx, nz];
        Vector3[,] ground = new Vector3[nx, nz];
        Rect surface = Rect.MinMaxRect(bounds.min.x, bounds.min.z, bounds.max.x, bounds.max.z);

        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                float x = x0 + (ix + 0.5f) * gridStep;
                float z = z0 + (iz + 0.5f) * gridStep;
                if (!Physics.Raycast(new Vector3(x, waterY + 40f, z), Vector3.down, out RaycastHit hit, 120f, groundLayer, QueryTriggerInteraction.Ignore))
                    continue;

                ground[ix, iz] = hit.point;
                float depth = waterY - hit.point.y;
                if (depth >= minWaterDepth)
                {
                    if (surface.Contains(new Vector2(x, z)))
                        cells[ix, iz] = 1;
                }
                else if (-depth <= maxBankHeight && hit.normal.y >= minGroundNormalY)
                {
                    cells[ix, iz] = 2;
                }
            }
        }

        int reach = Mathf.CeilToInt(shoreWidth / gridStep);
        float reachSqr = shoreWidth * shoreWidth;
        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                if (cells[ix, iz] == 1)
                {
                    waterPoints.Add(new Vector3(x0 + (ix + 0.5f) * gridStep, waterY, z0 + (iz + 0.5f) * gridStep));
                }
                else if (cells[ix, iz] == 2 && NearWater(cells, ix, iz, reach, reachSqr))
                {
                    shorePoints.Add(ground[ix, iz]);
                }
            }
        }
    }

    private bool NearWater(byte[,] cells, int ix, int iz, int reach, float reachSqr)
    {
        int nx = cells.GetLength(0);
        int nz = cells.GetLength(1);
        for (int dx = -reach; dx <= reach; dx++)
        {
            int x = ix + dx;
            if (x < 0 || x >= nx)
                continue;
            for (int dz = -reach; dz <= reach; dz++)
            {
                int z = iz + dz;
                if (z < 0 || z >= nz || cells[x, z] != 1)
                    continue;
                if ((dx * dx + dz * dz) * gridStep * gridStep <= reachSqr)
                    return true;
            }
        }
        return false;
    }

    private Vector3 Pick(List<Vector3> points)
    {
        Vector3 p = points[Random.Range(0, points.Count)];
        Vector2 jitter = Random.insideUnitCircle * (gridStep * 0.45f);
        p.x += jitter.x;
        p.z += jitter.y;
        return p;
    }

    /// <summary>Busca a dónde puede ir un sapo desde <paramref name="from"/>. Devuelve false si no encontró nada libre.</summary>
    public bool TryPickDestination(Vector3 from, bool wantWater, float minDistance, float maxDistance, Vector3? awayFrom, out Vector3 destination)
    {
        List<Vector3> list = wantWater ? waterPoints : shorePoints;
        destination = from;
        if (list.Count == 0)
            return false;

        float bestScore = float.NegativeInfinity;
        bool found = false;
        for (int i = 0; i < 12; i++)
        {
            Vector3 candidate = Pick(list);
            Vector3 flat = candidate - from;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance < minDistance || distance > maxDistance)
                continue;
            if (!PathIsClear(from, candidate))
                continue;

            float score = Random.value;
            if (awayFrom.HasValue)
            {
                Vector3 fromThreat = candidate - awayFrom.Value;
                fromThreat.y = 0f;
                score = fromThreat.magnitude;
            }

            if (score > bestScore)
            {
                bestScore = score;
                destination = candidate;
                found = true;
                if (!awayFrom.HasValue)
                    break;
            }
        }
        return found;
    }

    public bool PathIsClear(Vector3 from, Vector3 to)
    {
        Vector3 start = from + Vector3.up * 0.3f;
        Vector3 end = to + Vector3.up * 0.3f;
        return !Physics.Linecast(start, end, obstacleLayers, QueryTriggerInteraction.Ignore);
    }

    public bool IsBlockedAhead(Vector3 from, Vector3 direction, float distance)
    {
        return Physics.Raycast(from + Vector3.up * 0.3f, direction, distance, obstacleLayers, QueryTriggerInteraction.Ignore);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.5f);
        foreach (Vector3 p in waterPoints)
            Gizmos.DrawCube(p, new Vector3(0.4f, 0.05f, 0.4f));
        Gizmos.color = new Color(0.4f, 1f, 0.3f, 0.5f);
        foreach (Vector3 p in shorePoints)
            Gizmos.DrawCube(p, new Vector3(0.4f, 0.05f, 0.4f));
    }
#endif
}
