// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>
    /// Canal d'événement typé générique basé sur <see cref="ScriptableObject"/>.
    /// Déclarer une sous-classe concrète non-générique avec <see cref="CreateAssetMenuAttribute"/>
    /// pour pouvoir instancier des assets dans Unity (privilégier les readonly structs pour les payloads composites).
    /// </summary>
    /// <typeparam name="T">Type de la donnée émise.</typeparam>
    public abstract class EventChannel<T> : EventChannelBase
    {
        [Header("Debug Emit")]
        [Tooltip("Payload utilisé lors d'un clic sur le bouton d'émission dans l'Inspector.")]
        [SerializeField] private T _debugPayload;

        [NonSerialized] private readonly List<Action<T>> _listeners = new List<Action<T>>(8);
        [NonSerialized] private int _activeCount;
        [NonSerialized] private int _dispatchDepth;
        [NonSerialized] private bool _hasPendingRemovals;

        /// <inheritdoc/>
        public override int ListenerCount => _activeCount;

        /// <summary>
        /// Abonne un callback au canal. Ignore les références nulles et les abonnements en doublon du même callback.
        /// Coût : O(n) où n est le nombre d'abonnés sur ce canal.
        /// </summary>
        public EventSubscription<T> Register(Action<T> listener)
        {
            if (listener == null)
            {
                return default;
            }

            if (_listeners.Contains(listener))
            {
                return new EventSubscription<T>(this, listener);
            }

            _listeners.Add(listener);
            _activeCount++;
            return new EventSubscription<T>(this, listener);
        }

        /// <summary>
        /// Désabonne un callback. Sûr même s'il est appelé pendant un <see cref="Raise"/> en cours.
        /// Coût : O(n).
        /// </summary>
        public bool Unregister(Action<T> listener)
        {
            if (listener == null)
            {
                return false;
            }

            int index = _listeners.IndexOf(listener);
            if (index < 0)
            {
                return false;
            }

            _activeCount--;

            if (_dispatchDepth > 0)
            {
                _listeners[index] = null;
                _hasPendingRemovals = true;
            }
            else
            {
                _listeners.RemoveAt(index);
            }

            return true;
        }

        /// <summary>
        /// Notifie en ordre FIFO tous les abonnés présents au début de l'émission.
        /// Coût : O(n), 0 allocation GC sur le chemin nominal (hors formatage de log si <see cref="EventChannelBase.LogOnRaise"/> est actif).
        /// </summary>
        public void Raise(T payload)
        {
#if DEBUG
            if (LogOnRaise)
            {
                Debug.Log($"[EventChannel] '{name}' raised with payload '{payload}' ({_activeCount} listener(s)).", this);
            }

            if (EventBusTelemetry.IsListening)
            {
                EventBusTelemetry.NotifyTypedRaised(this, payload, _activeCount);
            }
#endif
            int snapshotCount = _listeners.Count;
            _dispatchDepth++;
            try
            {
                for (int i = 0; i < snapshotCount; i++)
                {
                    Action<T> listener = _listeners[i];
                    if (listener == null)
                    {
                        continue;
                    }

                    try
                    {
                        listener.Invoke(payload);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogException(ex, this);
                    }
                }
            }
            finally
            {
                _dispatchDepth--;
                if (_dispatchDepth == 0 && _hasPendingRemovals)
                {
                    CompactListeners();
                }
            }
        }

        /// <inheritdoc/>
        public override void RaiseDebug() => Raise(_debugPayload);

#if DEBUG
        internal override void CollectDebugSubscribers(List<Delegate> results)
        {
            if (results == null)
            {
                return;
            }

            for (int i = 0; i < _listeners.Count; i++)
            {
                if (_listeners[i] != null)
                {
                    results.Add(_listeners[i]);
                }
            }
        }
#endif

        /// <inheritdoc/>
        public override void ClearListeners()
        {
            if (_dispatchDepth > 0)
            {
                for (int i = 0; i < _listeners.Count; i++)
                {
                    _listeners[i] = null;
                }

                _activeCount = 0;
                _hasPendingRemovals = true;
                return;
            }

            _listeners.Clear();
            _activeCount = 0;
            _hasPendingRemovals = false;
        }

        private void CompactListeners()
        {
            int writeIndex = 0;
            for (int readIndex = 0; readIndex < _listeners.Count; readIndex++)
            {
                Action<T> item = _listeners[readIndex];
                if (item != null)
                {
                    _listeners[writeIndex++] = item;
                }
            }

            if (writeIndex < _listeners.Count)
            {
                _listeners.RemoveRange(writeIndex, _listeners.Count - writeIndex);
            }

            _hasPendingRemovals = false;
        }
    }
}
