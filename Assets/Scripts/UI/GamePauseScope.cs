using UnityEngine;
using Unity.Cinemachine;

// Congela el juego y suelta el mouse mientras hay una pantalla abierta; al cerrarla lo deja como estaba.
// Si el cursor ya estaba libre (canasto, crafteo) no lo toca.
public class GamePauseScope
{
    private bool paused;
    private float timeScaleBefore = 1f;
    private bool cursorReleased;
    private CinemachineInputAxisController lookController;

    public void Begin()
    {
        if (paused) return;

        paused = true;
        timeScaleBefore = Time.timeScale;
        Time.timeScale = 0f;

        if (Cursor.lockState != CursorLockMode.Locked) return;

        cursorReleased = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (lookController == null)
            lookController = Object.FindFirstObjectByType<CinemachineInputAxisController>();

        if (lookController != null)
            lookController.enabled = false;
    }

    public void End()
    {
        if (!paused) return;

        paused = false;
        Time.timeScale = timeScaleBefore;

        if (!cursorReleased) return;

        cursorReleased = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (lookController != null)
            lookController.enabled = true;
    }
}
