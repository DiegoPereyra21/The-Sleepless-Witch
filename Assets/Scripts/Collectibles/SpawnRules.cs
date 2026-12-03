using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Collectibles
{
    [Serializable]
    public class SpawnRule
    {
        public GameObject prefab;

        [Tooltip("Solo nace dentro de alguna de estas zonas. Vacío: en cualquier parte")]
        public string[] onlyIn;

        [Tooltip("No nace dentro de ninguna de estas zonas")]
        public string[] notIn;
    }

    // Dice en qué zonas puede nacer cada recolectable. Lo consultan los CollectibleSpawner
    public class SpawnRules : MonoBehaviour
    {
        [SerializeField] private List<SpawnRule> rules = new List<SpawnRule>();

        private static readonly List<SpawnRules> active = new List<SpawnRules>();

        private void OnEnable() => active.Add(this);
        private void OnDisable() => active.Remove(this);

        public static bool Allows(GameObject prefab, Vector3 point)
        {
            if (SpawnZone.Flooded(point)) return false;

            foreach (var set in active)
            {
                foreach (var rule in set.rules)
                {
                    if (rule.prefab != prefab) continue;
                    if (!RuleAllows(rule, point)) return false;
                }
            }
            return true;
        }

        private static bool RuleAllows(SpawnRule rule, Vector3 point)
        {
            if (rule.notIn != null)
            {
                foreach (var zone in rule.notIn)
                    if (SpawnZone.InZone(zone, point)) return false;
            }

            if (rule.onlyIn == null || rule.onlyIn.Length == 0) return true;

            foreach (var zone in rule.onlyIn)
                if (SpawnZone.InZone(zone, point)) return true;
            return false;
        }
    }
}
