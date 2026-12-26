// Author: Clement PERSYN

using System;
using Talleyrand.Events.StateMachine;
using Talleyrand.Utils.Editor;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Custom Inspector de diagnostic pour toutes les <see cref="FiniteStateMachine{T}"/> et <see cref="ChannelStateMachine{T}"/>.
    /// Affiche en direct l'état courant, l'état précédent, le compteur de transitions et un sélecteur de transition forcée en Play Mode.
    /// </summary>
    [CanEditMultipleObjects]
    [CustomEditor(typeof(FiniteStateMachineBase), true)]
    public sealed class FiniteStateMachineEditor : UnityEditor.Editor
    {
        private Enum _debugSelectedState;
        private Type _cachedEnumType;

        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            if (targets.Length == 1 && target is FiniteStateMachineBase machine)
            {
                DrawDiagnosticsPanel(machine);
            }

            InspectorButtonUtility.DrawButtons(targets);
        }

        private void DrawDiagnosticsPanel(FiniteStateMachineBase machine)
        {
            EditorGUILayout.Space(8f);

            using (new EditorGUILayout.VerticalScope(GUI.skin.box))
            {
                EditorGUILayout.LabelField("State Machine Diagnostics", EditorStyles.boldLabel);

                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUILayout.TextField("Current State", machine.CurrentStateDisplayName);
                    EditorGUILayout.TextField("Previous State", machine.PreviousStateDisplayName);
                    EditorGUILayout.IntField("Registered States", machine.RegisteredStateCount);
                    EditorGUILayout.IntField("Transitions Count", machine.TransitionCount);
                }

                Type enumType = machine.StateEnumType;
                if (enumType != null && enumType.IsEnum)
                {
                    EnsureDebugEnumInitialized(enumType);

                    if (_debugSelectedState != null)
                    {
                        EditorGUILayout.Space(4f);
                        using (new EditorGUI.DisabledScope(!Application.isPlaying))
                        {
                            _debugSelectedState = EditorGUILayout.EnumPopup("Debug Target State", _debugSelectedState);

                            using (new EditorGUILayout.HorizontalScope())
                            {
                                if (GUILayout.Button("Force Transition"))
                                {
                                    machine.DebugForceTransition(_debugSelectedState, forceRestart: false);
                                }

                                if (GUILayout.Button("Force Restart"))
                                {
                                    machine.DebugForceTransition(_debugSelectedState, forceRestart: true);
                                }
                            }
                        }
                    }
                }
            }
        }

        private void EnsureDebugEnumInitialized(Type enumType)
        {
            if (_cachedEnumType == enumType && _debugSelectedState != null)
            {
                return;
            }

            _cachedEnumType = enumType;
            Array values = Enum.GetValues(enumType);
            if (values.Length > 0)
            {
                _debugSelectedState = (Enum)values.GetValue(0);
            }
        }
    }
}
