using UnityEngine;

// Los estilos de viñeta que se pueden elegir en las opciones. El orden es el que se guarda:
// uno nuevo va siempre al final.
public class VignetteStyle
{
    public string Spanish { get; private set; }
    public string English { get; private set; }

    // Los colores van como se ven en pantalla; Unity los convierte al pasarlos al material
    private Color edge = Color.black;
    private Color mist = Color.black;
    private Color glow = Color.black;
    private float opacity;
    private float inner;
    private float outer = 1.4f;
    private float wobble;
    private float noiseScale = 3f;
    private float drift;
    private float flicker;
    private float sparkles;
    private float leaves;
    private float halo;

    // El primero no dibuja nada
    public static readonly VignetteStyle[] All =
    {
        new VignetteStyle { Spanish = "Ninguna", English = "None" },
        new VignetteStyle
        {
            Spanish = "Suave", English = "Soft",
            edge = Rgb(8, 6, 10), mist = Rgb(8, 6, 10),
            opacity = 0.9f, inner = 0.5f, outer = 1.45f
        },
        new VignetteStyle
        {
            Spanish = "Crepúsculo", English = "Twilight",
            edge = Rgb(20, 10, 40), mist = Rgb(66, 38, 104), glow = Rgb(255, 214, 140),
            opacity = 0.93f, inner = 0.46f, outer = 1.42f,
            wobble = 0.22f, noiseScale = 2.6f, drift = 0.04f, sparkles = 0.55f
        },
        new VignetteStyle
        {
            Spanish = "Ensueño", English = "Dream",
            edge = Rgb(108, 82, 160), mist = Rgb(205, 180, 235), glow = Rgb(255, 235, 255),
            opacity = 0.55f, inner = 0.65f, outer = 1.5f,
            wobble = 0.55f, noiseScale = 3.2f, drift = 0.09f, sparkles = 1f
        },
        new VignetteStyle
        {
            Spanish = "Vela", English = "Candlelight",
            edge = Rgb(36, 12, 2), mist = Rgb(150, 74, 12), glow = Rgb(255, 150, 45),
            opacity = 0.93f, inner = 0.42f, outer = 1.4f,
            wobble = 0.12f, noiseScale = 2f, drift = 0.12f, flicker = 0.08f, halo = 0.2f
        },
        new VignetteStyle
        {
            Spanish = "Follaje", English = "Foliage",
            edge = Rgb(6, 22, 17), mist = Rgb(24, 66, 42), glow = Rgb(215, 245, 140),
            opacity = 0.75f, inner = 0.6f, outer = 1.45f,
            wobble = 0.15f, noiseScale = 3f, sparkles = 0.7f, leaves = 1f
        }
    };

    public void ApplyTo(Material material)
    {
        material.SetColor("_EdgeColor", edge);
        material.SetColor("_MistColor", mist);
        material.SetColor("_GlowColor", glow);
        material.SetFloat("_Opacity", opacity);
        material.SetFloat("_Inner", inner);
        material.SetFloat("_Outer", outer);
        material.SetFloat("_Wobble", wobble);
        material.SetFloat("_NoiseScale", noiseScale);
        material.SetFloat("_Drift", drift);
        material.SetFloat("_Flicker", flicker);
        material.SetFloat("_Sparkles", sparkles);
        material.SetFloat("_Leaves", leaves);
        material.SetFloat("_Halo", halo);
    }

    private static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);
}
