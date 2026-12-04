using UnityEditor;

// Inspector de los ítems: oculta la imagen cortada cuando la hoja del grimorio es B, que no la usa.
[CustomEditor(typeof(ItemData))]
[CanEditMultipleObjects]
public class ItemDataEditor : Editor
{
    private static readonly string[] OnlyAandC = { "grimoireCutImage" };

    private SerializedProperty grimoireTemplate;

    private void OnEnable()
    {
        grimoireTemplate = serializedObject.FindProperty("grimoireTemplate");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        bool hideAandC = !grimoireTemplate.hasMultipleDifferentValues
            && grimoireTemplate.enumValueIndex == (int)GrimoireTemplate.B;

        if (hideAandC)
        {
            string[] excluded = new string[OnlyAandC.Length + 1];
            excluded[0] = "m_Script";
            OnlyAandC.CopyTo(excluded, 1);
            DrawPropertiesExcluding(serializedObject, excluded);
        }
        else
        {
            DrawPropertiesExcluding(serializedObject, "m_Script");
        }

        serializedObject.ApplyModifiedProperties();
    }
}
