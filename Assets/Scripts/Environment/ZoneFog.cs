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
    [Tooltip("Multiplica el espesor de todas las zonas: más de 1 cierra más la niebla lejana")]
    [SerializeField, Min(0f)] private float densityScale = 1.25f;

    [Header("Bancos de bruma")]
    [Tooltip("Lado de la grilla con la altura del terreno que usan los bancos para no cortarse contra el suelo")]
    [SerializeField, Range(64, 1024)] private int groundResolution = 512;

    private static readonly int GroundTextureId = Shader.PropertyToID("_NieblaGround");
    private static readonly int GroundRectId = Shader.PropertyToID("_NieblaGroundRect");
    private static readonly int GroundOnId = Shader.PropertyToID("_NieblaGroundOn");

    private Color baseColor;
    private bool started;
    private Texture2D groundMap;

    private void Start()
    {
        baseColor = RenderSettings.fogColor;
        DayNightLighting.FogDrivenElsewhere = true;
        RenderSettings.fogDensity = forestDensity * densityScale;
        BakeGround();
        started = true;
    }

    // Los bancos son planos grandes: donde cruzan el terreno se veía una raya dura. El shader lee esta
    // grilla para disolverse cerca del suelo
    private void BakeGround()
    {
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null)
        {
            Shader.SetGlobalFloat(GroundOnId, 0f);
            return;
        }

        Vector3 origin = terrain.GetPosition();
        Vector3 size = terrain.terrainData.size;
        int count = groundResolution;
        float[] heights = new float[count * count];

        groundMap = new Texture2D(count, count, TextureFormat.RHalf, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.DontSave
        };

        for (int z = 0; z < count; z++)
        {
            for (int x = 0; x < count; x++)
            {
                Vector3 point = new Vector3(
                    origin.x + (x + 0.5f) / count * size.x, 0f, origin.z + (z + 0.5f) / count * size.z);
                heights[z * count + x] = origin.y + terrain.SampleHeight(point);
            }
        }

        // El rojo guarda la altura
        Color[] pixels = new Color[heights.Length];
        for (int i = 0; i < heights.Length; i++) pixels[i] = new Color(heights[i], 0f, 0f, 1f);

        groundMap.SetPixels(pixels);
        groundMap.Apply(false, true);

        Shader.SetGlobalTexture(GroundTextureId, groundMap);
        Shader.SetGlobalVector(GroundRectId, new Vector4(origin.x, origin.z, 1f / size.x, 1f / size.z));
        Shader.SetGlobalFloat(GroundOnId, 1f);
    }

    private void Update()
    {
        if (!started) return;

        Camera view = Camera.main;
        if (view == null) return;

        Vector3 eye = view.transform.position;
        // De día la bruma es más clara y ligera; el color de cada zona se mezcla sobre esa base
        float dayDensity = DayNightLighting.Active ? DayNightLighting.FogDensityScale : 1f;
        Color fogBase = DayNightLighting.Active ? DayNightLighting.FogColor : baseColor;
        float density = forestDensity * densityScale * dayDensity;
        Color tint = Color.white;

        foreach (Zone zone in zones)
        {
            float distance = new Vector2(eye.x - zone.center.x, eye.z - zone.center.y).magnitude;
            float weight = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(zone.radius, zone.radius + zone.blend, distance));
            if (weight <= 0f) continue;

            density = Mathf.Lerp(density, zone.density * densityScale * dayDensity, weight);
            tint = Color.Lerp(tint, zone.tint, weight);
        }

        float step = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, density, step);
        RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, fogBase * tint, step);
    }

    private void OnDisable()
    {
        if (!started) return;

        DayNightLighting.FogDrivenElsewhere = false;
        RenderSettings.fogDensity = forestDensity * densityScale;
        RenderSettings.fogColor = baseColor;
    }

    private void OnDestroy()
    {
        Shader.SetGlobalFloat(GroundOnId, 0f);
        if (groundMap != null) Destroy(groundMap);
    }
}
