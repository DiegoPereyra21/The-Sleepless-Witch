using UnityEngine;

// Lo que dice Ofelia según lo que pasa en la mesa
public class CraftingFeedback : MonoBehaviour, ICraftingPart
{
    [SerializeField] private string speaker = "Ofelia";

    private CraftingService service;

    public void Bind(CraftingService craftingService)
    {
        service = craftingService;
        service.ProcessRejected += HandleProcessRejected;
        service.BrewFailed += HandleBrewFailed;
        service.CauldronFull += HandleCauldronFull;
    }

    private void OnDestroy()
    {
        if (service == null) return;

        service.ProcessRejected -= HandleProcessRejected;
        service.BrewFailed -= HandleBrewFailed;
        service.CauldronFull -= HandleCauldronFull;
    }

    private void HandleProcessRejected(ProcessCheck reason, TableType station)
    {
        bool mortar = station == TableType.Mortar;

        if (reason == ProcessCheck.WrongStation)
        {
            Say(mortar
                ? GameText.Pick("Esto no va en el mortero.", "That doesn't go in the mortar.")
                : GameText.Pick("Esto no va en la tabla de picar.", "That doesn't go on the cutting board."));
        }
        else if (reason == ProcessCheck.NotProcessable)
        {
            Say(mortar
                ? GameText.Pick("Esto no se puede moler.", "I can't grind this.")
                : GameText.Pick("Esto no se puede cortar.", "I can't chop this."));
        }
    }

    private void HandleBrewFailed(BrewFailure reason)
    {
        if (reason == BrewFailure.PotionToPack)
            Say(GameText.Pick("Primero tengo que empaquetar la poción en la mesita.", "I have to pack the last potion at the small table first."));
        else if (reason == BrewFailure.EmptyCauldron)
            Say(GameText.Pick("El caldero está vacío.", "The cauldron is empty."));
        else if (service.SpoilsWrongMix)
            Say(GameText.Pick("No era ninguna receta... se arruinaron los ingredientes.", "That was no recipe... the ingredients are ruined."));
        else
            Say(GameText.Pick("Ninguna receta coincide con los ingredientes en el caldero.", "No recipe matches what's in the cauldron."));
    }

    private void HandleCauldronFull() => Say(GameText.Pick(
        $"En el caldero entran hasta {CraftingService.MaxIngredientKinds} ingredientes distintos.",
        $"The cauldron only takes {CraftingService.MaxIngredientKinds} different ingredients."));

    private void Say(string message)
    {
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.ShowMessage(speaker, message);
    }
}
