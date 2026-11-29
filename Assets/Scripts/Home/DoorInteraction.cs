using System.Collections;
using UnityEngine;

public class DoorInteraction : Interactable
{
    [SerializeField] private float interactRadius = 2f;
    [SerializeField] private PlayerInventory inventory;
    [SerializeField] private BasketDisplay basketDisplay;
    [SerializeField] private CameraTransition cameraTransition;
    [SerializeField] private QuestManager questManager;

    [SerializeField] private CharacterController playerController;
    [SerializeField] private DoorPassage passage;
    [Tooltip("Lleva lo del canasto volando hasta la mesa")]
    [SerializeField] private BasketUnload unload;

    public bool EntryBlocked { get; set; }
    public string BlockedMessage { get; set; } = "No puedo entrar todavía.";

    public override string Prompt => Localized("Entrar a la casa", "Go inside");
    public override bool IsAvailable => base.IsAvailable && GameProgressManager.Instance.IsOutside;
    public override bool IsInRange(Vector3 playerPosition) => IsWithin(playerPosition, interactRadius);

    public override void Interact(PlayerInteractor player)
    {
        if (EntryBlocked)
        {
            DialogueUI.Instance.ShowMessage("Ofelia", BlockedMessage);
            return;
        }

        int carried = inventory.TotalCount;

        playerController.GetComponent<PlayerAutoWalk>()
            .PassDoor(passage, true, cameraTransition, StoreBasket, () => Arrived(carried));
    }

    // Pasa con la pantalla en negro, antes de aparecer adentro
    private IEnumerator StoreBasket()
    {
        unload.Hold(inventory.Container.Contents);
        HomeStorage.Instance.Deposit(inventory);
        basketDisplay.ClearAll();
        basketDisplay.SetAvailable(false);
        GameProgressManager.Instance.MarkInside();
        GameSaveSystem.SaveAll(questManager);
        yield break;
    }

    private void Arrived(int carried)
    {
        if (carried <= 0) return;

        // Entra mirando la mesa, para ver llegar las cosas
        playerController.GetComponent<PlayerLook>().FaceDirection(unload.Focus - playerController.transform.position);
        playerController.GetComponent<PlayerMovement>().ResetMotion();
        unload.Send();

        DialogueUI.Instance.ShowMessage("Ofelia", Localized(
            "Cada cosa del canasto a su lugar en la mesa.",
            "Everything in my basket, off to its place on the table."));
    }
}