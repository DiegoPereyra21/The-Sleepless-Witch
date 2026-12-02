using UnityEngine;

/// <summary>
/// Sapito de laguna: camina por la orilla, se queda quieto un rato, se mete a nadar
/// y vuelve a salir. Si el jugador se acerca se escapa, preferentemente al agua.
/// Lo crea y lo guía un <see cref="PondFrogColony"/>.
/// </summary>
public class PondFrog : MonoBehaviour
{
    private enum Mode { Idle, Move }

    [Header("Movimiento")]
    [SerializeField, Min(0.05f)] private float walkSpeed = 0.55f;
    [SerializeField, Min(0.05f)] private float swimSpeed = 0.4f;
    [Tooltip("Velocidad al escaparse del jugador, en tierra y en el agua")]
    [SerializeField, Min(0.05f)] private Vector2 fleeSpeed = new Vector2(1.5f, 0.9f);
    [SerializeField, Min(0.1f)] private float acceleration = 2.5f;
    [Tooltip("Grados por segundo")]
    [SerializeField, Min(10f)] private float turnSpeed = 220f;

    [Header("Rutina")]
    [Tooltip("Segundos quieto antes de moverse otra vez")]
    [SerializeField] private Vector2 idleTime = new Vector2(1.5f, 6f);
    [Tooltip("Cuánto camina cada vez que se mueve")]
    [SerializeField] private Vector2 hopDistance = new Vector2(1.2f, 5f);
    [Tooltip("Probabilidad de meterse al agua cuando está en tierra")]
    [SerializeField, Range(0f, 1f)] private float enterWaterChance = 0.3f;
    [Tooltip("Probabilidad de salir del agua cuando termina de nadar")]
    [SerializeField, Range(0f, 1f)] private float leaveWaterChance = 0.5f;

    [Header("Jugador")]
    [SerializeField, Min(0f)] private float scareRadius = 3.5f;
    [Tooltip("Lejos del jugador deja de actualizarse")]
    [SerializeField, Min(5f)] private float activeDistance = 400f;
    [SerializeField, Min(0.5f)] private float fleeTime = 3f;

    [Header("Agua")]
    [Tooltip("Cuánto se hunde el cuerpo cuando nada")]
    [SerializeField, Min(0f)] private float swimSink = 0.05f;
    [SerializeField, Min(0f)] private float swimBob = 0.012f;

    [Header("Terreno")]
    [SerializeField, Min(0.1f)] private float lookAhead = 0.6f;
    [SerializeField, Min(0.1f)] private float maxRise = 0.5f;
    [SerializeField, Min(0.1f)] private float animationSpeed = 1.6f;

    private PondFrogColony colony;
    private Animator animator;
    private PlayerMovement player;
    private Mode mode = Mode.Idle;
    private Vector3 target;
    private float yaw;
    private float speed;
    private float idleTimer;
    private float fleeUntil;
    private float scareCooldown;
    private float seed;
    private float surfaceY;
    private bool swimming;
    private Vector3 smoothNormal = Vector3.up;

    private bool Fleeing => Time.time < fleeUntil;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        seed = Random.value * 100f;
        yaw = transform.eulerAngles.y;
        surfaceY = transform.position.y;
    }

    public void Setup(PondFrogColony owner)
    {
        colony = owner;
        idleTimer = Random.Range(0f, idleTime.y);
        swimming = SampleGround(transform.position, out float groundY, out _)
            && colony.WaterY - groundY >= colony.MinWaterDepth * 0.5f;
        surfaceY = swimming ? colony.WaterY - swimSink : groundY;
        Vector3 p = transform.position;
        p.y = surfaceY;
        transform.position = p;
    }

    private void Update()
    {
        if (colony == null)
            return;

        float dt = Time.deltaTime;

        if (player == null)
            player = FindAnyObjectByType<PlayerMovement>();

        Vector3 pos = transform.position;
        scareCooldown -= dt;
        if (player != null)
        {
            Vector3 offset = player.transform.position - pos;
            offset.y = 0f;
            float distance = offset.magnitude;
            if (distance > activeDistance)
            {
                SetAnimation(0f, dt);
                return;
            }
            if (distance < scareRadius && scareCooldown <= 0f)
                Scare(player.transform.position);
        }

        if (mode == Mode.Idle)
        {
            speed = Mathf.MoveTowards(speed, 0f, acceleration * 2f * dt);
            idleTimer -= dt;
            if (idleTimer <= 0f)
                ChooseDestination();
        }
        else
        {
            Move(dt);
        }

        ApplyBody(dt);
        SetAnimation(speed, dt);
    }

    private void ChooseDestination()
    {
        Vector3 pos = transform.position;
        bool wantWater = swimming ? Random.value > leaveWaterChance : Random.value < enterWaterChance;
        float far = (swimming || wantWater) ? 12f : hopDistance.y;
        float near = (swimming || wantWater) ? 0.5f : hopDistance.x;

        if (colony.TryPickDestination(pos, wantWater, near, far, null, out Vector3 destination))
        {
            target = destination;
            mode = Mode.Move;
        }
        else
        {
            idleTimer = Random.Range(idleTime.x, idleTime.y);
        }
    }

    private void Scare(Vector3 from)
    {
        scareCooldown = 1.5f;
        Vector3 pos = transform.position;
        if (colony.TryPickDestination(pos, true, 1.5f, 12f, from, out Vector3 destination)
            || colony.TryPickDestination(pos, false, 2f, 8f, from, out destination))
        {
            target = destination;
            mode = Mode.Move;
            fleeUntil = Time.time + fleeTime;
        }
    }

    private void Move(float dt)
    {
        Vector3 pos = transform.position;
        Vector3 toTarget = target - pos;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        if (distance < 0.15f)
        {
            Stop();
            return;
        }

        float desiredYaw = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
        yaw = Mathf.MoveTowardsAngle(yaw, desiredYaw, turnSpeed * dt);
        float misalignment = Mathf.Abs(Mathf.DeltaAngle(yaw, desiredYaw));

        float top = Fleeing ? (swimming ? fleeSpeed.y : fleeSpeed.x) : (swimming ? swimSpeed : walkSpeed);
        top *= transform.localScale.x;
        float wanted = misalignment < 35f ? top : 0f;
        speed = Mathf.MoveTowards(speed, wanted, acceleration * dt);

        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        if (speed > 0.01f)
        {
            float probe = lookAhead * transform.localScale.x;
            if (colony.IsBlockedAhead(pos, forward, probe) || ClimbIsTooSteep(pos, forward * probe))
            {
                Stop();
                return;
            }

            pos += forward * (speed * dt);
            transform.position = pos;
        }
    }

    private bool ClimbIsTooSteep(Vector3 from, Vector3 step)
    {
        if (!SampleGround(from, out float here, out _))
            return false;
        if (!SampleGround(from + step, out float ahead, out _))
            return true;
        return ahead - here > maxRise;
    }

    private void Stop()
    {
        mode = Mode.Idle;
        idleTimer = Fleeing ? Random.Range(0.4f, 1.2f) : Random.Range(idleTime.x, idleTime.y);
    }

    private void ApplyBody(float dt)
    {
        Vector3 pos = transform.position;
        float targetY = surfaceY;
        Vector3 normal = Vector3.up;

        if (SampleGround(pos, out float groundY, out Vector3 groundNormal))
        {
            float depth = colony.WaterY - groundY;
            swimming = swimming ? depth >= colony.MinWaterDepth * 0.4f : depth >= colony.MinWaterDepth * 0.75f;
            if (swimming)
            {
                targetY = colony.WaterY - swimSink + Mathf.Sin(Time.time * 2.2f + seed) * swimBob;
            }
            else
            {
                targetY = groundY;
                normal = groundNormal;
            }
        }

        float blend = 1f - Mathf.Exp(-14f * dt);
        pos.y = Mathf.Lerp(pos.y, targetY, blend);
        surfaceY = targetY;
        transform.position = pos;

        smoothNormal = Vector3.Slerp(smoothNormal, normal, blend).normalized;
        transform.rotation = Quaternion.FromToRotation(Vector3.up, smoothNormal) * Quaternion.Euler(0f, yaw, 0f);
    }

    private void SetAnimation(float currentSpeed, float dt)
    {
        if (animator == null)
            return;
        float reference = Mathf.Max(0.01f, (swimming ? swimSpeed : walkSpeed) * transform.localScale.x);
        float wanted = Mathf.Clamp(currentSpeed / reference, 0f, 2.5f) * animationSpeed;
        animator.speed = Mathf.Lerp(animator.speed, wanted, 1f - Mathf.Exp(-10f * dt));
    }

    private bool SampleGround(Vector3 position, out float height, out Vector3 normal)
    {
        Vector3 origin = new Vector3(position.x, position.y + 3f, position.z);
        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 12f, colony.GroundLayer, QueryTriggerInteraction.Ignore))
        {
            height = hit.point.y;
            normal = hit.normal;
            return true;
        }
        height = position.y;
        normal = Vector3.up;
        return false;
    }
}
