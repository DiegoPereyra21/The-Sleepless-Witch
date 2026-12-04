using UnityEngine;

// Las luces del interior solo proyectan sombras cuando el jugador está adentro; afuera no se ven
// y cada sombra en tiempo real vuelve a dibujar el interior de la casa en cada cuadro
public class InteriorLightShadows : MonoBehaviour
{
    [SerializeField] private Light[] lights;

    private LightShadows[] original;

    private void Awake()
    {
        original = new LightShadows[lights.Length];
        for (int i = 0; i < lights.Length; i++) original[i] = lights[i].shadows;
    }

    private void OnEnable()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (progress == null) return;

        progress.OnWentOutside += Refresh;
        progress.OnWentInside += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        if (progress == null) return;

        progress.OnWentOutside -= Refresh;
        progress.OnWentInside -= Refresh;
    }

    private void Refresh()
    {
        bool outside = GameProgressManager.Instance.IsOutside;
        for (int i = 0; i < lights.Length; i++)
            lights[i].shadows = outside ? LightShadows.None : original[i];
    }
}
