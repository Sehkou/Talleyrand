// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Utils.Editor
{
    /// <summary>
    /// Utilitaire de rendu des méthodes annotées <see cref="ButtonAttribute"/> dans l'Inspector.
    /// Met en cache la réflexion par <see cref="Type"/> (0 réflexion par frame <c>OnGUI</c>).
    /// </summary>
    public static class InspectorButtonUtility
    {
        private readonly struct CachedButtonMethod
        {
            public readonly MethodInfo Method;
            public readonly string DisplayLabel;
            public readonly ButtonExecutionMode Mode;
            public readonly bool HasUnsupportedParameters;

            public CachedButtonMethod(MethodInfo method, ButtonAttribute attribute)
            {
                Method = method;
                Mode = attribute.Mode;
                HasUnsupportedParameters = method.GetParameters().Length > 0;
                DisplayLabel = string.IsNullOrWhiteSpace(attribute.Label)
                    ? ObjectNames.NicifyVariableName(method.Name)
                    : attribute.Label;
            }
        }

        private static readonly Dictionary<Type, CachedButtonMethod[]> Cache = new Dictionary<Type, CachedButtonMethod[]>();

        /// <summary>
        /// Dessine tous les boutons <see cref="ButtonAttribute"/> déclarés sur le type des cibles inspectées.
        /// </summary>
        public static void DrawButtons(UnityEngine.Object[] targets)
        {
            if (targets == null || targets.Length == 0 || targets[0] == null)
            {
                return;
            }

            Type targetType = targets[0].GetType();
            if (!Cache.TryGetValue(targetType, out CachedButtonMethod[] buttons))
            {
                buttons = ReflectButtons(targetType);
                Cache[targetType] = buttons;
            }

            if (buttons.Length == 0)
            {
                return;
            }

            EditorGUILayout.Space(6f);
            bool isPlaying = Application.isPlaying;

            for (int i = 0; i < buttons.Length; i++)
            {
                CachedButtonMethod entry = buttons[i];

                if (entry.HasUnsupportedParameters)
                {
                    EditorGUILayout.HelpBox(
                        $"[Button] on '{targetType.Name}.{entry.Method.Name}' is ignored because the method takes parameters.",
                        MessageType.Warning);
                    continue;
                }

                bool canExecute = entry.Mode switch
                {
                    ButtonExecutionMode.PlayModeOnly => isPlaying,
                    ButtonExecutionMode.EditModeOnly => !isPlaying,
                    _ => true
                };

                string suffix = entry.Mode switch
                {
                    ButtonExecutionMode.PlayModeOnly when !isPlaying => " (Play Mode Only)",
                    ButtonExecutionMode.EditModeOnly when isPlaying => " (Edit Mode Only)",
                    _ => string.Empty
                };

                using (new EditorGUI.DisabledScope(!canExecute))
                {
                    if (GUILayout.Button(entry.DisplayLabel + suffix))
                    {
                        InvokeOnTargets(entry.Method, targets);
                    }
                }
            }
        }

        private static void InvokeOnTargets(MethodInfo method, UnityEngine.Object[] targets)
        {
            if (method.IsStatic)
            {
                method.Invoke(null, null);
                return;
            }

            for (int t = 0; t < targets.Length; t++)
            {
                UnityEngine.Object targetObj = targets[t];
                if (targetObj == null)
                {
                    continue;
                }

                if (!Application.isPlaying)
                {
                    Undo.RecordObject(targetObj, $"Invoke {method.Name}");
                }

                method.Invoke(targetObj, null);

                if (!Application.isPlaying)
                {
                    EditorUtility.SetDirty(targetObj);
                }
            }
        }

        private static CachedButtonMethod[] ReflectButtons(Type type)
        {
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var found = new List<CachedButtonMethod>();
            var visitedNames = new HashSet<string>();

            Type cursor = type;
            while (cursor != null && cursor != typeof(MonoBehaviour) && cursor != typeof(ScriptableObject) && cursor != typeof(UnityEngine.Object))
            {
                MethodInfo[] methods = cursor.GetMethods(Flags | BindingFlags.DeclaredOnly);
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    var attr = method.GetCustomAttribute<ButtonAttribute>(inherit: false);
                    if (attr == null)
                    {
                        continue;
                    }

                    // Évite les doublons sur les overrides virtuels
                    string signatureKey = method.Name;
                    if (visitedNames.Add(signatureKey))
                    {
                        found.Add(new CachedButtonMethod(method, attr));
                    }
                }

                cursor = cursor.BaseType;
            }

            return found.Count == 0 ? Array.Empty<CachedButtonMethod>() : found.ToArray();
        }
    }

    [CanEditMultipleObjects]
    [CustomEditor(typeof(MonoBehaviour), editorForChildClasses: true, isFallback = true)]
    internal sealed class MonoBehaviourButtonFallbackEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            InspectorButtonUtility.DrawButtons(targets);
        }
    }

    [CanEditMultipleObjects]
    [CustomEditor(typeof(ScriptableObject), editorForChildClasses: true, isFallback = true)]
    internal sealed class ScriptableObjectButtonFallbackEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            InspectorButtonUtility.DrawButtons(targets);
        }
    }
}
