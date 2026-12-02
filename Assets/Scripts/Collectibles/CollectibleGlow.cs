using UnityEngine;

namespace Game.Collectibles
{
    // La luz de un hongo o una flor solo se enciende cuando el jugador está cerca: de lejos el
    // bosque queda a oscuras y sin cientos de luces activas, y al acercarse se nota qué se puede recoger.
    // De día no brilla (los recolectables se marchitan)
    [RequireComponent(typeof(Light))]
    public class CollectibleGlow : MonoBehaviour
    {
        [SerializeField] private Light glow;
        [Tooltip("Hasta esta distancia brilla del todo")]
        [SerializeField, Min(0f)] private float fullDistance = 12f;
        [Tooltip("Desde esta distancia está apagada; entre las dos se va encendiendo de a poco")]
        [SerializeField, Min(0f)] private float fadeDistance = 30f;
        [Tooltip("Hasta dónde llega la luz una vez encendida")]
        [SerializeField, Min(0f)] private float range = 4f;
        [SerializeField, Min(0f)] private float intensity = 0.55f;
        [Tooltip("Desde esta distancia la luz se atenúa para no encandilar al estar encima del recolectable")]
        [SerializeField, Min(0f)] private float closeDistance = 7f;
        [Tooltip("Cuánta luz queda pegado al recolectable, respecto de la de lejos")]
        [SerializeField, Range(0f, 1f)] private float closeStrength = 0.35f;
        [Tooltip("Qué tan rápido se enciende y se apaga")]
        [SerializeField, Min(0f)] private float fadeSpeed = 2.5f;

        private static Transform viewer;
        private static Vector3 viewerPosition;
        private static int viewerFrame = -1;

        private float level;

        private void Reset() => glow = GetComponent<Light>();

        private void Awake()
        {
            if (glow == null) glow = GetComponent<Light>();
            glow.range = range;
            glow.intensity = 0f;
            glow.enabled = false;
        }

        private void Update()
        {
            float target = Target();

            // Lejos y apagada: nada que hacer
            if (target <= 0f && level <= 0f) return;

            level = Mathf.MoveTowards(level, target, fadeSpeed * Time.deltaTime);
            glow.intensity = intensity * level;
            glow.enabled = level > 0.01f;
        }

        private float Target()
        {
            float night = GameProgressManager.Instance != null ? 1f - GameProgressManager.Instance.NightProgress : 1f;
            if (night <= 0f) return 0f;

            if (!UpdateViewer()) return 0f;

            float distance = (transform.position - viewerPosition).magnitude;
            float near = 1f - Mathf.InverseLerp(fullDistance, fadeDistance, distance);
            // De cerca ya se ve bien el recolectable: la luz baja para no taparlo
            float close = Mathf.Lerp(closeStrength, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(closeDistance * 0.3f, closeDistance, distance)));
            return Mathf.SmoothStep(0f, 1f, near) * night * close;
        }

        private static bool UpdateViewer()
        {
            if (viewerFrame == Time.frameCount) return viewer != null;
            viewerFrame = Time.frameCount;

            if (viewer == null)
            {
                Camera view = Camera.main;
                viewer = view != null ? view.transform : null;
            }

            if (viewer != null) viewerPosition = viewer.position;
            return viewer != null;
        }
    }
}
