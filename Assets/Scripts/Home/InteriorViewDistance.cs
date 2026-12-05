using UnityEngine;

// Desde adentro, lo que se ve del exterior es solo lo que entra por la puerta y las ventanas;
// los objetos pequeños de esa capa a lo lejos no se distinguen y se dejan de dibujar
public class InteriorViewDistance : MonoBehaviour
{
    [SerializeField] private string layerName = "Collectible";
    [SerializeField] private float distance = 80f;

    private int layer;
    private Camera applied;

    private void Awake()
    {
        layer = LayerMask.NameToLayer(layerName);
    }

    private void OnEnable()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (progress == null) return;

        progress.OnWentOutside += Refresh;
        progress.OnWentInside += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (progress != null)
        {
            progress.OnWentOutside -= Refresh;
            progress.OnWentInside -= Refresh;
        }

        Apply(applied, 0f);
        applied = null;
    }

    private void Refresh()
    {
        if (layer < 0) return;

        bool outside = GameProgressManager.Instance.IsOutside;
        Camera cam = Camera.main;

        // Si la cámara principal cambió, la anterior vuelve a dibujar todo
        if (applied != null && applied != cam)
        {
            Apply(applied, 0f);
            applied = null;
        }

        if (cam == null) return;

        Apply(cam, outside ? 0f : distance);
        applied = cam;
    }

    private void Apply(Camera cam, float value)
    {
        if (cam == null || layer < 0) return;

        float[] distances = cam.layerCullDistances;
        distances[layer] = value;
        cam.layerCullDistances = distances;
    }
}
