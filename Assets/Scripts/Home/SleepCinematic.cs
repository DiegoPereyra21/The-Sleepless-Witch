using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Final bueno: Ofelia se para junto a la cama y bebe la poción de sueño profundo
// mientras la cámara la mira desde afuera. Al terminar sigue la pantalla final.
public class SleepCinematic : MonoBehaviour
{
    [Header("Escena")]
    [Tooltip("Dónde se para y hacia dónde mira (flecha azul)")]
    [SerializeField] private Transform standPoint;
    [Tooltip("Plano abierto con el que empieza la escena")]
    [SerializeField] private Transform cameraAnchor;
    [SerializeField, Range(20f, 90f)] private float fieldOfView = 50f;
    [Tooltip("Plano cerrado al que se acerca despacio mientras bebe")]
    [SerializeField] private Transform closeAnchor;
    [SerializeField, Range(15f, 90f)] private float closeFieldOfView = 34f;

    [Header("Beber")]
    [SerializeField] private AnimationClip drinkClip;
    [Tooltip("Cuánto dura la escena. El gesto termina antes que el clip, que se queda un rato quieto")]
    [SerializeField, Min(0.5f)] private float playSeconds = 6.3f;
    [Tooltip("Cuánto tarda en pasar de la pose quieta a beber")]
    [SerializeField, Min(0.05f)] private float blendTime = 0.4f;
    [Tooltip("Pausa al terminar de beber antes de pasar a negro")]
    [SerializeField, Min(0f)] private float endPause = 0.8f;

    public Transform StandPoint => standPoint;
    public Transform CameraAnchor => cameraAnchor;
    public Transform CloseAnchor => closeAnchor;
    public float FieldOfView => fieldOfView;
    public float CloseFieldOfView => closeFieldOfView;

    public bool IsReady => standPoint != null && cameraAnchor != null && closeAnchor != null && drinkClip != null;

    public IEnumerator Play(PlayerInteractor player, Interactable owner)
    {
        PlayerAutoWalk walker = player.GetComponent<PlayerAutoWalk>();
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        Animator animator = player.GetComponentInChildren<Animator>();
        CameraTransition cameraTransition = Camera.main.GetComponent<CameraTransition>();

        player.Capture(owner);
        movement.SetFrozen(true);

        // La cámara viaja sobre un punto propio, así el plano cerrado se alcanza sin mover los de la escena
        Transform dolly = new GameObject("SleepDolly").transform;
        dolly.SetPositionAndRotation(cameraAnchor.position, cameraAnchor.rotation);
        cameraTransition.TransitionTo(dolly, fieldOfView, null, false);
        yield return walker.StandAt(standPoint);

        // El frasco está en la mano del personaje (PotionInHand), escondido hasta ahora
        PotionInHand held = animator.GetComponentInChildren<PotionInHand>(true);
        if (held != null) held.gameObject.SetActive(true);

        PlayableGraph graph = PlayableGraph.Create("SleepDrink");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Drink", animator);
        AnimationMixerPlayable mixer = AnimationMixerPlayable.Create(graph, 2);
        AnimatorControllerPlayable idle = AnimatorControllerPlayable.Create(graph, animator.runtimeAnimatorController);
        AnimationClipPlayable drink = AnimationClipPlayable.Create(graph, drinkClip);

        drink.SetDuration(drinkClip.length);
        graph.Connect(idle, 0, mixer, 0);
        graph.Connect(drink, 0, mixer, 1);
        mixer.SetInputWeight(0, 1f);
        mixer.SetInputWeight(1, 0f);
        output.SetSourcePlayable(mixer);
        graph.Play();

        float length = Mathf.Min(playSeconds, drinkClip.length);
        for (float time = 0f; time < length; time += Time.deltaTime)
        {
            float blend = Mathf.SmoothStep(0f, 1f, time / blendTime);
            mixer.SetInputWeight(0, 1f - blend);
            mixer.SetInputWeight(1, blend);

            // Se acerca despacio, sin frenar de golpe ni arrancar de golpe
            float push = Mathf.SmoothStep(0f, 1f, time / length);
            dolly.SetPositionAndRotation(
                Vector3.Lerp(cameraAnchor.position, closeAnchor.position, push),
                Quaternion.Slerp(cameraAnchor.rotation, closeAnchor.rotation, push));
            Camera.main.fieldOfView = Mathf.Lerp(fieldOfView, closeFieldOfView, push);
            yield return null;
        }

        yield return new WaitForSeconds(endPause);

        graph.Destroy();
        if (held != null) held.gameObject.SetActive(false);
        Destroy(dolly.gameObject);
    }
}
