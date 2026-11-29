using UnityEngine;

// Piezas del paquete. Están acomodadas como quedan armadas; PackingShow las trae una por una.
// Mide 1 de ancho y se apoya en su origen
public class PackageModel : MonoBehaviour
{
    [SerializeField] private Transform paper;
    [SerializeField] private Transform bottom;
    [Tooltip("Una bisagra por lado, en el borde de abajo")]
    [SerializeField] private Transform[] walls;
    [SerializeField] private Transform[] straws;
    [SerializeField] private Transform lid;
    [SerializeField] private Transform[] strings;
    [SerializeField] private Transform bow;
    [SerializeField] private Transform label;
    [SerializeField] private SpriteRenderer labelImage;
    [Tooltip("Dónde se apoya la poción dentro de la caja")]
    [SerializeField] private Transform potionSpot;

    public Transform Paper => paper;
    public Transform Bottom => bottom;
    public Transform[] Walls => walls;
    public Transform[] Straws => straws;
    public Transform Lid => lid;
    public Transform[] Strings => strings;
    public Transform Bow => bow;
    public Transform Label => label;
    public SpriteRenderer LabelImage => labelImage;
    public Transform PotionSpot => potionSpot;
}
