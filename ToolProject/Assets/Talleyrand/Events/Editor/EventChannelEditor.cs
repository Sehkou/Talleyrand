// Author: Clement PERSYN

using Talleyrand.Utils.Editor;
using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Custom Inspector unifié pour tous les <see cref="EventChannelBase"/> et leurs sous-classes typées.
    /// Préserve l'affichage de tous les champs sérialisés (dont le payload de debug) et permet l'émission manuelle.
    /// </summary>
    [CustomEditor(typeof(EventChannelBase), true)]
    public sealed class EventChannelEditor : UnityEditor.Editor
    {
        public override bool RequiresConstantRepaint() => Application.isPlaying;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var channel = (EventChannelBase)target;

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Runtime Diagnostics", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.IntField("Active Listeners", channel.ListenerCount);
            }

            EditorGUILayout.Space(4f);

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Raise Debug Event (Play Mode)"))
                {
                    channel.RaiseDebug();
                }
            }

            if (GUILayout.Button("Ping Asset in Project"))
            {
                EditorGUIUtility.PingObject(channel);
            }

            InspectorButtonUtility.DrawButtons(targets);
        }
    }
}
