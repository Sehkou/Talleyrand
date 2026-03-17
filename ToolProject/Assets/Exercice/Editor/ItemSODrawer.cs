using UnityEngine;
using UnityEditor;
using UnityEditor.UIElements;

[CustomEditor(typeof(ItemSO))]
public class ItemSODrawer : Editor
{
     
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.EditorToolbar();
        
        DrawItemValues();

        serializedObject.ApplyModifiedProperties();
    }

    protected void DrawItemValues()
    {
        EditorGUILayout.LabelField("SO Drawer", EditorStyles.boldLabel);
        EditorGUILayout.Space(EditorGUIUtility.singleLineHeight);
        EditorGUILayout.LabelField("Item Infos", EditorStyles.helpBox);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("customName"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("id"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("itemRarity"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("sprite"));
    }
}
