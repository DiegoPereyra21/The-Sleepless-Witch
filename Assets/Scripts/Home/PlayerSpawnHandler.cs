using UnityEngine;

public class PlayerSpawnHandler : MonoBehaviour
{
    [SerializeField] private CameraTransition cameraTransition;

    private void Start() => cameraTransition.SnapToPlayer();
}