using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Mueve al personaje solo: recorre una escalera (StairPath) o cruza una puerta (DoorPassage),
// con un cierre en círculo cuando salta de un lugar a otro.
[RequireComponent(typeof(PlayerMovement), typeof(CharacterController))]
public class PlayerAutoWalk : MonoBehaviour
{
    [Tooltip("Velocidad en la escalera (unidades de mundo por segundo)")]
    [SerializeField, Min(1f)] private float speed = 6f;
    [Tooltip("Velocidad al cruzar una puerta")]
    [SerializeField, Min(1f)] private float doorSpeed = 6f;
    [Tooltip("Qué tan rápido gira al caminar")]
    [SerializeField, Min(1f)] private float turnSpeed = 8f;

    [Header("Animación de escalera")]
    [SerializeField, Min(0.1f)] private float upAnimationSpeed = 0.75f;
    [SerializeField, Min(0.1f)] private float downAnimationSpeed = 1f;
    [SerializeField, Min(0f)] private float blendTime = 0.3f;

    [Header("Cierre en círculo (segundos)")]
    [Tooltip("Cuánto tarda en cerrarse el círculo")]
    [SerializeField, Min(0.05f)] private float closeTime = 0.7f;
    [Tooltip("Cuánto queda la pantalla en negro")]
    [SerializeField, Min(0f)] private float blackTime = 0.3f;
    [Tooltip("Cuánto tarda en abrirse del otro lado")]
    [SerializeField, Min(0.05f)] private float openTime = 0.8f;

    [Header("Puerta en primera persona")]
    [Tooltip("Cuánto más atrás del punto 'door' se detiene a ver abrirse la puerta")]
    [SerializeField, Min(0f)] private float doorStandBack = 1f;
    [Tooltip("Cuánto avanza hacia el vano mientras se cierra el círculo")]
    [SerializeField, Min(0f)] private float doorPushIn = 1f;
    [Tooltip("Mínimo de segundos para acomodarse frente a la puerta")]
    [SerializeField, Min(0.1f)] private float approachTime = 1f;
    [Tooltip("Tope de giro de la vista (grados por segundo). Más bajo marea menos")]
    [SerializeField, Min(10f)] private float maxViewTurnSpeed = 90f;

    [Header("Cámara de la escalera")]
    [Tooltip("Mientras sube o baja solo se ve a Faunita. Apagado se queda en primera persona")]
    [SerializeField] private bool showCharacter = true;
    [Tooltip("Altura sobre los pies a la que apunta esa cámara")]
    [SerializeField] private float lookHeight = 4f;
    [SerializeField, Min(0f)] private float cameraFollowSpeed = 3f;

    private const string WalkState = "Locomotion";
    private const string UpState = "StairsUp";
    private const string DownState = "StairsDown";
    private const int SamplesPerSegment = 8;

    private PlayerMovement movement;
    private PlayerLook look;
    private CharacterController controller;
    private Animator animator;
    private PlayerCameraRig rig;
    private ScreenIris iris;
    private Vector3 pivotOffset; // distancia entre los pies y el pivote
    private Transform view;      // cámara fija que se está usando en la escalera
    private Transform doorView;  // los ojos mientras cruza una puerta

    public bool IsBusy { get; private set; }

    private void Awake()
    {
        movement = GetComponent<PlayerMovement>();
        look = GetComponent<PlayerLook>();
        controller = GetComponent<CharacterController>();
        animator = GetComponentInChildren<Animator>();
        rig = GetComponent<PlayerCameraRig>();
        iris = gameObject.AddComponent<ScreenIris>();
    }

    // arrival: hacia dónde queda mirando al llegar (flecha azul)
    public void Climb(StairPath path, bool goingUp, Transform arrival, CameraTransition cameraTransition, Action onArrived)
    {
        if (IsBusy) return;
        StartCoroutine(ClimbRoutine(path, goingUp, arrival, cameraTransition, onArrived));
    }

    // whileCovered: lo que pasa con la pantalla en negro; no se abre hasta que termine
    // lookAt: punto que queda mirando al llegar; sin él, sigue mirando hacia adelante
    public void PassDoor(DoorPassage passage, bool entering, CameraTransition cameraTransition,
        Func<IEnumerator> whileCovered, Action onArrived, Vector3? lookAt = null)
    {
        if (IsBusy) return;
        StartCoroutine(DoorRoutine(passage, entering, cameraTransition, whileCovered, onArrived, lookAt));
    }

    // ---------- Escalera ----------

    private IEnumerator ClimbRoutine(StairPath path, bool goingUp, Transform arrival, CameraTransition cameraTransition, Action onArrived)
    {
        Begin(speed);
        Route route = new Route(transform.position - pivotOffset, path.GetPoints(goingUp));

        // En escaleras largas: un tramo en cada piso y el del medio se salta con la pantalla en negro
        bool hasCut = path.TryGetCut(goingUp, out int leaveAt, out int resumeAt);
        float cutFrom = hasCut ? route.DistanceTo(leaveAt) : 0f;
        float cutTo = hasCut ? route.DistanceTo(resumeAt) : 0f;
        bool jumped = false;

        animator.SetFloat("StairSpeed", goingUp ? upAnimationSpeed : downAnimationSpeed);
        bool onStairs = false;
        float travelled = 0f;

        while (travelled < route.Length)
        {
            travelled = Mathf.Min(travelled + speed * Time.deltaTime, route.Length);

            bool cutNow = hasCut && !jumped && travelled >= cutFrom;
            if (cutNow) travelled = cutFrom;

            Vector3 feet = route.PointAt(travelled);
            Place(feet);
            Turn(route.HeadingAt(travelled), turnSpeed * Time.deltaTime);
            movement.SetScriptedVelocity(transform.forward * speed);

            // Al principio y al final camina por el piso
            bool shouldBeOnStairs = travelled > route.StairsStart && travelled < route.StairsEnd;
            if (shouldBeOnStairs != onStairs)
            {
                onStairs = shouldBeOnStairs;
                string state = !onStairs ? WalkState : goingUp ? UpState : DownState;
                animator.CrossFadeInFixedTime(state, blendTime);
            }

            // Con corte, cada tramo se ve desde la cámara de su piso
            bool upperPart = jumped == goingUp;
            Follow(hasCut ? (upperPart ? path.UpperCamera : path.LowerCamera) : path.CameraFor(feet), feet, cameraTransition);

            if (hasCut)
            {
                // Se cierra antes de llegar al corte y se abre mientras sigue caminando del otro lado
                float closed = jumped
                    ? 1f - Mathf.InverseLerp(cutTo, cutTo + speed * openTime, travelled)
                    : Mathf.InverseLerp(cutFrom - speed * closeTime, cutFrom, travelled);
                ShowIris(closed, feet);
            }

            yield return null;

            if (cutNow)
            {
                yield return new WaitForSeconds(blackTime);

                jumped = true;
                travelled = cutTo;
                feet = route.PointAt(travelled);
                Place(feet);
                Turn(route.HeadingAt(travelled), 1f); // ya orientado, sin girar a la vista
                view = null;                          // la próxima cámara entra apuntando
                Follow(goingUp ? path.UpperCamera : path.LowerCamera, feet, cameraTransition);
                ShowIris(1f, feet);
                yield return null;
            }
        }

        End(arrival.forward, cameraTransition, onArrived);
    }

    // ---------- Puerta ----------

    private IEnumerator DoorRoutine(DoorPassage passage, bool entering, CameraTransition cameraTransition,
        Func<IEnumerator> whileCovered, Action onArrived, Vector3? lookAt)
    {
        DoorPassage.Side from = entering ? passage.Outside : passage.Inside;
        DoorPassage.Side to = entering ? passage.Inside : passage.Outside;

        Begin(doorSpeed);
        animator.SetBool("IsWalking", false);
        animator.SetFloat("VelZ", 0f);

        // Al entrar la vista parte desde la 3ra persona: el cuerpo se ve hasta que la cámara llega a los ojos
        bool bodyHidden = rig.IsFirstPerson;
        rig.SetBodyHidden(bodyHidden);

        // La vista arranca exactamente donde estaba
        Camera main = Camera.main;
        if (doorView == null) doorView = new GameObject("DoorView").transform;
        doorView.SetPositionAndRotation(main.transform.position, main.transform.rotation);
        cameraTransition.CutTo(doorView, main.fieldOfView);

        // Queda de frente a la puerta, que se abre alejándose (al entrar hacia adentro, al salir
        // hacia afuera), y avanza hacia el vano mientras el círculo se cierra
        bool outward = !entering;
        Vector3 ahead = Flat(from.door.position - from.end.position).normalized;
        Vector3 startFeet = transform.position - pivotOffset;
        Vector3 stand = OnGround(from.door.position - ahead * doorStandBack);
        Vector3 startEye = doorView.position;
        Quaternion startGaze = doorView.rotation;
        Quaternion doorGaze = Quaternion.LookRotation(ahead);

        float approach = Mathf.Max(approachTime, TurnTime(startGaze, doorGaze),
            Flat(stand - startFeet).magnitude * 1.5f / doorSpeed);
        float openAt = approach * 0.6f;
        float closeAt = Mathf.Max(approach, openAt + passage.SwingTime * 0.6f);

        for (float time = 0f; time < closeAt + closeTime; time += Time.deltaTime)
        {
            float near = Mathf.SmoothStep(0f, 1f, time / approach);
            Place(Vector3.Lerp(startFeet, stand, near));
            Quaternion gaze = Level(startGaze, doorGaze, near);
            look.FaceDirection(gaze * Vector3.forward);

            float push = Mathf.Clamp01((time - closeAt) / closeTime);
            Vector3 stopEye = rig.RestEyePosition(stand + pivotOffset, doorGaze);
            doorView.SetPositionAndRotation(
                Vector3.Lerp(startEye, stopEye, near) + ahead * (doorPushIn * push * push), gaze);

            if (!bodyHidden && Vector3.Distance(doorView.position, rig.RestEyePosition(transform.position, transform.rotation)) < rig.HideDistance * 0.4f)
            {
                bodyHidden = true;
                rig.SetBodyHidden(true);
            }

            passage.SetOpen((time - openAt) / passage.SwingTime, outward);
            ShowIrisAhead(push);
            yield return null;
        }

        ShowIrisAhead(1f);
        rig.SetBodyHidden(true); // con la pantalla ya cerrada, la vista de la puerta nunca muestra el cuerpo
        yield return null;

        // Con la pantalla en negro aparece del otro lado, con el mismo rumbo y la puerta ya cerrada
        // a la espalda: abierta se metería en la vista
        passage.SetOpen(0f, outward);
        Vector3 doorway = OnGround(Vector3.MoveTowards(to.door.position, to.end.position, to.arrivalGap));
        Vector3 target = OnGround(to.end.position);
        Vector3 heading = Flat(target - doorway).normalized;
        Vector3 facing = lookAt.HasValue ? Flat(lookAt.Value - target).normalized : heading;
        Quaternion arriveGaze = Quaternion.LookRotation(heading);
        Quaternion endGaze = Quaternion.LookRotation(facing);

        Place(doorway);
        look.FaceDirection(heading);
        doorView.SetPositionAndRotation(rig.RestEyePosition(transform.position, transform.rotation), arriveGaze);
        cameraTransition.CutTo(doorView, rig.FieldOfView);
        ShowIrisAhead(1f);

        if (whileCovered != null) yield return whileCovered();
        yield return new WaitForSeconds(blackTime);

        // Sigue caminando mientras se abre el círculo, frena de a poco y, si hay algo que mirar, gira hacia ahí
        float walk = Mathf.Max(openTime, Flat(target - doorway).magnitude * 2f / doorSpeed,
            TurnTime(arriveGaze, endGaze));
        float progress = 0f;

        for (float time = 0f; progress < 1f; time += Time.deltaTime)
        {
            progress = Mathf.Clamp01(time / walk);
            Vector3 feet = Vector3.Lerp(doorway, target, 1f - (1f - progress) * (1f - progress));
            Place(feet);
            Quaternion gaze = Quaternion.Slerp(arriveGaze, endGaze, Mathf.SmoothStep(0f, 1f, progress));
            look.FaceDirection(gaze * Vector3.forward);
            doorView.SetPositionAndRotation(rig.RestEyePosition(transform.position, transform.rotation), gaze);

            ShowIrisAhead(1f - time / openTime);
            yield return null;
        }

        End(facing, cameraTransition, onArrived);
    }

    // Cuánto tarda un giro suave sin pasar nunca de la velocidad máxima de la vista
    private float TurnTime(Quaternion from, Quaternion to) => Quaternion.Angle(from, to) * 1.5f / maxViewTurnSpeed;

    // Gira sin inclinar nunca el horizonte
    private static Quaternion Level(Quaternion from, Quaternion to, float amount)
    {
        Vector3 a = from.eulerAngles;
        Vector3 b = to.eulerAngles;
        return Quaternion.Euler(Mathf.LerpAngle(a.x, b.x, amount), Mathf.LerpAngle(a.y, b.y, amount), 0f);
    }

    // Círculo centrado en la pantalla, para las vistas en primera persona
    private void ShowIrisAhead(float closed) => iris.Set(closed, doorView.position + doorView.forward);

    // Apoya el punto en el suelo que tenga debajo
    private static Vector3 OnGround(Vector3 point)
    {
        bool found = Physics.Raycast(point + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 10f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        return found ? hit.point : point;
    }

    private static Vector3 Flat(Vector3 vector)
    {
        vector.y = 0f;
        return vector;
    }

    // ---------- Puesto de trabajo ----------

    // Camina hasta ese punto y queda ahí, mirando como él, hasta que se llame a LetGo
    public IEnumerator StandAt(Transform spot)
    {
        Begin(doorSpeed);
        Vector3 feet = transform.position - pivotOffset;
        Vector3 target = OnGround(spot.position);
        Vector3 facing = Flat(spot.forward).normalized;

        while (feet != target || Vector3.Angle(transform.forward, facing) > 2f)
        {
            Vector3 remaining = Flat(target - feet);
            feet = Vector3.MoveTowards(feet, target, doorSpeed * Time.deltaTime);
            bool walking = feet != target;

            Place(feet);
            Turn(walking && remaining.magnitude > 0.5f ? remaining.normalized : facing, turnSpeed * Time.deltaTime);
            animator.SetBool("IsWalking", walking);
            animator.SetFloat("VelZ", walking ? doorSpeed : 0f);
            movement.SetScriptedVelocity(walking ? transform.forward * doorSpeed : Vector3.zero);
            yield return null;
        }

        animator.SetBool("IsWalking", false);
        animator.SetFloat("VelZ", 0f);
        movement.SetScriptedVelocity(Vector3.zero);
    }

    public void LetGo()
    {
        if (!IsBusy) return;

        controller.enabled = true;
        IsBusy = false;
        look.FaceDirection(transform.forward);
        movement.ResetMotion();
    }

    // ---------- Común ----------

    private void Begin(float walkSpeed)
    {
        Vector3 bottom = controller.center + Vector3.down * (controller.height * 0.5f);
        pivotOffset = Vector3.up * (transform.position.y - transform.TransformPoint(bottom).y + controller.skinWidth);

        IsBusy = true;
        view = null;
        controller.enabled = false;
        movement.ResetMotion();

        animator.SetBool("IsWalking", true);
        animator.SetFloat("VelX", 0f);
        animator.SetFloat("VelZ", walkSpeed);
        animator.SetFloat("AnimSpeed", 1f);
        animator.SetFloat("Turn", 0f);
    }

    private void End(Vector3 facing, CameraTransition cameraTransition, Action onArrived)
    {
        iris.Set(0f, transform.position);

        animator.SetBool("IsWalking", false);
        animator.SetFloat("VelZ", 0f);

        controller.enabled = true;
        IsBusy = false;

        look.FaceDirection(facing);
        movement.ResetMotion(); // para que el giro de llegada no dispare la animación de girar
        rig.SetBodyHidden(false);

        // Al salir de la casa la vista de la puerta (1ra persona) se aleja suave hasta la 3ra; en el resto, corte directo
        rig.RefreshMode();
        if (rig.IsFirstPerson) cameraTransition.SnapToPlayer();
        else cameraTransition.TransitionToPlayer();

        onArrived?.Invoke();
    }

    private void Place(Vector3 feet) => transform.position = feet + pivotOffset;

    // En 1ra persona el círculo queda en el centro; si no, sigue al personaje
    private void ShowIris(float closed, Vector3 feet)
    {
        Vector3 focus = showCharacter || Camera.main == null
            ? feet + Vector3.up * lookHeight
            : Camera.main.transform.position + Camera.main.transform.forward;

        iris.Set(closed, focus);
    }

    // amount: 0 no gira, 1 queda mirando hacia heading
    private void Turn(Vector3 heading, float amount)
    {
        if (heading.sqrMagnitude < 0.001f) return;

        Quaternion target = Quaternion.LookRotation(heading);
        Quaternion next = Quaternion.Slerp(transform.rotation, target, amount);

        // En 1ra persona manda PlayerLook: hay que girar su orientación
        if (!showCharacter) look.SetHeading(next * Vector3.forward);
        else transform.rotation = next;
    }

    // Sigue al personaje con una cámara fija; al cambiar de cámara entra ya apuntando
    private void Follow(Transform next, Vector3 feet, CameraTransition cameraTransition)
    {
        if (!showCharacter) return;

        Quaternion aim = Quaternion.LookRotation(feet + Vector3.up * lookHeight - next.position);

        if (next != view)
        {
            view = next;
            next.rotation = aim;
            cameraTransition.CutTo(next);
        }
        else
        {
            next.rotation = Quaternion.Slerp(next.rotation, aim, cameraFollowSpeed * Time.deltaTime);
        }
    }

    // Curva suave que pasa por los puntos, recorrida por distancia
    private class Route
    {
        private readonly List<Vector3> samples = new List<Vector3>();
        private readonly List<float> distances = new List<float>();
        private readonly List<float> pointDistances = new List<float>();

        public float Length => distances[distances.Count - 1];
        // Tramo de escalones: entre el primer punto del recorrido y el anteúltimo
        public float StairsStart { get; }
        public float StairsEnd { get; }

        // Distancia recorrida al pasar por ese punto
        public float DistanceTo(int point) => pointDistances[point];

        // Hacia dónde se camina en ese tramo, en horizontal
        public Vector3 HeadingAt(float distance) => Flat(PointAt(distance + 1.5f) - PointAt(distance - 0.5f)).normalized;

        public Route(Vector3 start, List<Vector3> points)
        {
            Add(start);
            Add(points[0]);
            StairsStart = Length;
            StairsEnd = Length;
            pointDistances.Add(Length);

            for (int i = 0; i < points.Count - 1; i++)
            {
                Vector3 before = points[Mathf.Max(i - 1, 0)];
                Vector3 after = points[Mathf.Min(i + 2, points.Count - 1)];

                for (int s = 1; s <= SamplesPerSegment; s++)
                    Add(CatmullRom(before, points[i], points[i + 1], after, s / (float)SamplesPerSegment));

                pointDistances.Add(Length);

                if (i == points.Count - 3) StairsEnd = Length;
            }
        }

        public Vector3 PointAt(float distance)
        {
            if (distance <= 0f) return samples[0];

            for (int i = 1; i < samples.Count; i++)
            {
                if (distance <= distances[i])
                    return Vector3.Lerp(samples[i - 1], samples[i], Mathf.InverseLerp(distances[i - 1], distances[i], distance));
            }

            return samples[samples.Count - 1];
        }

        private void Add(Vector3 point)
        {
            distances.Add(samples.Count == 0 ? 0f : Length + Vector3.Distance(samples[samples.Count - 1], point));
            samples.Add(point);
        }

        private static Vector3 CatmullRom(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            return 0.5f * (2f * b + (c - a) * t
                + (2f * a - 5f * b + 4f * c - d) * (t * t)
                + (3f * b - a - 3f * c + d) * (t * t * t));
        }
    }
}
