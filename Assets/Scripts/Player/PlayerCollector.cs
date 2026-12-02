using System.Collections.Generic;
using UnityEngine;
using Game.Collectibles;
//para q el player al apretar "E" agfgarre directamente el hongo, hada o baya o lo que sea
public class PlayerCollector : MonoBehaviour
{
    [SerializeField] private float collectRadius = 1.5f;
    [SerializeField] private LayerMask collectibleLayer;
    [SerializeField] private PlayerInventory inventory;
    //para cesto interactivo
    [SerializeField] private BasketDisplay basketDisplay;
    //para avisar q tiene q pausarse el movimiento del player cuando recolecta algo, usar oninteract
    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private Animator animator;

    // Sonido de pickup
    [SerializeField] private AK.Wwise.Event pickupEvent;

    [SerializeField] private float pickupDelay = 0.2f; //tiempo para que la animación de agacharse se asiente antes de que el item salga volando al canasto

    // Lo que entró al canasto: el HUD lo muestra como aviso
    public static event System.Action<ItemData, int> ItemCollected;

    public bool CollectionBlocked { get; set; }
    public void Collect(Collectible target)
    {
        if (basketDisplay.IsOpen) return;
        if (playerMovement.IsPickupInProgress) return;
        if (target == null || target.IsCollected) return;

        // se revisa antes de agarrarlo, para no hacer desaparecer algo que no entra
        if (!inventory.Container.CanAdd(ItemKey.Raw(target.Item), target.Value))
        {
            DialogueUI.Instance.ShowMessage("Ofelia", "No me entra nada más en el canasto.");
            return;
        }

        if (!GameProgressManager.Instance.IsNightActive)
        {
            DialogueUI.Instance.ShowMessage("Ofelia", "De día esto está marchito. Hay que esperar a la noche.");
            return;
        }

        if (CollectionBlocked)
        {
            DialogueUI.Instance.ShowMessage("Ofelia", "Todavía no acepté todos los pedidos, mejor reviso el buzón primero.");
            return;
        }

        // el hada deja de escapar apenas se la agarra
        if (target.TryGetComponent(out FairyHover fairy))
            fairy.Catch();

        playerMovement.FreezeMovement(target.FreezeDuration);
        animator.SetTrigger("Interact");

        StartCoroutine(CollectAfterDelay(target));
    }

    private System.Collections.IEnumerator CollectAfterDelay(Collectible target)
    {
        yield return new WaitForSeconds(pickupDelay);
        if (target == null) yield break;

        ItemData item = target.Item;
        int value = target.Value;
        Vector3 from = VisibleCenter(target);

        target.Collect(() =>
        {
            pickupEvent.Post(gameObject);

            if (!inventory.TryAdd(item, value)) return;

            ItemCollected?.Invoke(item, value);

            // lo que se "chupa" sale desde donde terminó; los árboles y arbustos sueltan desde su follaje
            Vector3 origin = target.ConsumedOnCollect ? target.transform.position : from;

            for (int i = 0; i < value; i++)
                basketDisplay.Drop(item, origin);
        });
    }

    private static Vector3 VisibleCenter(Collectible target)
    {
        Renderer part = target.GetComponentInChildren<Renderer>();
        return part != null ? part.bounds.center : target.transform.position;
    }

    //hace como un collider frente al player para que "agarre" lo que tenga al frente suyo(luego tengo q hacer un inventario en el player para q los "guarde")
    public void AddNearby(List<Interactable> results)
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, collectRadius, collectibleLayer);

        foreach (var hit in hits)
        {
            if (hit.TryGetComponent(out Collectible c))
                results.Add(c);
        }
    }
}