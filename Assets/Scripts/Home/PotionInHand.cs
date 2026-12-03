using UnityEngine;

// El frasco que Ofelia sostiene al beber. Vive dentro del hueso de la mano izquierda del personaje,
// así que se acomoda a mano en el prefab del Player (hay una vista previa de la animación en su Inspector).
// Arranca escondido: la cinemática lo muestra y lo vuelve a esconder.
public class PotionInHand : MonoBehaviour
{
    [Tooltip("Animación con la que se acomoda en el Editor. Solo se usa para la vista previa")]
    [SerializeField] private AnimationClip previewClip;

    public AnimationClip PreviewClip => previewClip;

    private void Awake() => gameObject.SetActive(false);
}
