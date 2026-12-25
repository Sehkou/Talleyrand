// Author: Clement PERSYN

using System;
using UnityEngine;
using UnityEngine.Events;

namespace Talleyrand.Events.Components
{
    /// <summary>
    /// Base abstraite abonnant automatiquement un <see cref="MonoBehaviour"/> à un <see cref="EventChannel{T}"/>
    /// sur <c>OnEnable</c> / <c>OnDisable</c>, avec delegate mis en cache (0 allocation sur réactivation).
    /// </summary>
    /// <typeparam name="T">Type du payload écouté.</typeparam>
    public abstract class EventListenerBase<T> : MonoBehaviour
    {
        [SerializeField] private EventChannel<T> _channel;

        private Action<T> _cachedHandler;

        protected virtual void OnEnable()
        {
            if (_channel != null)
            {
                _cachedHandler ??= OnEventRaised;
                _channel.Register(_cachedHandler);
            }
        }

        protected virtual void OnDisable()
        {
            if (_channel != null && _cachedHandler != null)
            {
                _channel.Unregister(_cachedHandler);
            }
        }

        /// <summary>Méthode appelée à chaque réception d'un payload sur le canal.</summary>
        protected abstract void OnEventRaised(T payload);
    }

    /// <summary>
    /// Base générique reliant un <see cref="EventChannel{T}"/> à un <see cref="UnityEvent{T0}"/> dans l'Inspector.
    /// </summary>
    /// <typeparam name="T">Type du payload transmis au <see cref="UnityEvent{T0}"/>.</typeparam>
    public abstract class UnityEventListener<T> : EventListenerBase<T>
    {
        [SerializeField] private UnityEvent<T> _response;

        protected override void OnEventRaised(T payload)
        {
            _response?.Invoke(payload);
        }
    }
}
