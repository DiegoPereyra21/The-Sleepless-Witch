using System.Collections.Generic;
using TMPro;
using UnityEngine;

// El lugar de un ingrediente en la mesa: muestra cuánto hay en la despensa y deja sacarlo
public class IngredientSlot : MonoBehaviour, IDragSource, ICraftingPart
{
    [SerializeField] private ItemData item;
    [SerializeField] private ItemState state;

    [Header("Aspecto")]
    [Tooltip("Medida del lado más largo de cada modelo")]
    [SerializeField, Min(0.05f)] private float itemSize = 0.6f;
    [Tooltip("Dónde se apoya cada unidad visible. Su cantidad es el máximo de modelos")]
    [SerializeField] private Vector3[] places = { Vector3.zero };
    [SerializeField] private TextMeshPro countLabel;
    [Tooltip("Material del modelo atenuado que queda cuando no hay stock")]
    [SerializeField] private Material emptyMaterial;
    [Tooltip("Cuánto crece lo que se señala, para verlo mejor")]
    [SerializeField, Min(1f)] private float hoverScale = 1.15f;
    [Tooltip("Cuánto se acerca a la cámara lo que se señala, para que el estante de arriba no lo tape")]
    [SerializeField, Min(0f)] private float hoverPull = 1.5f;
    [SerializeField, Min(0.01f)] private float hoverTime = 0.12f;

    private static readonly Color Available = Color.white;
    private static readonly Color Missing = new Color(1f, 1f, 1f, 0.4f);

    private readonly List<Transform> visuals = new List<Transform>();
    private readonly List<InteractableOutline> outlines = new List<InteractableOutline>();
    private Transform emptyVisual;
    private Transform dragged;
    private CraftingService service;
    private bool pointed;
    private float zoom;
    private int incoming; // vienen del canasto: ya están en la despensa pero todavía no llegaron a la vista

    public ItemKey Key => new ItemKey(item, state);
    public bool CanDrag => Count > 0;
    public string HoverText => $"{Key.DisplayName}  x{Count}";

    // Contornos de los modelos que se están viendo (para que el tutorial los haga titilar)
    public IReadOnlyList<InteractableOutline> Outlines => outlines;

    private int Count => service != null ? Mathf.Max(0, service.Pantry.Count(Key) - incoming) : 0;

    // Cuántas unidades se ven como disponibles
    public int ShownCount => Count;

    // Reserva unidades que están en camino: no se muestran hasta Receive
    public void Expect(int amount)
    {
        incoming += amount;
        Refresh();
    }

    public void Receive()
    {
        if (incoming <= 0) return;

        incoming--;
        Refresh();
    }

    // Un modelo igual a los del estante, para quien lo traiga volando
    public Transform CreateVisual() => CraftingModels.Create(Key, transform, itemSize);

    // Dónde se apoya la unidad con ese número; pasadas las visibles, en el último lugar
    public Vector3 PlaceFor(int index) => places.Length > 0
        ? transform.TransformPoint(places[Mathf.Clamp(index, 0, places.Length - 1)])
        : transform.position;

    public void Bind(CraftingService craftingService)
    {
        service = craftingService;
        service.Pantry.OnChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (service != null) service.Pantry.OnChanged -= Refresh;
    }

    public void Click() => service.AddToCauldron(Key);

    public void SetHovered(bool hovered)
    {
        pointed = hovered;

        foreach (InteractableOutline outline in outlines)
        {
            if (outline != null) outline.SetHighlighted(hovered);
        }
    }

    // Lo señalado se agranda; sin stock también, para reconocer qué falta
    private void Update()
    {
        float target = pointed ? 1f : 0f;
        if (zoom == target) return;

        zoom = Mathf.MoveTowards(zoom, target, Time.deltaTime / hoverTime);
        ApplyZoom();
    }

    private void ApplyZoom()
    {
        float eased = Mathf.SmoothStep(0f, 1f, zoom);
        Vector3 scale = Vector3.one * Mathf.Lerp(1f, hoverScale, eased);

        for (int i = 0; i < visuals.Count && i < places.Length; i++)
        {
            visuals[i].localScale = scale;
            visuals[i].localPosition = Pulled(places[i], eased);
        }

        if (emptyVisual != null)
        {
            emptyVisual.localScale = scale;
            emptyVisual.localPosition = Pulled(places.Length > 0 ? places[0] : Vector3.zero, eased);
        }
    }

    // El lugar acercado a la cámara por su línea de visión: en pantalla casi no se corre
    private Vector3 Pulled(Vector3 place, float amount)
    {
        Camera view = Camera.main;
        if (amount <= 0f || view == null) return place;

        Vector3 towards = (view.transform.position - transform.TransformPoint(place)).normalized;
        return place + transform.InverseTransformVector(towards * (hoverPull * amount));
    }

    public Transform BeginDrag()
    {
        // Se agarra un modelo que se esté viendo: los ocultos son de reserva
        int index = visuals.Count - 1;
        while (index >= 0 && !visuals[index].gameObject.activeSelf) index--;
        if (index < 0) return null;

        dragged = visuals[index];
        visuals.RemoveAt(index);
        dragged.SetParent(null, true);
        Refresh();
        return dragged;
    }

    public void EndDrag()
    {
        if (dragged == null) return;

        // Si el estante ya se rearmó con otro modelo, el que se arrastró sobra
        if (visuals.Count >= places.Length)
        {
            Destroy(dragged.gameObject);
        }
        else
        {
            dragged.SetParent(transform, false);
            dragged.localRotation = Quaternion.identity;
            dragged.localScale = Vector3.one;
            visuals.Add(dragged);
        }

        dragged = null;
        Refresh();
    }

    private void Refresh()
    {
        if (!Key.IsValid) return;

        int count = Count;
        int onShelf = dragged != null ? count - 1 : count;
        int shown = Mathf.Clamp(onShelf, 0, places.Length);

        while (visuals.Count < shown)
        {
            Transform visual = CraftingModels.Create(Key, transform, itemSize);
            if (visual == null) break;
            visuals.Add(visual);
        }

        outlines.Clear();

        for (int i = 0; i < visuals.Count; i++)
        {
            bool visible = i < shown;
            visuals[i].gameObject.SetActive(visible);
            if (!visible) continue;

            InteractableOutline outline = visuals[i].GetComponentInChildren<InteractableOutline>();
            if (outline != null) outlines.Add(outline);
        }

        ShowEmpty(count == 0);
        ApplyZoom();

        if (countLabel != null)
        {
            countLabel.text = count.ToString();
            countLabel.color = count > 0 ? Available : Missing;
        }
    }

    private void ShowEmpty(bool show)
    {
        if (show && emptyVisual == null && emptyMaterial != null)
        {
            emptyVisual = CraftingModels.Create(Key, transform, itemSize);
            if (emptyVisual == null) return;

            Dim(emptyVisual);
        }

        if (emptyVisual != null) emptyVisual.gameObject.SetActive(show);
    }

    private void Dim(Transform visual)
    {
        foreach (InteractableOutline outline in visual.GetComponentsInChildren<InteractableOutline>(true))
            outline.enabled = false;

        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is ParticleSystemRenderer)
            {
                renderer.enabled = false;
                continue;
            }

            Material[] materials = new Material[renderer.sharedMaterials.Length];
            for (int i = 0; i < materials.Length; i++)
                materials[i] = emptyMaterial;

            renderer.sharedMaterials = materials;
        }

        foreach (Light itemLight in visual.GetComponentsInChildren<Light>(true))
            itemLight.enabled = false;

        foreach (Animator animator in visual.GetComponentsInChildren<Animator>(true))
            animator.enabled = false;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = Color.yellow;
        Gizmos.matrix = transform.localToWorldMatrix;

        foreach (Vector3 place in places)
            Gizmos.DrawWireCube(place + Vector3.up * itemSize * 0.5f, Vector3.one * itemSize);

        Gizmos.matrix = Matrix4x4.identity;
    }
}
