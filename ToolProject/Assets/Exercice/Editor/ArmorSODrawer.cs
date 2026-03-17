using UnityEngine;
using UnityEditor;

[CustomEditor(typeof(ArmorSO))]
public class ArmorSODrawer : ItemSODrawer
{
    ItemSO _Item;
    public int currentTab;

    private const float PROPORTION = 0.8f;

    protected void OnEnable()
    {
        _Item = (ItemSO)target;
    }
    public override void OnInspectorGUI()
    {
        GUIStyle lStyleLabel = new GUIStyle(EditorStyles.label);
        lStyleLabel.normal.textColor = Color.white;
        lStyleLabel.fontStyle = FontStyle.Bold;

        currentTab = GUILayout.Toolbar(currentTab, new string[] { "ITEM", "ARMOR" });
        serializedObject.Update();

        if (currentTab == 0)
        {
            DrawItemValues();
        }

        if (currentTab == 1)
        {
            EditorGUILayout.Space(EditorGUIUtility.singleLineHeight);
            EditorGUILayout.LabelField("ARMOR", lStyleLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("armor"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("magicResist"));
        }

        DrawIcon();

        serializedObject.ApplyModifiedProperties();
    }

    public void DrawIcon()
    {
        Texture2D lIcon = AssetPreview.GetAssetPreview(_Item.sprite);
        GUI.DrawTexture(new Rect(EditorGUIUtility.currentViewWidth * (1 - PROPORTION) * 0.5f, 200F, EditorGUIUtility.currentViewWidth * PROPORTION, EditorGUIUtility.currentViewWidth * PROPORTION), lIcon);
    }
}
