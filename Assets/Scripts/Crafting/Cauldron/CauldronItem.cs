using UnityEngine;

// Un ingrediente flotando junto al caldero, con todas sus unidades: cada click saca una
public class CauldronItem : MonoBehaviour, IClickTarget
{
    private const float PulseTime = 0.35f;

    private CauldronView cauldron;
    private InteractableOutline outline;
    private SpriteRenderer aura;
    private float auraAlpha;
    private float changedAt;
    private float pulseStart;

    public ItemKey Key { get; private set; }
    public int Count { get; private set; }
    public int Place { get; private set; }
    // Lo que se balancea y gira, sin arrastrar al resplandor
    public Transform Visual { get; private set; }
    public InteractableOutline Outline => outline;
    public string HoverText => GameText.Pick($"Sacar {Key.DisplayName}", $"Take out {Key.DisplayName}");

    public void Init(ItemKey key, CauldronView owner, int place, Transform visual, SpriteRenderer glow, float size)
    {
        Key = key;
        cauldron = owner;
        Place = place;
        Visual = visual;
        aura = glow;
        auraAlpha = glow.color.a;
        outline = GetComponentInChildren<InteractableOutline>();

        SphereCollider area = gameObject.AddComponent<SphereCollider>();
        area.radius = size * 0.5f;
    }

    public void SetCount(int count)
    {
        if (count == Count) return;

        // Recién llegado crece desde chico; si cambia la cantidad, da un saltito
        pulseStart = Count == 0 ? 0.3f : 1.25f;
        changedAt = Time.time;
        Count = count;
    }

    // Escala del momento
    public float Pulse() => Mathf.Lerp(pulseStart, 1f, Mathf.SmoothStep(0f, 1f, (Time.time - changedAt) / PulseTime));

    public void SetAura(float strength)
    {
        Color color = aura.color;
        color.a = auraAlpha * strength;
        aura.color = color;
    }

    // Siempre de frente y por detrás del modelo
    public void FaceAura(Camera view)
    {
        Vector3 away = (transform.position - view.transform.position).normalized;
        float depth = transform.lossyScale.y * cauldron.ItemSize * 0.6f;
        aura.transform.SetPositionAndRotation(transform.position + away * depth, view.transform.rotation);
    }

    public void Click() => cauldron.TakeOut(this);

    public void SetHovered(bool hovered)
    {
        if (outline != null) outline.SetHighlighted(hovered);
    }
}
