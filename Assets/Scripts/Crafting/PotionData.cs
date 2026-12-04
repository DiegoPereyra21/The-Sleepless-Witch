using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class PotionIngredient
{
    [SerializeField] private ItemData item;
    [SerializeField] private ItemState state;
    [SerializeField, Min(1)] private int amount = 1;

    public ItemData Item => item;
    public ItemState State => state;
    public int Amount => amount;
    public ItemKey Key => new ItemKey(item, state);
}

[CreateAssetMenu(fileName = "NewPotion", menuName = "Game Data/Potion")]
public class PotionData : GameDataAsset
{
    [TextArea(2, 4)]
    [SerializeField] private string description;
    [SerializeField] private Sprite image;

    [Header("Grimorio")]
    [Tooltip("Título de la página, en español. Vacío = usa el nombre de arriba.")]
    [SerializeField] private string spanishName;
    [Tooltip("Subtítulo de la página, el nombre en latín.")]
    [SerializeField] private string latinName;
    [Tooltip("Nota de Ofelia en la página de la poción.")]
    [TextArea(2, 4)]
    [SerializeField] private string ofeliaNote;
    [Tooltip("Modelo para el showcase, la caja y el área de entregas.")]
    [SerializeField] private GameObject model;
    [SerializeField] private List<PotionIngredient> ingredients = new List<PotionIngredient>();

    public string Description => description;
    public Sprite Image => image;
    public string SpanishName => string.IsNullOrEmpty(spanishName) ? DisplayName : spanishName;
    public string LatinName => latinName;
    public string OfeliaNote => ofeliaNote;
    public GameObject Model => model;
    public IReadOnlyList<PotionIngredient> Ingredients => ingredients;

    // Suma entradas repetidas del mismo ítem+estado.
    public Dictionary<ItemKey, int> GetRequirements()
    {
        Dictionary<ItemKey, int> result = new Dictionary<ItemKey, int>();

        foreach (PotionIngredient ingredient in ingredients)
        {
            if (ingredient == null || ingredient.Item == null || ingredient.Amount <= 0) continue;

            result.TryGetValue(ingredient.Key, out int current);
            result[ingredient.Key] = current + ingredient.Amount;
        }

        return result;
    }
}