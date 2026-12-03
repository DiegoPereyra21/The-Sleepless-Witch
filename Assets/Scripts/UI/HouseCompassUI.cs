using UnityEngine;
using UnityEngine.UIElements;

// La flecha que apunta a la casa está oculta en todo momento.
[RequireComponent(typeof(UIDocument))]
public class HouseCompassUI : MonoBehaviour
{
    private void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("CompassRoot");
        if (root != null)
            root.style.display = DisplayStyle.None;
    }
}
