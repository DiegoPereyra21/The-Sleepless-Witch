using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Aplica el brillo elegido como gamma: aclara u oscurece los tonos medios sin quemar las luces.
// La interfaz no se ve afectada.
public class BrightnessVolume : MonoBehaviour
{
    private const float Priority = 100f;
    // Con el brillo al máximo el gamma sube a 2^Range, y al mínimo baja a 2^-Range
    private const float Range = 0.6f;

    private VolumeProfile profile;
    private Volume volume;
    private LiftGammaGain grading;

    private void Awake()
    {
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        grading = profile.Add<LiftGammaGain>();

        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = Priority;
        volume.sharedProfile = profile;

        GameSettings.Changed += Apply;
        Apply();
    }

    private void OnDestroy()
    {
        GameSettings.Changed -= Apply;
        if (profile != null) Destroy(profile);
    }

    private void Apply()
    {
        float brightness = GameSettings.Brightness;
        float gamma = Mathf.Pow(2f, brightness * Range) - 1f;

        grading.gamma.Override(new Vector4(1f, 1f, 1f, gamma));
        volume.enabled = !Mathf.Approximately(brightness, 0f);
    }
}
