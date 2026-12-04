using UnityEngine;

// Minizona del tutorial: al entrar por primera vez el cartel explica qué se encuentra ahí.
// El TutorialManager las busca solas en la escena.
public class TutorialZone : MonoBehaviour
{
    [SerializeField] private string zoneName = "Zona";
    [SerializeField, TextArea(2, 4)] private string tip;
    [Tooltip("Radio horizontal de la zona, desde este objeto")]
    [SerializeField, Min(1f)] private float radius = 30f;
    [Tooltip("Ingredientes que se consiguen acá: sirven para decirle al jugador dónde buscar lo que le falta")]
    [SerializeField] private ItemData[] items;
    [Tooltip("Orden del recorrido: la flecha lleva a la zona de número menor que todavía tenga algo por juntar")]
    [SerializeField] private int routeOrder;
    [Tooltip("Cómo se nombra en las pistas, por ejemplo 'por el bosque'. Vacío: 'en' + el nombre de la zona")]
    [SerializeField] private string place;

    public string ZoneName => zoneName;
    public string Tip => tip;
    public float Radius => radius;
    public int RouteOrder => routeOrder;
    public string Place => string.IsNullOrWhiteSpace(place) ? "en " + zoneName : place;
    public bool Visited { get; set; }

    public bool Contains(Vector3 position)
    {
        Vector3 offset = position - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= radius * radius;
    }

    public bool Hosts(ItemData item)
    {
        if (items == null || item == null) return false;

        foreach (ItemData candidate in items)
            if (candidate == item) return true;

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.84f, 0.29f, 0.8f);
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
