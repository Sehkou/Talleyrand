// Author: Clement PERSYN

using System;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Talleyrand.Utils.Editor
{
    /// <summary>
    /// PropertyDrawer pour <see cref="TagSelectorAttribute"/> offrant l'option <c>&lt;Any (No Filter)&gt;</c> (chaîne vide)
    /// ainsi que la détection explicite d'un Tag supprimé des ProjectSettings.
    /// </summary>
    [CustomPropertyDrawer(typeof(TagSelectorAttribute))]
    public sealed class TagSelectorPropertyDrawer : PropertyDrawer
    {
        private const string NoFilterLabel = "<Any (No Filter)>";

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.String)
            {
                EditorGUI.PropertyField(position, property, label);
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            string[] unityTags = InternalEditorUtility.tags;
            string currentValue = property.stringValue;

            bool isMissingTag = !string.IsNullOrEmpty(currentValue) && Array.IndexOf(unityTags, currentValue) < 0;
            int optionCount = unityTags.Length + 1 + (isMissingTag ? 1 : 0);
            var options = new string[optionCount];
            options[0] = NoFilterLabel;

            int currentIndex = 0;
            for (int i = 0; i < unityTags.Length; i++)
            {
                options[i + 1] = unityTags[i];
                if (!isMissingTag && unityTags[i] == currentValue)
                {
                    currentIndex = i + 1;
                }
            }

            if (isMissingTag)
            {
                currentIndex = optionCount - 1;
                options[currentIndex] = $"<Missing: {currentValue}>";
            }

            EditorGUI.BeginChangeCheck();
            int selectedIndex = EditorGUI.Popup(position, label.text, currentIndex, options);
            if (EditorGUI.EndChangeCheck())
            {
                if (selectedIndex == 0)
                {
                    property.stringValue = string.Empty;
                }
                else if (selectedIndex <= unityTags.Length)
                {
                    property.stringValue = unityTags[selectedIndex - 1];
                }
            }

            EditorGUI.EndProperty();
        }
    }
}
