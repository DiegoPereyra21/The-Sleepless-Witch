using UnityEditor;
using UnityEngine;

// Para acomodar el frasco: muestra al personaje en cualquier momento de la animación de beber,
// sin tocar su pose guardada
[CustomEditor(typeof(PotionInHand))]
public class PotionInHandEditor : Editor
{
    private float time;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        PotionInHand target = (PotionInHand)this.target;
        AnimationClip clip = target.PreviewClip;
        Animator animator = target.GetComponentInParent<Animator>();

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(
            "Elegí un momento de la animación y mové / rotá este objeto con las herramientas de la escena. " +
            "El frasco se queda pegado a la mano durante toda la animación.", MessageType.Info);

        if (clip == null || animator == null)
        {
            EditorGUILayout.HelpBox("Falta la animación de vista previa o el Animator del personaje.", MessageType.Warning);
            return;
        }

        EditorGUI.BeginChangeCheck();
        time = EditorGUILayout.Slider("Momento (segundos)", time, 0f, clip.length);
        if (EditorGUI.EndChangeCheck()) Preview(animator.gameObject, clip);

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Ver al beber")) { time = 3.6f; Preview(animator.gameObject, clip); }
        if (GUILayout.Button("Volver a la pose normal")) AnimationMode.StopAnimationMode();
        EditorGUILayout.EndHorizontal();
    }

    private void Preview(GameObject root, AnimationClip clip)
    {
        if (!AnimationMode.InAnimationMode()) AnimationMode.StartAnimationMode();

        AnimationMode.BeginSampling();
        AnimationMode.SampleAnimationClip(root, clip, Mathf.Min(time, clip.length));
        AnimationMode.EndSampling();
        SceneView.RepaintAll();
    }

    private void OnDisable()
    {
        if (AnimationMode.InAnimationMode()) AnimationMode.StopAnimationMode();
    }
}
