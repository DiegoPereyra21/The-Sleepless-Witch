using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Al entrar a la casa, lo que venía en el canasto vuela hasta su lugar en la mesa.
// La despensa ya lo tiene desde la puerta: esto solo es cómo se lo ve llegar
public class BasketUnload : MonoBehaviour
{
    [SerializeField] private CraftingTable table;
    [Tooltip("Al sentarse a la mesa lo que falte llega de golpe")]
    [SerializeField] private CraftingRoom room;

    [Header("Salida, respecto de la cámara")]
    [Tooltip("Segundos de espera al llegar, para que la cámara ya esté mirando")]
    [SerializeField, Min(0f)] private float startDelay = 0.4f;
    [SerializeField, Min(0.5f)] private float startDistance = 5f;
    [SerializeField] private float startDrop = 2f;
    [Tooltip("Cuánto se separan a los costados al salir")]
    [SerializeField, Min(0f)] private float startSpread = 1.6f;

    [Header("Vuelo")]
    [SerializeField, Min(0.1f)] private float flightTime = 1.7f;
    [Tooltip("Segundos entre uno y el siguiente")]
    [SerializeField, Min(0f)] private float gap = 0.22f;
    [Tooltip("Altura del arco, en unidades de mundo")]
    [SerializeField, Min(0f)] private float arc = 2.2f;
    [Tooltip("Tamaño al salir respecto del que tiene en la mesa; llega con el de la mesa")]
    [SerializeField, Range(0.2f, 2f)] private float startScale = 0.85f;

    [Header("Destellos y sonido")]
    [SerializeField] private Color sparkleColor = new Color(1f, 0.86f, 0.5f);
    [SerializeField, Min(0.05f)] private float sparkleSize = 0.9f;
    [SerializeField] private AK.Wwise.Event arriveSound;

    private struct Parcel
    {
        public IngredientSlot Slot;
        public Transform Visual;
    }

    private readonly List<IngredientSlot> waiting = new List<IngredientSlot>(); // uno por unidad que falta salir
    private readonly List<Parcel> flying = new List<Parcel>();
    private MagicSparks sparks;

    public bool IsBusy => waiting.Count > 0 || flying.Count > 0;

    // Hacia dónde mirar para verlos llegar
    public Vector3 Focus => table.Cauldron.transform.position;

    private void Awake() => sparks = gameObject.AddComponent<MagicSparks>();

    private void OnEnable()
    {
        if (room != null) room.OnEntered += Finish;
    }

    private void OnDisable()
    {
        if (room != null) room.OnEntered -= Finish;
        // Al cerrarse la escena no queda nada que acomodar
        if (gameObject.scene.isLoaded) Finish();
    }

    // Antes de pasar el canasto a la despensa: la mesa no los muestra hasta que lleguen
    public void Hold(IReadOnlyDictionary<ItemKey, int> items)
    {
        Finish();

        foreach (KeyValuePair<ItemKey, int> pair in items)
        {
            IngredientSlot slot = table.FindSlot(pair.Key);
            if (slot == null) continue;

            slot.Expect(pair.Value);
            for (int i = 0; i < pair.Value; i++)
                waiting.Add(slot);
        }
    }

    // Los hace salir de a uno desde donde está mirando Faunita
    public void Send()
    {
        if (waiting.Count > 0) StartCoroutine(SendRoutine());
    }

    // Todo a su lugar sin esperar
    public void Finish()
    {
        StopAllCoroutines();

        foreach (Parcel parcel in flying)
        {
            if (parcel.Visual != null) Destroy(parcel.Visual.gameObject);
            if (parcel.Slot != null) parcel.Slot.Receive();
        }

        foreach (IngredientSlot slot in waiting)
        {
            if (slot != null) slot.Receive();
        }

        flying.Clear();
        waiting.Clear();
    }

    private IEnumerator SendRoutine()
    {
        yield return new WaitForSeconds(startDelay);

        for (int i = 0; waiting.Count > 0; i++)
        {
            IngredientSlot slot = waiting[0];
            waiting.RemoveAt(0);
            StartCoroutine(Fly(slot, i));
            yield return new WaitForSeconds(gap);
        }
    }

    private IEnumerator Fly(IngredientSlot slot, int order)
    {
        Camera view = Camera.main;
        Transform visual = view != null ? slot.CreateVisual() : null;

        if (visual == null)
        {
            slot.Receive();
            yield break;
        }

        // Se reparten a los costados para no salir todos del mismo punto
        float side = Mathf.Repeat(order * 0.618f, 1f) - 0.5f;
        Vector3 forward = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 start = view.transform.position + forward * startDistance
            + right * (side * startSpread * 2f) + Vector3.down * startDrop;

        int ahead = flying.FindAll(parcel => parcel.Slot == slot).Count;
        Vector3 end = slot.PlaceFor(slot.ShownCount + ahead);

        Parcel own = new Parcel { Slot = slot, Visual = visual };
        flying.Add(own);

        Vector3 control = Vector3.Lerp(start, end, 0.45f) + Vector3.up * arc + right * (side * startSpread * 2f);
        Quaternion upright = visual.rotation;
        float trail = 0f;
        sparks.Burst(start, sparkleSize, 6, sparkleColor);

        for (float time = 0f; time < flightTime; time += Time.deltaTime)
        {
            float progress = Mathf.SmoothStep(0f, 1f, time / flightTime);
            Vector3 first = Vector3.Lerp(start, control, progress);
            Vector3 second = Vector3.Lerp(control, end, progress);

            visual.position = Vector3.Lerp(first, second, progress);
            visual.rotation = Quaternion.AngleAxis((1f - progress) * 360f, Vector3.up) * upright;
            // Aparece creciendo y toma el tamaño del estante al llegar
            float appear = Mathf.Clamp01(time / 0.25f);
            visual.localScale = Vector3.one * (appear * Mathf.Lerp(startScale, 1f, progress * progress));

            trail -= Time.deltaTime;
            if (trail <= 0f)
            {
                trail = 0.05f;
                sparks.Trail(visual.position, sparkleSize, sparkleColor);
            }

            yield return null;
        }

        flying.Remove(own);
        Destroy(visual.gameObject);
        slot.Receive();
        sparks.Burst(end, sparkleSize, 8, sparkleColor);
        arriveSound?.Post(gameObject);
    }
}
