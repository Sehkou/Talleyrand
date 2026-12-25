// Author: Clement PERSYN

using System;

namespace Talleyrand.Events
{
    /// <summary>
    /// Jeton de désinscription léger pour un <see cref="VoidEventChannel"/>.
    /// Zéro allocation heap tant qu'il est conservé en tant que struct (non boxé en <see cref="IDisposable"/>).
    /// </summary>
    public readonly struct EventSubscription : IDisposable
    {
        private readonly VoidEventChannel _channel;
        private readonly Action _listener;

        internal EventSubscription(VoidEventChannel channel, Action listener)
        {
            _channel = channel;
            _listener = listener;
        }

        /// <summary>Désinscrit le callback de façon idempotente.</summary>
        public void Dispose()
        {
            if (_channel != null && _listener != null)
            {
                _channel.Unregister(_listener);
            }
        }
    }

    /// <summary>
    /// Jeton de désinscription léger pour un <see cref="EventChannel{T}"/>.
    /// Zéro allocation heap tant qu'il est conservé en tant que struct (non boxé en <see cref="IDisposable"/>).
    /// </summary>
    /// <typeparam name="T">Type du payload du canal.</typeparam>
    public readonly struct EventSubscription<T> : IDisposable
    {
        private readonly EventChannel<T> _channel;
        private readonly Action<T> _listener;

        internal EventSubscription(EventChannel<T> channel, Action<T> listener)
        {
            _channel = channel;
            _listener = listener;
        }

        /// <summary>Désinscrit le callback de façon idempotente.</summary>
        public void Dispose()
        {
            if (_channel != null && _listener != null)
            {
                _channel.Unregister(_listener);
            }
        }
    }
}
