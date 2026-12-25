// Author: Clement PERSYN

using UnityEditor;
using UnityEngine;

namespace Talleyrand.Events.Editor
{
    /// <summary>
    /// Purge automatiquement les abonnés de tous les <see cref="EventChannelBase"/> chargés
    /// à la sortie du Play Mode (support complet de Enter Play Mode Options sans Domain Reload).
    /// </summary>
    [InitializeOnLoad]
    internal static class EventChannelPlayModeReset
    {
        static EventChannelPlayModeReset()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state != PlayModeStateChange.ExitingPlayMode)
            {
                return;
            }

            EventChannelBase[] channels = Resources.FindObjectsOfTypeAll<EventChannelBase>();
            for (int i = 0; i < channels.Length; i++)
            {
                if (channels[i] != null)
                {
                    channels[i].ClearListeners();
                }
            }
        }
    }
}
