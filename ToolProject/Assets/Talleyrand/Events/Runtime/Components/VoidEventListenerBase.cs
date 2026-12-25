// Author: Clement PERSYN

using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Talleyrand.Events.Components
{
    /// <summary>
    /// Base abstraite abonnant automatiquement un <see cref="MonoBehaviour"/> à un <see cref="VoidEventChannel"/>
    /// sur le cycle <c>OnEnable</c> / <c>OnDisable</c>, avec mise en cache du delegate (0 allocation sur réactivation).
    /// </summary>
    public abstract class VoidEventListenerBase : MonoBehaviour
    {
        [FormerlySerializedAs("_Event")]
        [SerializeField] private VoidEventChannel _event;

        private Action _cachedHandler;

        protected virtual void OnEnable()
        {
            if (_event != null)
            {
                _cachedHandler ??= OnEventRaised;
                _event.Register(_cachedHandler);
            }
        }

        protected virtual void OnDisable()
        {
            if (_event != null && _cachedHandler != null)
            {
                _event.Unregister(_cachedHandler);
            }
        }

        /// <summary>Méthode appelée à chaque émission du canal.</summary>
        protected abstract void OnEventRaised();
    }
}
