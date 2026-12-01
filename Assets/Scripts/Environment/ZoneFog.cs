using System;
using UnityEngine;

// La niebla de afuera cambia según el lugar: más espesa en el pantano y el cementerio, más suave
// sobre las lagunas y en el claro de la casa. Los cambios son graduales, sin saltos al caminar.
// Adentro la apaga IndoorFogDisabler; esto solo ajusta cuánta hay y de qué color
public class ZoneFog : MonoBehaviour
{
    [Serializable]
    private class Zone
    {
        public string label;
        [Tooltip("Centro en el mapa (x, z)")]
        public Vector2 center;
        [Tooltip("Hasta aquí la zona manda por completo")]
        public float radius = 60f;
        [Tooltip("Distancia en la que se mezcla con el resto del bosque")]
        public float blend = 50f;
        [Tooltip("Espesor de la niebla en la zona (exponencial al cuadrado)")]
        public float density = 0.005f;
        [Tooltip("Cuánto cambia el color de la niebla: 1 = el del bosque")]
        public Color tint = Color.white;
    }

    [Tooltip("Espesor en el bosque, donde ninguna zona manda")]
    [SerializeField] private float forestDensity = 0.0055f;
    [SerializeField] private Zone[] zones;
    [Tooltip("Qué tan rápido sigue al cambio de zona")]
    [SerializeField, Min(0.01f)] private float followSpeed = 0.8f;

    private Color baseColor;
    private bool started;

    private void Start()
    {
        baseColor = RenderSettings.fogColor;
        RenderSettings.fogDensity = forestDensity;
        started = true;
    }

    private void Update()
    {
        if (!started) return;

        Camera view = Camera.main;
        if (view == null) return;

        Vector3 eye = view.transform.position;
        float density = forestDensity;
        Color tint = Color.white;

        foreach (Zone zone in zones)
        {
            float distance = new Vector2(eye.x - zone.center.x, eye.z - zone.center.y).magnitude;
            float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(zone.radius, zone.radius + zone.blend, distance));
            if (weight <= 0f) continue;

            density = Mathf.Lerp(density, zone.density, weight);
            tint = Color.Lerp(tint, zone.tint, weight);
        }

        float step = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, density, step);
        RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, baseColor * tint, step);
    }

    private void OnDisable()
    {
        if (!started) return;

        RenderSettings.fogDensity = forestDensity;
        RenderSettings.fogColor = baseColor;
    }
}
