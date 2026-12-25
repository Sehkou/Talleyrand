// Author: Clement PERSYN

using System;
using Talleyrand.Utils;
using UnityEngine;
using UnityEngine.Serialization;

namespace Talleyrand.Events.Components
{
    /// <summary>
    /// Composant de test journalisant la réception d'un <see cref="VoidEventChannel"/>.
    /// </summary>
    public sealed class VoidEventDebugListener : MonoBehaviour
    {
        [FormerlySerializedAs("_TestEvent")]
        [SerializeField] private VoidEventChannel _channel;

        [SerializeField] private string _messageSuffix = " received";

        private Action _cachedListener;

        private void OnEnable()
        {
            if (_channel != null)
            {
                _cachedListener ??= LogReceived;
                _channel.Register(_cachedListener);
            }
        }

        private void OnDisable()
        {
            if (_channel != null && _cachedListener != null)
            {
                _channel.Unregister(_cachedListener);
            }
        }

        /// <summary>Émet manuellement le canal assigné.</summary>
        [Button("Emit Channel")]
        public void Emit()
        {
            if (_channel != null)
            {
                _channel.Raise();
            }
        }

        private void LogReceived()
        {
            if (_channel != null)
            {
                Debug.Log($"{_channel.name}{_messageSuffix}", this);
            }
        }
    }
}
