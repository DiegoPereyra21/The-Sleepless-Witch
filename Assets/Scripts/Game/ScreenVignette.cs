using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Dibuja la viñeta elegida sobre la imagen de la cámara principal. La interfaz queda por encima.
public class ScreenVignette : MonoBehaviour
{
    // Tiene que estar en Assets/Resources para que entre en el build
    private const string ShaderPath = "Shaders/Vignette";

    private Material material;
    private VignettePass pass;
    private bool visible;

    private void Awake()
    {
        Shader shader = Resources.Load<Shader>(ShaderPath);
        if (shader == null)
        {
            Debug.LogError($"[ScreenVignette] No se encontró 'Resources/{ShaderPath}.shader'.");
            return;
        }

        material = new Material(shader);
        pass = new VignettePass(material) { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };

        GameSettings.Changed += Apply;
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        Apply();
    }

    private void OnDestroy()
    {
        GameSettings.Changed -= Apply;
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        if (material != null) Destroy(material);
    }

    private void Apply()
    {
        int style = GameSettings.VignetteStyle;
        float strength = GameSettings.VignetteIntensity;

        // El estilo 0 es "Ninguna"
        visible = style > 0 && strength > 0f;
        if (!visible) return;

        VignetteStyle.All[style].ApplyTo(material);
        material.SetFloat("_Strength", strength);
    }

    private void OnBeginCameraRendering(ScriptableRenderContext context, Camera view)
    {
        // Solo la cámara del juego: las que dibujan a una textura quedan limpias
        if (!visible || view.cameraType != CameraType.Game || view.targetTexture != null) return;
        if (!view.CompareTag("MainCamera")) return;

        view.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    private class VignettePass : ScriptableRenderPass
    {
        private class PassData
        {
            public Material Material;
        }

        private readonly Material material;

        public VignettePass(Material material) => this.material = material;

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resources = frameData.Get<UniversalResourceData>();

            using var builder = renderGraph.AddRasterRenderPass<PassData>("Vignette", out PassData data);
            data.Material = material;
            builder.SetRenderAttachment(resources.activeColorTexture, 0);
            builder.SetRenderFunc((PassData d, RasterGraphContext context) =>
                context.cmd.DrawProcedural(Matrix4x4.identity, d.Material, 0, MeshTopology.Triangles, 3, 1));
        }
    }
}
