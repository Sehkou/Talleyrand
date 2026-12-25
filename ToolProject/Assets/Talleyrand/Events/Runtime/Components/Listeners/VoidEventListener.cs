// Author: Clement PERSYN

using UnityEngine;
using UnityEngine.Events;

namespace Talleyrand.Events.Components
{
    /// <summary>
    /// Composant concret reliant un <see cref="VoidEventChannel"/> à un <see cref="UnityEvent"/> directement dans l'Inspector.
    /// </summary>
    public sealed class VoidEventListener : VoidEventListenerBase
    {
        [SerializeField] private UnityEvent _response;

        protected override void OnEventRaised()
        {
            _response?.Invoke();
        }
    }
}
