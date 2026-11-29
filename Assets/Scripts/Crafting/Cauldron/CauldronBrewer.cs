using System;
using System.Collections;
using UnityEngine;

// Secuencia de preparar: revolver, resolver la receta y mostrar la poción, o el fallo
public class CauldronBrewer : MonoBehaviour, ICraftingPart
{
    [SerializeField] private CauldronLadle ladle;
    [SerializeField] private CauldronView cauldron;
    [SerializeField] private PotionShowcase showcase;
    [SerializeField] private CauldronEffects effects;
    [Tooltip("Segundos entre el estallido y la aparición de la poción")]
    [SerializeField, Min(0f)] private float revealDelay = 0.6f;

    public event Action<PotionData> PotionCrafted;

    private CraftingService service;
    private bool brewing;

    public void Bind(CraftingService craftingService) => service = craftingService;

    private void OnEnable() => ladle.Clicked += Brew;

    private void OnDisable()
    {
        ladle.Clicked -= Brew;

        if (!brewing) return;

        brewing = false;
        StopAllCoroutines(); // desactivar solo el componente no las corta
        effects.Stop();
        cauldron.Restore();
        service.EndBusy();
    }

    private void Brew()
    {
        if (brewing || service == null || !service.CanBrew()) return;

        StartCoroutine(BrewRoutine());
    }

    private IEnumerator BrewRoutine()
    {
        brewing = true;
        service.BeginBusy();

        Coroutine swallow = StartCoroutine(cauldron.Swallow(ladle.StirTime));
        yield return ladle.Stir();
        yield return swallow;

        bool succeeds = service.HasRecipe();
        yield return effects.Rumble(succeeds);

        PotionData potion = null;

        if (succeeds)
        {
            effects.Burst();
            yield return new WaitForSeconds(revealDelay);

            potion = service.Brew();
            if (potion != null) yield return showcase.Play(potion);
        }
        else
        {
            service.Brew();
            effects.Burst();
            yield return effects.FloatSkull();
        }

        brewing = false;
        service.EndBusy();

        if (potion != null)
            PotionCrafted?.Invoke(potion);
    }
}
