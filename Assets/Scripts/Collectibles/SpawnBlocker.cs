using System.Collections.Generic;
using UnityEngine;

namespace Game.Collectibles
{
    // Marca un lugar ocupado (el tronco y las raíces de un árbol) para que no aparezcan recolectables ahí
    public class SpawnBlocker : MonoBehaviour
    {
        [Tooltip("Radio ocupado alrededor del objeto, en unidades locales")]
        [SerializeField, Min(0f)] private float radius = 4f;

        [Tooltip("Solo impide que nazcan árboles (los frutales): lo demás puede aparecer ahí")]
        [SerializeField] private bool treesOnly;

        private static readonly List<SpawnBlocker> active = new List<SpawnBlocker>();

        private void OnEnable() => active.Add(this);
        private void OnDisable() => active.Remove(this);

        // Solo se compara en horizontal: la altura la pone el terreno
        public static bool Blocks(Vector3 point, bool isTree = false)
        {
            foreach (var blocker in active)
            {
                if (blocker.treesOnly && !isTree) continue;

                Vector3 offset = point - blocker.transform.position;
                float reach = blocker.radius * blocker.transform.lossyScale.x;
                if (offset.x * offset.x + offset.z * offset.z < reach * reach)
                    return true;
            }
            return false;
        }
    }
}
