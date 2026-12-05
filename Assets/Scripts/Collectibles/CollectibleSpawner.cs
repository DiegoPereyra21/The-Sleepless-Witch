using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Collectibles
{
    [Serializable]
    public class SpawnEntry
    {
        public GameObject prefab;
        [Min(0)] public int amount = 5;
        public float groundOffset = 0f;
        [Tooltip("Es un árbol: no nace donde un bloqueo es solo para árboles (el claro de las hadas)")]
        public bool isTree = false;
        [Tooltip("Gira cada uno al azar sobre su eje vertical, para que no queden todos mirando igual")]
        public bool randomYaw = false;
    }

    public class CollectibleSpawner : MonoBehaviour
    {
        [SerializeField] private Vector2 areaSize = new Vector2(20f, 20f);
        [SerializeField] private float minSpacing = 2f;
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private float raycastHeight = 50f;
        [SerializeField] private bool alignToTerrainNormal = false;
        [Tooltip("No nace nada en pendientes más empinadas que esto (barrancos y paredes)")]
        [SerializeField, Range(0f, 90f)] private float maxSlope = 40f;
        private int maxAttemptsPerItem = 30;
        [SerializeField] private List<SpawnEntry> entries = new List<SpawnEntry>();
        private readonly List<Vector3> spawnedPositions = new List<Vector3>();

        // Cuántos spawners siguen repartiendo: la pantalla de carga espera a que sea 0
        public static int Pending { get; private set; }

        // Se reparte de a poco por cuadro para no congelar la escena al arrancar
        private const float FrameBudgetMs = 3f;

        private void Start()
        {
            StartCoroutine(SpawnRoutine());
        }

        private void OnDisable()
        {
            if (running) { running = false; Pending = Mathf.Max(0, Pending - 1); }
        }

        private bool running;

        private System.Collections.IEnumerator SpawnRoutine()
        {
            running = true;
            Pending++;
            var clock = System.Diagnostics.Stopwatch.StartNew();

            foreach (var entry in entries)
            {
                if (entry.prefab == null) continue;

                int retries = 0;
                for (int i = 0; i < entry.amount; i++)
                {
                    if (TryGetValidPosition(entry, out Vector3 pos, out Vector3 normal))
                    {
                        spawnedPositions.Add(pos);

                        Vector3 spawnPos = pos + Vector3.up * entry.groundOffset;

                        Quaternion rotation = alignToTerrainNormal
                            ? Quaternion.FromToRotation(Vector3.up, normal)
                            : Quaternion.identity;

                        if (entry.randomYaw)
                        {
                            Quaternion baseRotation = rotation;
                            bool placed = false;
                            for (int turn = 0; turn < 8 && !placed; turn++)
                            {
                                rotation = baseRotation * Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
                                placed = !Overlaps(entry.prefab, spawnPos, rotation);
                            }
                            if (!placed)
                            {
                                spawnedPositions.RemoveAt(spawnedPositions.Count - 1);
                                if (retries++ < 40) i--;
                                continue;
                            }
                        }

                        else if (!entry.isTree && Overlaps(entry.prefab, spawnPos, rotation))
                        {
                            spawnedPositions.RemoveAt(spawnedPositions.Count - 1);
                            if (retries++ < 40) i--;
                            continue;
                        }

                        Instantiate(entry.prefab, spawnPos, rotation, transform);
                    }

                    if (clock.Elapsed.TotalMilliseconds > FrameBudgetMs)
                    {
                        yield return null;
                        clock.Restart();
                    }
                }
            }

            if (running) { running = false; Pending = Mathf.Max(0, Pending - 1); }
        }

        // Que lo recién nacido no atraviese lápidas, rejas ni muebles
        private static bool Overlaps(GameObject prefab, Vector3 position, Quaternion rotation)
        {
            MeshFilter filter = prefab.GetComponentInChildren<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) return false;

            Matrix4x4 world = Matrix4x4.TRS(position, rotation, Vector3.one) * filter.transform.localToWorldMatrix;
            Bounds local = filter.sharedMesh.bounds;
            Vector3 scale = world.lossyScale;
            Vector3 half = new Vector3(local.extents.x * Mathf.Abs(scale.x), local.extents.y * Mathf.Abs(scale.y), local.extents.z * Mathf.Abs(scale.z)) * 1.04f;

            foreach (Collider other in Physics.OverlapBox(world.MultiplyPoint3x4(local.center), half, world.rotation))
                if (!(other is TerrainCollider)) return true;

            return false;
        }

        private bool TryGetValidPosition(SpawnEntry entry, out Vector3 result, out Vector3 normal)
        {
            for (int attempt = 0; attempt < maxAttemptsPerItem; attempt++)
            {
                if (!TryGetGroundPoint(out Vector3 candidate, out Vector3 candidateNormal)) continue;
                if (Vector3.Angle(candidateNormal, Vector3.up) > maxSlope) continue;
                if (SpawnBlocker.Blocks(candidate, entry.isTree)) continue;
                if (!SpawnRules.Allows(entry.prefab, candidate)) continue;

                bool valid = true;
                foreach (var pos in spawnedPositions)
                {
                    if (Vector3.Distance(candidate, pos) < minSpacing)
                    {
                        valid = false;
                        break;
                    }
                }

                if (valid)
                {
                    result = candidate;
                    normal = candidateNormal;
                    return true;
                }
            }

            result = Vector3.zero;
            normal = Vector3.up;
            return false;
        }

        private bool TryGetGroundPoint(out Vector3 point, out Vector3 normal)
        {
            float x = UnityEngine.Random.Range(-areaSize.x * 0.5f, areaSize.x * 0.5f);
            float z = UnityEngine.Random.Range(-areaSize.y * 0.5f, areaSize.y * 0.5f);
            Vector3 origin = transform.position + new Vector3(x, raycastHeight, z);

            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, raycastHeight * 2f, groundLayer))
            {
                point = hit.point;
                normal = hit.normal;
                return true;
            }

            point = Vector3.zero;
            normal = Vector3.up;
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(transform.position, new Vector3(areaSize.x, 0.1f, areaSize.y));
        }
    }
}