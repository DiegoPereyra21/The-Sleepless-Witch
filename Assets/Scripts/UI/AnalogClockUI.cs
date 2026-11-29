using UnityEngine;
using UnityEngine.UIElements;

[RequireComponent(typeof(UIDocument))]
public class AnalogClockUI : MonoBehaviour
{
    private VisualElement root;
    private VisualElement hourHand;

    private UIDocument uiDocument;

    private void Awake()
    {
        uiDocument = GetComponent<UIDocument>();

        VisualElement uiRoot = uiDocument.rootVisualElement;

        root = uiRoot.Q<VisualElement>("ClockRoot");
        hourHand = uiRoot.Q<VisualElement>("HourHand");

        if (root == null)
            Debug.LogError("AnalogClockUI: No se encontro ClockRoot.");

        if (hourHand == null)
            Debug.LogError("AnalogClockUI: No se encontro HourHand.");
    }

    private void Update()
    {
        if (root == null || hourHand == null)
            return;

        if (GameProgressManager.Instance == null)
            return;

        root.style.display = DisplayStyle.Flex;

        float angle = GameProgressManager.Instance.FullCycleProgress * 360f;

        hourHand.style.rotate = new StyleRotate(new Rotate(new Angle(angle, AngleUnit.Degree)));
    }
}
