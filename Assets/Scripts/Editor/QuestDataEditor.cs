using UnityEditor;
using UnityEngine;

// Inspector de las quests: lo que hay que completar, en orden, y dónde se ve cada cosa.
[CustomEditor(typeof(QuestData))]
[CanEditMultipleObjects]
public class QuestDataEditor : Editor
{
    private static bool showEnglish;
    private static bool showTechnical;

    private SerializedProperty id;
    private SerializedProperty displayName;
    private SerializedProperty client;
    private SerializedProperty potion;
    private SerializedProperty moneyReward;
    private SerializedProperty availableDay;
    private SerializedProperty summaryEs;
    private SerializedProperty summaryEn;
    private SerializedProperty letterEs;
    private SerializedProperty letterEn;
    private SerializedProperty requires;
    private SerializedProperty tutorialOnly;

    private void OnEnable()
    {
        id = serializedObject.FindProperty("id");
        displayName = serializedObject.FindProperty("displayName");
        client = serializedObject.FindProperty("client");
        potion = serializedObject.FindProperty("potion");
        moneyReward = serializedObject.FindProperty("moneyReward");
        availableDay = serializedObject.FindProperty("availableDay");
        summaryEs = serializedObject.FindProperty("summaryEs");
        summaryEn = serializedObject.FindProperty("summaryEn");
        letterEs = serializedObject.FindProperty("letterEs");
        letterEn = serializedObject.FindProperty("letterEn");
        requires = serializedObject.FindProperty("requires");
        tutorialOnly = serializedObject.FindProperty("tutorialOnly");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        Section("1. Quién lo pide");
        EditorGUILayout.PropertyField(client, new GUIContent("Cliente", "Se elige de la lista de clientes (Assets/Data/Clients). De ahí salen su nombre y su retrato."));
        if (client.objectReferenceValue == null && !tutorialOnly.boolValue && !client.hasMultipleDifferentValues)
            EditorGUILayout.HelpBox("Elegí un cliente: sin cliente la carta sale sin nombre ni retrato.", MessageType.Warning);

        Section("2. Qué pide y cuánto paga");
        EditorGUILayout.PropertyField(potion, new GUIContent("Poción", "La poción que hay que entregar. Los ingredientes salen de su receta."));
        EditorGUILayout.PropertyField(moneyReward, new GUIContent("Paga (monedas)"));
        EditorGUILayout.PropertyField(availableDay, new GUIContent("Llega el día", "Desde qué día de la partida llega la carta al buzón."));

        Section("3. Textos");
        TextField(displayName, "Título del pedido", "Nombre corto de la misión. Se ve en la lista de pedidos y en el libro; en la carta, solo si no hay carta completa.");

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField(new GUIContent("Descripción corta", "Se ve en la lista de pedidos (tecla J). Sin descripción, la lista muestra el estado del pedido."), EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(summaryEs, GUIContent.none);
        if (!summaryEs.hasMultipleDifferentValues && string.IsNullOrWhiteSpace(summaryEs.stringValue) && string.IsNullOrWhiteSpace(summaryEn.stringValue))
            EditorGUILayout.HelpBox("Vacía: en la lista de pedidos se ve \"Falta prepararlo\" / \"Poción lista\".", MessageType.None);

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField(new GUIContent("Carta completa", "Se ve en la carta que sale del buzón, después de \"Querida bruja:\". No hace falta repetir el saludo ni la poción ni la paga: la carta ya los muestra."), EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(letterEs, GUIContent.none);
        if (!letterEs.hasMultipleDifferentValues && string.IsNullOrWhiteSpace(letterEs.stringValue) && string.IsNullOrWhiteSpace(letterEn.stringValue))
            EditorGUILayout.HelpBox("Vacía: la carta muestra solo el título del pedido.", MessageType.None);

        showEnglish = EditorGUILayout.Foldout(showEnglish, "Versión en inglés (opcional, si falta se usa el español)", true);
        if (showEnglish)
        {
            EditorGUILayout.LabelField("Descripción corta (inglés)", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(summaryEn, GUIContent.none);
            EditorGUILayout.LabelField("Carta completa (inglés)", EditorStyles.miniBoldLabel);
            EditorGUILayout.PropertyField(letterEn, GUIContent.none);
        }

        Section("4. Opciones");
        EditorGUILayout.PropertyField(requires, new GUIContent("Llega después de", "Opcional. La carta no llega al buzón hasta que se haya entregado esta otra quest."));
        EditorGUILayout.PropertyField(tutorialOnly, new GUIContent("Es del tutorial", "Las del tutorial solo salen en la escena del tutorial; las demás, solo en la partida."));

        EditorGUILayout.Space(8);
        showTechnical = EditorGUILayout.Foldout(showTechnical, "Técnico", true);
        if (showTechnical) DrawId();

        EditorGUILayout.HelpBox("Para que el buzón la ofrezca, la quest tiene que estar en la lista Quests del GameDatabase (Assets/Resources).", MessageType.Info);

        serializedObject.ApplyModifiedProperties();
    }

    private static void Section(string title)
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
    }

    // Se dibuja a mano para no mostrar el encabezado "Identidad" que trae el campo base
    private static void TextField(SerializedProperty property, string label, string tooltip)
    {
        EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
        EditorGUI.BeginChangeCheck();
        string value = EditorGUILayout.TextField(new GUIContent(label, tooltip), property.stringValue);
        if (EditorGUI.EndChangeCheck()) property.stringValue = value;
        EditorGUI.showMixedValue = false;
    }

    private void DrawId()
    {
        TextField(id, "Id (guardados)", "Clave única que usan los guardados. Cambiarla invalida los guardados existentes.");

        if (!id.hasMultipleDifferentValues && string.IsNullOrEmpty(id.stringValue))
        {
            EditorGUILayout.HelpBox("Falta el id: sin él no se puede guardar el pedido.", MessageType.Error);
            if (targets.Length == 1 && GUILayout.Button("Generar id desde el nombre del asset"))
                id.stringValue = IdUtility.Sanitize(target.name);
        }
    }
}
