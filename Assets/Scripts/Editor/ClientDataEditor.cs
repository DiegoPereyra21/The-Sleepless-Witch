using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Inspector de los clientes: nombre, retrato y qué pedidos hace.
[CustomEditor(typeof(ClientData))]
public class ClientDataEditor : Editor
{
    private static bool showTechnical;

    private SerializedProperty id;
    private SerializedProperty displayName;
    private SerializedProperty portrait;
    private SerializedProperty notes;

    private List<QuestData> quests;

    private void OnEnable()
    {
        id = serializedObject.FindProperty("id");
        displayName = serializedObject.FindProperty("displayName");
        portrait = serializedObject.FindProperty("portrait");
        notes = serializedObject.FindProperty("notes");
        quests = null;
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Nombre", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        string name = EditorGUILayout.TextField(new GUIContent("Nombre del cliente", "Es el que se ve en la carta (\"— Nombre\") y en la lista de pedidos."), displayName.stringValue);
        if (EditorGUI.EndChangeCheck()) displayName.stringValue = name;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Retrato", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(portrait, new GUIContent("Imagen", "Se ve en la carta y en la lista de pedidos. Sin imagen se ve un retrato de reemplazo."));

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Notas (solo para vos, no se ven en el juego)", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(notes, GUIContent.none);

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Pedidos de este cliente", EditorStyles.boldLabel);
        DrawQuests();

        EditorGUILayout.Space(8);
        showTechnical = EditorGUILayout.Foldout(showTechnical, "Técnico", true);
        if (showTechnical)
        {
            EditorGUI.BeginChangeCheck();
            string value = EditorGUILayout.TextField(new GUIContent("Id", "Clave única. Solo minúsculas, números y _."), id.stringValue);
            if (EditorGUI.EndChangeCheck()) id.stringValue = value;

            if (string.IsNullOrEmpty(id.stringValue) && GUILayout.Button("Generar id desde el nombre del asset"))
                id.stringValue = IdUtility.Sanitize(target.name);
        }

        EditorGUILayout.HelpBox("Para poder elegirlo en una quest, el cliente tiene que estar en la lista Clients del GameDatabase (Assets/Resources).", MessageType.Info);

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawQuests()
    {
        if (quests == null)
        {
            quests = new List<QuestData>();
            foreach (string guid in AssetDatabase.FindAssets("t:QuestData"))
            {
                QuestData quest = AssetDatabase.LoadAssetAtPath<QuestData>(AssetDatabase.GUIDToAssetPath(guid));
                if (quest != null && quest.Client == target) quests.Add(quest);
            }
        }

        if (quests.Count == 0)
        {
            EditorGUILayout.LabelField("Todavía ninguno.", EditorStyles.miniLabel);
            return;
        }

        foreach (QuestData quest in quests)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField($"{quest.MissionName}  (día {quest.AvailableDay})");
            if (GUILayout.Button("Ver", GUILayout.Width(44))) Selection.activeObject = quest;
            EditorGUILayout.EndHorizontal();
        }
    }
}
