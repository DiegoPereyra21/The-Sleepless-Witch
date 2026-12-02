using UnityEngine;

// Cuervo decorativo: da vueltas en el cielo sobre una zona. No tiene colliders ni se puede interactuar con el.
// El centro del recorrido es la posicion donde se coloca en la escena.
[DisallowMultipleComponent]
public class CrowOrbit : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Vector2 radiusRange = new Vector2(22f, 48f);
    [SerializeField] private Vector2 speedRange = new Vector2(7f, 10f);
    [SerializeField] private float bobAmplitude = 1.6f;
    [SerializeField] private float maxBank = 22f;
    [Tooltip("Segundos planeando antes de dar unos aleteos, y cuanto duran estos")]
    [SerializeField] private Vector2 glideTime = new Vector2(3f, 7f);
    [SerializeField] private Vector2 flapTime = new Vector2(0.8f, 1.8f);

    private static readonly int SoarState = Animator.StringToHash("Soar");
    private static readonly int FlapState = Animator.StringToHash("Flap");

    private Vector3 center;
    private float radiusX, radiusZ, angle, angularSpeed, tilt, bobPhase, bobSpeed;
    private float nextSwitch;
    private bool flapping;

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        center = transform.position;
        radiusX = Random.Range(radiusRange.x, radiusRange.y);
        radiusZ = radiusX * Random.Range(0.7f, 1.2f);
        float speed = Random.Range(speedRange.x, speedRange.y);
        angularSpeed = speed / ((radiusX + radiusZ) * 0.5f) * (Random.value < 0.5f ? -1f : 1f);
        angle = Random.Range(0f, Mathf.PI * 2f);
        tilt = Random.Range(-0.35f, 0.35f);
        bobPhase = Random.Range(0f, 6.28f);
        bobSpeed = Random.Range(0.25f, 0.5f);
        Place(0f);
    }

    private void OnEnable()
    {
        if (animator != null)
        {
            animator.Play(SoarState, 0, Random.value);
            animator.speed = Random.Range(0.9f, 1.1f);
        }
        flapping = false;
        nextSwitch = Time.time + Random.Range(glideTime.x, glideTime.y);
    }

    private void Update()
    {
        angle += angularSpeed * Time.deltaTime;
        Place(Time.deltaTime);

        if (animator != null && Time.time >= nextSwitch)
        {
            flapping = !flapping;
            animator.CrossFadeInFixedTime(flapping ? FlapState : SoarState, 0.25f);
            nextSwitch = Time.time + (flapping ? Random.Range(flapTime.x, flapTime.y) : Random.Range(glideTime.x, glideTime.y));
        }
    }

    private void Place(float dt)
    {
        Vector3 pos = center + new Vector3(Mathf.Cos(angle) * radiusX, Mathf.Sin(Time.time * bobSpeed + bobPhase) * bobAmplitude, Mathf.Sin(angle) * radiusZ);
        pos.y += tilt * Mathf.Cos(angle) * radiusX * 0.12f;

        Vector3 tangent = new Vector3(-Mathf.Sin(angle) * radiusX, 0f, Mathf.Cos(angle) * radiusZ) * Mathf.Sign(angularSpeed);
        if (tangent.sqrMagnitude < 1e-4f) tangent = transform.forward;
        Quaternion look = Quaternion.LookRotation(tangent.normalized, Vector3.up);
        // se inclina hacia adentro de la curva
        float bank = -Mathf.Sign(angularSpeed) * maxBank;
        Quaternion target = look * Quaternion.Euler(0f, 0f, bank);

        transform.position = pos;
        transform.rotation = dt > 0f ? Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-4f * dt)) : target;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
        Vector3 c = Application.isPlaying ? center : transform.position;
        Gizmos.DrawWireSphere(c, 1f);
    }
#endif
}
