using UnityEngine;

// Piezas del paquete. Están acomodadas como quedan armadas; PackingShow las trae una por una.
// Mide 1 de largo y se apoya en su origen
public class PackageModel : MonoBehaviour
{
    [Header("Hoja de papel")]
    [Tooltip("Se apoya primero, abierta, y sobre ella se arma todo")]
    [SerializeField] private PaperSheet sheet;

    [Header("Caja de cartón")]
    [SerializeField] private Transform bottom;
    [Tooltip("Una bisagra por lado, en el borde de abajo")]
    [SerializeField] private Transform[] walls;
    [Tooltip("Una por lado, en su borde de arriba; primero las que se cierran antes. Sin rotar, siguen derechas")]
    [SerializeField] private Transform[] flaps;
    [SerializeField] private Transform[] straws;
    [Tooltip("Dónde se apoya la poción dentro de la caja")]
    [SerializeField] private Transform potionSpot;

    [Header("Paquete envuelto")]
    [Tooltip("El papel ya cerrado alrededor de la caja, con sus puntas")]
    [SerializeField] private Transform wrap;
    [Tooltip("Vueltas de cordel. Sus hijos son los tramos, de abajo hacia arriba")]
    [SerializeField] private Transform[] strings;
    [Tooltip("Pivote en el nudo")]
    [SerializeField] private Transform bow;
    [Tooltip("El lacre, con el pivote abajo")]
    [SerializeField] private Transform seal;

    public PaperSheet Sheet => sheet;
    public Transform Bottom => bottom;
    public Transform[] Walls => walls;
    public Transform[] Flaps => flaps;
    public Transform[] Straws => straws;
    public Transform PotionSpot => potionSpot;
    public Transform Wrap => wrap;
    public Transform[] Strings => strings;
    public Transform Bow => bow;
    public Transform Seal => seal;
}
