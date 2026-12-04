using UnityEngine;

public class DayWarningNotifier : MonoBehaviour
{
    [SerializeField] private string speakerName = "Ofelia";
    [SerializeField, TextArea(2, 4)]
    private string message = "Ya amaneció: lo del bosque se marchitó hasta la próxima noche. Cuando quiera puedo intentar descansar.";
    [SerializeField] private float displayDuration = 4f;

    private void OnEnable()
    {
        GameProgressManager.Instance.OnDayStarted += ShowWarning;
    }

    private void OnDisable()
    {
        GameProgressManager.Instance.OnDayStarted -= ShowWarning;
    }

    private void ShowWarning()
    {
        DialogueUI.Instance.ShowMessage(speakerName, message, displayDuration);
    }
}