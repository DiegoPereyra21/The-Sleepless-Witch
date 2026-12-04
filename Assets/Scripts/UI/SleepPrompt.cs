using System;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Aviso de Sí / No de la cama. El aspecto está en SleepPrompt.uxml, que va dentro del documento de DayTransition.
// El juego queda en pausa mientras se decide.
[RequireComponent(typeof(UIDocument))]
public class SleepPrompt : MonoBehaviour
{
    private VisualElement overlay;
    private Label message;
    private Action<bool> answer;
    private float timeScaleBefore;
    private bool cursorWasLocked;
    private CinemachineInputAxisController look;

    public bool IsOpen => answer != null;

    private static SleepPrompt openPrompt;

    // La tecla de pausa cierra el aviso como un No, en vez de abrir la pausa encima
    public static bool CloseIfOpen()
    {
        if (openPrompt == null || !openPrompt.IsOpen) return false;
        openPrompt.Close(false);
        return true;
    }

    private void Awake()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;

        overlay = root.Q<VisualElement>("SleepPromptRoot");
        message = root.Q<Label>("SleepPromptText");

        Button yes = root.Q<Button>("SleepYesButton");
        Button no = root.Q<Button>("SleepNoButton");
        yes.text = GameText.Pick("Sí", "Yes");
        yes.clicked += () => Close(true);
        no.clicked += () => Close(false);
    }

    public void Ask(string text, Action<bool> onAnswer)
    {
        if (IsOpen) return;

        message.text = text;
        overlay.style.display = DisplayStyle.Flex;

        answer = onAnswer;
        openPrompt = this;
        timeScaleBefore = Time.timeScale;
        Time.timeScale = 0f;

        cursorWasLocked = UnityEngine.Cursor.lockState == CursorLockMode.Locked;
        if (cursorWasLocked)
        {
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            if (look == null) look = FindFirstObjectByType<CinemachineInputAxisController>();
            if (look != null) look.enabled = false;
        }
    }

    // Enter o S/Y aceptan, N rechaza. Esc lo cierra desde el menú de pausa
    private void Update()
    {
        if (!IsOpen || Keyboard.current == null) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard.enterKey.wasPressedThisFrame || keyboard.yKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame)
            Close(true);
        else if (keyboard.nKey.wasPressedThisFrame)
            Close(false);
    }

    private void Close(bool accepted)
    {
        if (!IsOpen) return;

        overlay.style.display = DisplayStyle.None;
        Time.timeScale = timeScaleBefore;

        if (cursorWasLocked)
        {
            UnityEngine.Cursor.lockState = CursorLockMode.Locked;
            UnityEngine.Cursor.visible = false;
            if (look != null) look.enabled = true;
        }

        Action<bool> callback = answer;
        answer = null;
        if (openPrompt == this) openPrompt = null;
        callback(accepted);
    }
}
