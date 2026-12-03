using System.Collections.Generic;
using UnityEngine;

namespace Game.Collectibles
{
    // Un lugar del mapa con nombre (el cementerio, las lagunas, el pantano, el claro de las hadas) para
    // decidir dónde puede nacer cada recolectable. Varias zonas pueden compartir el mismo nombre
    public class SpawnZone : MonoBehaviour
    {
        public enum Shape { Ellipse, Rect }

        [SerializeField] private string zoneName = "Zona";
        [SerializeField] private Shape shape = Shape.Ellipse;

        [Tooltip("Ancho (x) y largo (z) total de la zona, en metros")]
        [SerializeField] private Vector2 size = new Vector2(60f, 60f);

        [Tooltip("Si la zona tiene agua: por debajo de este nivel no nace nada. Un valor muy bajo la desactiva")]
        [SerializeField] private float waterLevel = -1000f;

        private static readonly List<SpawnZone> active = new List<SpawnZone>();

        private void OnEnable() => active.Add(this);
        private void OnDisable() => active.Remove(this);

        // Solo se compara en horizontal: la altura la pone el terreno
        public bool Contains(Vector3 point)
        {
            Vector3 offset = point - transform.position;
            float halfX = Mathf.Max(0.01f, size.x * 0.5f);
            float halfZ = Mathf.Max(0.01f, size.y * 0.5f);

            if (shape == Shape.Rect)
                return Mathf.Abs(offset.x) <= halfX && Mathf.Abs(offset.z) <= halfZ;

            float nx = offset.x / halfX;
            float nz = offset.z / halfZ;
            return nx * nx + nz * nz <= 1f;
        }

        public static bool InZone(string zoneName, Vector3 point)
        {
            foreach (var zone in active)
                if (zone.zoneName == zoneName && zone.Contains(point))
                    return true;
            return false;
        }

        // Bajo el agua de una laguna no crece nada
        public static bool Flooded(Vector3 point)
        {
            foreach (var zone in active)
                if (zone.waterLevel > -500f && point.y < zone.waterLevel + 0.25f && zone.Contains(point))
                    return true;
            return false;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.9f);
            if (shape == Shape.Rect)
            {
                Gizmos.DrawWireCube(transform.position, new Vector3(size.x, 0.2f, size.y));
                return;
            }

            const int steps = 48;
            Vector3 previous = transform.position + new Vector3(size.x * 0.5f, 0f, 0f);
            for (int i = 1; i <= steps; i++)
            {
                float angle = i / (float)steps * Mathf.PI * 2f;
                Vector3 next = transform.position + new Vector3(Mathf.Cos(angle) * size.x * 0.5f, 0f, Mathf.Sin(angle) * size.y * 0.5f);
                Gizmos.DrawLine(previous, next);
                previous = next;
            }
        }
    }
}
