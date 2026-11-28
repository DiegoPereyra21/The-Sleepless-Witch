using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Nombre y cantidad debajo de cada ingrediente que flota junto al caldero
[RequireComponent(typeof(UIDocument))]
public class CauldronLabelsUI : MonoBehaviour
{
    [SerializeField] private CraftingRoom room;
    [SerializeField] private CauldronView cauldron;

    private readonly List<VisualElement> chips = new List<VisualElement>();
    private VisualElement layer;

    private void OnEnable()
    {
        chips.Clear();
        layer = GetComponent<UIDocument>().rootVisualElement.Q<VisualElement>("CauldronLabels");
    }

    // La cámara y los ítems se mueven en Update: las etiquetas se acomodan al final del cuadro
    private void LateUpdate()
    {
        Camera view = Camera.main;
        bool visible = room.IsInside && !cauldron.IsSwallowing && Time.timeScale > 0f && view != null;
        layer.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
        if (!visible) return;

        IReadOnlyList<CauldronItem> items = cauldron.Items;

        while (chips.Count < items.Count)
            chips.Add(CreateChip());

        for (int i = 0; i < chips.Count; i++)
        {
            bool used = i < items.Count;
            chips[i].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
            if (used) Place(chips[i], items[i], view);
        }
    }

    private void Place(VisualElement chip, CauldronItem item, Camera view)
    {
        ((Label)chip[0]).text = $"x{item.Count}";
        ((Label)chip[1]).text = item.Key.DisplayName;

        Transform target = item.transform;
        Vector3 below = target.position - view.transform.up * (target.parent.lossyScale.y * cauldron.ItemSize * 0.52f);
        Vector3 point = view.WorldToViewportPoint(below);

        chip.style.left = Length.Percent(point.x * 100f);
        chip.style.top = Length.Percent((1f - point.y) * 100f);
    }

    private VisualElement CreateChip()
    {
        VisualElement chip = new VisualElement { pickingMode = PickingMode.Ignore };
        chip.AddToClassList("chip");

        Label count = new Label { pickingMode = PickingMode.Ignore };
        count.AddToClassList("chip__count");

        Label name = new Label { pickingMode = PickingMode.Ignore };
        name.AddToClassList("chip__name");

        chip.Add(count);
        chip.Add(name);
        layer.Add(chip);
        return chip;
    }
}
