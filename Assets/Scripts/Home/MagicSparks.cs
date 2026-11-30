using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Destellos sueltos por la escena, para lo que se mueve solo dentro de la casa: chispazos y estelas
public class MagicSparks : MonoBehaviour
{
    private const int StarPixels = 64;

    private readonly List<GameObject> alive = new List<GameObject>();
    private Sprite star;

    // size es la medida de aquello que los suelta
    public void Burst(Vector3 center, float size, int count, Color color)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 direction = Random.onUnitSphere;
            direction.y = Mathf.Abs(direction.y);
            Add(center, direction * (size * Random.Range(0.6f, 1.4f)),
                size * Random.Range(0.12f, 0.28f), Random.Range(0.5f, 0.9f), color);
        }
    }

    // Uno que queda atrás y se apaga cayendo apenas
    public void Trail(Vector3 position, float size, Color color)
    {
        Add(position + Random.insideUnitSphere * (size * 0.25f), Vector3.down * (size * 0.4f),
            size * Random.Range(0.25f, 0.5f), Random.Range(0.35f, 0.6f), color);
    }

    public void Clear()
    {
        StopAllCoroutines();

        foreach (GameObject sparkle in alive)
        {
            if (sparkle != null) Destroy(sparkle);
        }

        alive.Clear();
    }

    private void Add(Vector3 start, Vector3 travel, float scale, float life, Color color)
    {
        if (!isActiveAndEnabled) return;
        if (star == null) star = CreateStarSprite();

        SpriteRenderer sparkle = new GameObject("Destello").AddComponent<SpriteRenderer>();
        sparkle.sprite = star;
        sparkle.color = color;
        sparkle.transform.position = start;
        sparkle.transform.localScale = Vector3.zero;
        alive.Add(sparkle.gameObject);
        StartCoroutine(Fade(sparkle, start, travel, scale, life));
    }

    private IEnumerator Fade(SpriteRenderer sparkle, Vector3 start, Vector3 travel, float scale, float life)
    {
        for (float time = 0f; time < life && sparkle != null; time += Time.deltaTime)
        {
            float progress = time / life;
            float eased = 1f - (1f - progress) * (1f - progress);
            sparkle.transform.position = start + travel * eased;
            sparkle.transform.localScale = Vector3.one * (scale * (1f - progress));

            Camera view = Camera.main;
            if (view != null) sparkle.transform.rotation = view.transform.rotation;
            yield return null;
        }

        if (sparkle == null) yield break;

        alive.Remove(sparkle.gameObject);
        Destroy(sparkle.gameObject);
    }

    // Estrella de cuatro puntas, de 1 unidad. Quien la pide destruye la imagen y su textura
    public static Sprite CreateStarSprite()
    {
        Texture2D texture = new Texture2D(StarPixels, StarPixels, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color[] pixels = new Color[StarPixels * StarPixels];

        for (int y = 0; y < StarPixels; y++)
        {
            for (int x = 0; x < StarPixels; x++)
            {
                float u = Mathf.Abs((x + 0.5f) / StarPixels * 2f - 1f);
                float v = Mathf.Abs((y + 0.5f) / StarPixels * 2f - 1f);
                float rays = Mathf.Clamp01(1f - (Mathf.Sqrt(u) + Mathf.Sqrt(v)));
                float core = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v) * 3f);
                pixels[y * StarPixels + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(rays * 3f + core));
            }
        }

        texture.SetPixels(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, StarPixels, StarPixels), Vector2.one * 0.5f, StarPixels);
    }

    private void OnDisable() => Clear();

    private void OnDestroy()
    {
        if (star == null) return;

        Destroy(star.texture);
        Destroy(star);
    }
}
