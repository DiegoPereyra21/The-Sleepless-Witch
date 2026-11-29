using System.Collections;
using UnityEngine;

// La mesita donde se empaqueta la poción recién hecha: Faunita se para enfrente,
// la cámara se corre a mirar y el paquete se arma solo
public class PackingTable : Interactable
{
    private const string PackingState = "Packing";
    private const string IdleState = "Locomotion";

    [SerializeField] private float interactRadius = 3f;
    [SerializeField] private PackingShow show;
    [SerializeField] private CraftingTable craftingTable;

    [Header("Faunita")]
    [Tooltip("Dónde se para y hacia dónde mira (flecha azul)")]
    [SerializeField] private Transform standPoint;
    [SerializeField, Min(0f)] private float blendTime = 0.3f;

    [Header("Cámara")]
    [SerializeField] private CraftingView view;

    [Header("Sonido")]
    [SerializeField] private AK.Wwise.Event startSound;
    [SerializeField] private AK.Wwise.Event doneSound;

    public bool IsBusy { get; private set; }

    // Mientras se empaqueta no hay cartel
    public override string Prompt => IsBusy ? ""
        : HomeStorage.Instance.PotionToPack != null
            ? Localized("Empaquetar la poción", "Pack the potion")
            : Localized("Mesa de empaquetado", "Packing table");

    public override bool IsAvailable => base.IsAvailable && !IsBusy && !GameProgressManager.Instance.IsOutside;
    public override bool IsInRange(Vector3 playerPosition) => IsWithin(playerPosition, interactRadius);

    protected override void OnEnable()
    {
        base.OnEnable();
        if (craftingTable != null) craftingTable.PotionCrafted += RemindToPack;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        if (craftingTable != null) craftingTable.PotionCrafted -= RemindToPack;
    }

    public override void Interact(PlayerInteractor player)
    {
        if (IsBusy) return;

        PotionData potion = HomeStorage.Instance.PotionToPack;
        if (potion == null)
        {
            Say("No tengo ninguna poción para empaquetar.", "I have no potion to pack.");
            return;
        }

        PlayerAutoWalk walker = player.GetComponent<PlayerAutoWalk>();
        if (walker.IsBusy) return;

        StartCoroutine(PackRoutine(player, walker, potion));
    }

    private IEnumerator PackRoutine(PlayerInteractor player, PlayerAutoWalk walker, PotionData potion)
    {
        IsBusy = true;

        PlayerMovement movement = player.GetComponent<PlayerMovement>();
        Animator animator = player.GetComponentInChildren<Animator>();
        CameraTransition cameraTransition = Camera.main.GetComponent<CameraTransition>();
        QuestJournalUI journal = FindFirstObjectByType<QuestJournalUI>();

        player.Capture(this); // la tecla no hace nada hasta terminar
        movement.SetFrozen(true);
        if (journal != null) journal.SetVisible(false);

        cameraTransition.TransitionTo(view.Anchor, view.FieldOfViewFor(Camera.main.aspect), null, false);
        yield return walker.StandAt(standPoint);

        animator.CrossFadeInFixedTime(PackingState, blendTime);
        startSound?.Post(gameObject);

        // Se anota al empezar: si se cierra el juego a mitad, el paquete ya está
        show.Reserve(potion);
        HomeStorage.Instance.Pack(potion);
        HomeStorage.Instance.Save();

        yield return show.Play(potion);

        doneSound?.Post(gameObject);
        animator.CrossFadeInFixedTime(IdleState, blendTime);
        yield return new WaitForSeconds(blendTime);

        walker.LetGo();
        cameraTransition.TransitionToPlayer();
        movement.SetFrozen(false);
        player.Release(this);
        if (journal != null) journal.SetVisible(true);
        IsBusy = false;

        Say("Paquete listo. Ya puedo dejarlo en el buzón.", "The parcel is ready. I can drop it in the mailbox.");
    }

    private void RemindToPack(PotionData potion)
    {
        if (HomeStorage.IsPackable(potion))
            Say("Ahora la empaqueto en la mesita.", "Now to pack it at the small table.");
    }

    private static void Say(string spanish, string english)
    {
        if (DialogueUI.Instance != null)
            DialogueUI.Instance.ShowMessage("Ofelia", Localized(spanish, english));
    }
}
