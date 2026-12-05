using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Final malo: Ofelia queda suspendida en el aire, quieta en una pose, y se va volviendo
// una sombra de sí misma hasta quedar completamente negra. Usa los mismos puntos de
// escena que la cinemática del final bueno.
public class ShadowCinematic : MonoBehaviour
{
    [Header("Escena")]
    [Tooltip("Comparte punto de parada y cámaras con la cinemática del final bueno")]
    [SerializeField] private SleepCinematic scene;

    [Header("Pose")]
    [SerializeField] private AnimationClip poseClip;
    [Tooltip("Cuánto tarda en pasar de estar parada a la pose")]
    [SerializeField, Min(0.05f)] private float blendTime = 0.9f;

    [Header("Levitación")]
    [SerializeField, Min(0f)] private float liftHeight = 0.85f;
    [SerializeField, Min(0.1f)] private float liftSeconds = 4.8f;
    [Tooltip("Cuánto sube y baja flotando una vez en el aire")]
    [SerializeField, Min(0f)] private float bobHeight = 0.05f;
    [SerializeField, Min(0.1f)] private float bobSeconds = 2.6f;
    [Tooltip("Giro lento mientras flota, en grados por segundo")]
    [SerializeField] private float spinSpeed = 6f;

    [Header("Sombra")]
    [Tooltip("Segundos desde el inicio hasta que empieza a oscurecerse")]
    [SerializeField, Min(0f)] private float darkenDelay = 0f;
    [SerializeField, Min(0.5f)] private float darkenSeconds = 7f;
    [Tooltip("Cuánto se queda quieta, ya negra, antes de terminar")]
    [SerializeField, Min(0f)] private float endPause = 2.6f;

    [Header("Humo")]
    [Tooltip("Material de transparencia con la textura de bocanada")]
    [SerializeField] private Material smokeMaterial;
    [Tooltip("Partículas por segundo que suelta cada parte del cuerpo, a pleno humo")]
    [SerializeField, Min(0f)] private float smokeRate = 40f;
    [Tooltip("Segundos hasta que el humo está a pleno desde que empieza a levitar")]
    [SerializeField, Min(0.1f)] private float smokeRamp = 2.2f;

    [Header("Ojos")]
    [Tooltip("Material transparente con el brillo redondo de los ojos")]
    [SerializeField] private Material eyeMaterial;
    [Tooltip("Punto medio entre los ojos, en el espacio del hueso de la cabeza")]
    [SerializeField] private Vector3 eyeCenter = new Vector3(0f, 0.175f, 0.29f);
    [Tooltip("Distancia entre un ojo y el otro, en el espacio del hueso de la cabeza")]
    [SerializeField, Min(0f)] private float eyeSpacing = 0.22f;
    [Tooltip("Tamaño del brillo en metros")]
    [SerializeField, Min(0.01f)] private float eyeSize = 0.32f;
    [Tooltip("Cuánto se adelantan hacia la cámara para que no los tape la cabeza, en metros")]
    [SerializeField, Min(0f)] private float eyePush = 0.4f;
    [Tooltip("Cuánto debe estar oscurecida para que los ojos empiecen a aparecer")]
    [SerializeField, Range(0f, 1f)] private float eyeStart = 0.35f;

    [Header("Música")]
    [Tooltip("Tema que suena durante la cinemática y el texto final (Wwise)")]
    [SerializeField] private AK.Wwise.Event endingMusic;

    [Header("Cámara")]
    [SerializeField, Range(0f, 1f)] private float pushAmount = 0.1f;
    [Tooltip("Cuánto acompaña la cámara a la subida (1 = igual de alto)")]
    [SerializeField, Range(0f, 1.5f)] private float cameraFollow = 1.5f;
    [Tooltip("Campo de visión extra sobre el de la cinemática de beber, para ver el cuerpo entero")]
    [SerializeField, Range(0f, 30f)] private float wideBonus = 22f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");

    public bool IsReady => scene != null && scene.IsReady && poseClip != null;

    public IEnumerator Play(PlayerInteractor player, Interactable owner)
    {
        PlayerAutoWalk walker = player.GetComponent<PlayerAutoWalk>();
        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        Animator animator = player.GetComponentInChildren<Animator>();
        CameraTransition cameraTransition = Camera.main.GetComponent<CameraTransition>();

        player.Capture(owner);
        movement.SetFrozen(true);
        StartMusic();

        Transform cameraAnchor = scene.CameraAnchor;
        Transform closeAnchor = scene.CloseAnchor;
        float fov = scene.FieldOfView;
        float closeFov = scene.CloseFieldOfView;

        Transform dolly = new GameObject("ShadowDolly").transform;
        dolly.SetPositionAndRotation(cameraAnchor.position, cameraAnchor.rotation);
        cameraTransition.TransitionTo(dolly, fov, null, false);
        yield return walker.StandAt(scene.StandPoint);

        // Los materiales se copian para oscurecerlos sin tocar los originales
        List<Material> shadowed = new List<Material>();
        List<Color> original = new List<Color>();
        foreach (Renderer rend in animator.GetComponentsInChildren<Renderer>())
        {
            if (!(rend is SkinnedMeshRenderer)) continue;

            Material[] copies = rend.materials;
            foreach (Material material in copies)
            {
                if (!material.HasProperty(ColorId)) continue;
                shadowed.Add(material);
                original.Add(material.GetColor(ColorId));
            }
        }

        List<ParticleSystem> smoke = CreateSmoke(animator);

        List<Transform> eyes = CreateEyes(animator, out Material eyeCopy);

        PlayableGraph graph = PlayableGraph.Create("ShadowPose");
        graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);

        AnimationPlayableOutput output = AnimationPlayableOutput.Create(graph, "Pose", animator);
        AnimationMixerPlayable mixer = AnimationMixerPlayable.Create(graph, 2);
        AnimatorControllerPlayable idle = AnimatorControllerPlayable.Create(graph, animator.runtimeAnimatorController);
        AnimationClipPlayable pose = AnimationClipPlayable.Create(graph, poseClip);

        pose.SetDuration(Mathf.Max(poseClip.length, 0.1f));
        graph.Connect(idle, 0, mixer, 0);
        graph.Connect(pose, 0, mixer, 1);
        mixer.SetInputWeight(0, 1f);
        mixer.SetInputWeight(1, 0f);
        output.SetSourcePlayable(mixer);
        graph.Play();

        Transform body = animator.transform;
        Vector3 bodyStart = body.localPosition;
        Quaternion bodyRotation = body.localRotation;

        float total = darkenDelay + darkenSeconds;
        for (float time = 0f; time < total; time += Time.deltaTime)
        {
            float blend = Mathf.SmoothStep(0f, 1f, time / blendTime);
            mixer.SetInputWeight(0, 1f - blend);
            mixer.SetInputWeight(1, blend);

            // Sube despacio y después se queda flotando, con un vaivén apenas perceptible
            float lift = Mathf.SmoothStep(0f, 1f, time / liftSeconds);
            float bob = Mathf.Sin(time / bobSeconds * Mathf.PI * 2f) * bobHeight * lift;
            body.localPosition = bodyStart + Vector3.up * (lift * liftHeight + bob);
            body.localRotation = bodyRotation * Quaternion.Euler(0f, time * spinSpeed * lift, 0f);

            float dark = Mathf.SmoothStep(0f, 1f, (time - darkenDelay) / darkenSeconds);
            SetDarkness(shadowed, original, dark);
            SetSmoke(smoke, Mathf.SmoothStep(0f, 1f, time / smokeRamp));
            SetEyes(eyes, eyeCopy, Mathf.SmoothStep(0f, 1f, (dark - eyeStart) / (1f - eyeStart)));

            // Se acerca despacio y acompaña la subida para que ella siga entera en el cuadro
            float push = Mathf.SmoothStep(0f, 1f, time / total) * pushAmount;
            dolly.SetPositionAndRotation(
                Vector3.Lerp(cameraAnchor.position, closeAnchor.position, push) + Vector3.up * (lift * liftHeight * cameraFollow),
                Quaternion.Slerp(cameraAnchor.rotation, closeAnchor.rotation, push));
            Camera.main.fieldOfView = Mathf.Lerp(fov + wideBonus, closeFov + wideBonus, push);
            yield return null;
        }

        SetDarkness(shadowed, original, 1f);
        SetEyes(eyes, eyeCopy, 1f);

        for (float time = 0f; time < endPause; time += Time.deltaTime)
        {
            float bob = Mathf.Sin((total + time) / bobSeconds * Mathf.PI * 2f) * bobHeight;
            SetEyes(eyes, eyeCopy, 1f);
            body.localPosition = bodyStart + Vector3.up * (liftHeight + bob);
            yield return null;
        }

        // Se queda flotando, negra, hasta que la pantalla final la tape: soltar la pose o los
        // materiales ahora dejaría ver unos cuadros de más (caída o material faltante)
        poseGraph = graph;
        this.dolly = dolly;
    }

    // Reemplaza a la música de la casa: esa baja con un fundido y entra este tema
    private void StartMusic()
    {
        if (GameProgressManager.Instance != null) GameProgressManager.Instance.FadeOutMusic(1.5f);
        if (endingMusic.IsValid()) endingMusic.Post(gameObject);
    }

    public IEnumerator FadeOutMusic(float seconds)
    {
        if (!endingMusic.IsValid()) yield break;

        endingMusic.Stop(gameObject, Mathf.RoundToInt(seconds * 1000f));
        for (float time = 0f; time < seconds; time += Time.unscaledDeltaTime) yield return null;
    }

    private PlayableGraph poseGraph;
    private Transform dolly;

    private void OnDestroy()
    {
        if (poseGraph.IsValid()) poseGraph.Destroy();
        if (dolly != null) Destroy(dolly.gameObject);
    }

    // Un emisor por parte del cuerpo, sobre la malla misma, así el humo sale de toda la silueta
    private List<ParticleSystem> CreateSmoke(Animator animator)
    {
        List<ParticleSystem> systems = new List<ParticleSystem>();
        if (smokeMaterial == null) return systems;

        foreach (SkinnedMeshRenderer rend in animator.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            GameObject holder = new GameObject("HumoSombra");
            holder.transform.SetParent(rend.transform, false);

            ParticleSystem system = holder.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            // Hilos de sombra largos que se desprenden y suben despacio, sin turbulencia
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.4f);
            main.maxParticles = 300;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
            shape.skinnedMeshRenderer = rend;
            shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
            shape.normalOffset = 0.02f;

            ParticleSystem.VelocityOverLifetimeModule drift = system.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.y = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
            drift.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            drift.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);

            ParticleSystem.NoiseModule noise = system.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.2f;

            // Nacen finos, se estiran y se afinan hasta desaparecer
            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.4f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));

            Gradient fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(new Color(0.01f, 0f, 0.02f), 0f), new GradientColorKey(new Color(0f, 0f, 0f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            color.color = fade;

            ParticleSystemRenderer particleRenderer = holder.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = smokeMaterial;
            particleRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            particleRenderer.lengthScale = 5f;
            particleRenderer.velocityScale = 0.4f;
            particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;

            system.Play();
            systems.Add(system);
        }

        return systems;
    }

    private void SetSmoke(List<ParticleSystem> systems, float intensity)
    {
        foreach (ParticleSystem system in systems)
        {
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = smokeRate * intensity;
        }
    }

    // Dos brillos blancos pegados a la cabeza que se encienden cuando ya es casi una sombra
    private List<Transform> CreateEyes(Animator animator, out Material copy)
    {
        List<Transform> eyes = new List<Transform>();
        copy = null;

        Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
        if (eyeMaterial == null || head == null) return eyes;

        copy = new Material(eyeMaterial);
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Quad);
            eye.name = "OjoSombra";
            Destroy(eye.GetComponent<Collider>());

            eye.transform.SetParent(head, false);
            eye.transform.localPosition = eyeCenter + Vector3.right * (side * eyeSpacing * 0.5f);

            Renderer eyeRenderer = eye.GetComponent<Renderer>();
            eyeRenderer.sharedMaterial = copy;
            eyeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            eyeRenderer.receiveShadows = false;
            eyes.Add(eye.transform);
        }

        return eyes;
    }

    private void SetEyes(List<Transform> eyes, Material copy, float amount)
    {
        if (copy == null) return;

        Color color = copy.GetColor("_BaseColor");
        color.a = Mathf.Clamp01(amount);
        copy.SetColor("_BaseColor", color);

        // Siempre de frente a la cámara y adelantados para que no los tape la cabeza
        Transform cam = Camera.main.transform;
        for (int i = 0; i < eyes.Count; i++)
        {
            Transform eye = eyes[i];
            eye.localPosition = eyeCenter + Vector3.right * ((i == 0 ? -1 : 1) * eyeSpacing * 0.5f);
            eye.rotation = cam.rotation;
            eye.localScale = new Vector3(1.25f, 0.85f, 1f) * (eyeSize / eye.parent.lossyScale.x); // almendrados, como los pintados
            eye.position += (cam.position - eye.position).normalized * eyePush;
        }
    }

    private static void SetDarkness(List<Material> materials, List<Color> original, float amount)
    {
        for (int i = 0; i < materials.Count; i++)
            materials[i].SetColor(ColorId, Color.Lerp(original[i], Color.black, amount));
    }
}
