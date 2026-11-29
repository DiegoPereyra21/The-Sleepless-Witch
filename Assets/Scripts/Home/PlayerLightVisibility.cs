using UnityEngine;

public class PlayerLightVisibility : MonoBehaviour
{
    [SerializeField] private GameObject playerLight;

    private void OnEnable()
    {
        GameProgressManager.Instance.OnWentOutside += Refresh;
        GameProgressManager.Instance.OnWentInside += Refresh;
        GameProgressManager.Instance.OnDayStarted += Refresh;
        GameProgressManager.Instance.OnNightStarted += Refresh;

        Refresh();
    }

    private void OnDisable()
    {
        GameProgressManager.Instance.OnWentOutside -= Refresh;
        GameProgressManager.Instance.OnWentInside -= Refresh;
        GameProgressManager.Instance.OnDayStarted -= Refresh;
        GameProgressManager.Instance.OnNightStarted -= Refresh;
    }

    // La luz solo hace falta afuera y de noche
    private void Refresh()
    {
        GameProgressManager progress = GameProgressManager.Instance;
        playerLight.SetActive(progress.IsOutside && progress.IsNightActive);
    }
}