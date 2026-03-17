using UnityEngine;
using UnityEditor;
using System;
using UnityEngine.UI;

[CustomPropertyDrawer(typeof(ButtonAttribute))]
public class ButtonPropertyDrawer : PropertyDrawer
{
    public override void OnGUI(Rect pPosition, SerializedProperty pProperty, GUIContent pLabel)
    {
        if (pProperty.propertyType == SerializedPropertyType.String)
        {
            EditorGUI.BeginProperty(pPosition, pLabel, pProperty);

            pProperty.stringValue = EditorGUI.TagField(pPosition, pLabel, pProperty.stringValue);

            EditorGUI.EndProperty();
        }
        else
        {
            EditorGUI.PropertyField(pPosition, pProperty, pLabel);
        }
        
    }
}
