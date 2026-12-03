
using UnityEngine;
using UnityEngine.InputSystem;
using System;
using System.IO;

public class ScreenshotManager : MonoBehaviour
{
    [Header("Screenshot Settings")]
    [SerializeField] private int resolutionMultiplier = 2;

    private string screenshotFolder;

    private void Awake()
    {
        if (Application.isEditor)
        {
            screenshotFolder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Screenshots");
        }
        else
        {
            screenshotFolder = Path.Combine(Application.persistentDataPath, "Screenshots");
        }

        Directory.CreateDirectory(screenshotFolder);

        Debug.Log("Screenshot folder: " + screenshotFolder);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame)
        {
            TakeScreenshot();
        }
    }

    public void TakeScreenshot()
    {
        string fileName = "Screenshot_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png";

        string fullPath = Path.Combine(screenshotFolder, fileName);

        ScreenCapture.CaptureScreenshot(fullPath, resolutionMultiplier);

        Debug.Log("Capturing Game View: " + fullPath);
    }
}
