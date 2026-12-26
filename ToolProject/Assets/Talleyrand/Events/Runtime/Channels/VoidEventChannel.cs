// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>
    /// Canal d'événement sans argument (signal pur).
    /// Dispatch FIFO en O(n) sans allocation GC, tolérant à la réentrance et aux exceptions des abonnés.
    /// </summary>
    [CreateAssetMenu(fileName = "VoidEventChannel", menuName = "Talleyrand/Events/Void Event Channel", order = 0)]
    public sealed class VoidEventChannel : EventChannelBase
    {
        [NonSerialized] private readonly List<Action> _listeners = new List<Action>(8);
        [NonSerialized] private int _activeCount;
        [NonSerialized] private int _dispatchDepth;
        [NonSerialized] private bool _hasPendingRemovals;

        /// <inheritdoc/>
        public override int ListenerCount => _activeCount;

        /// <summary>
        /// Abonne un callback au canal. Ignore les références nulles et les abonnements en doublon du même callback.
        /// Coût : O(n).
        /// </summary>
        public EventSubscription Register(Action listener)
        {
            if (listener == null)
            {
                return default;
            }

            if (_listeners.Contains(listener))
            {
                return new EventSubscription(this, listener);
            }

            _listeners.Add(listener);
            _activeCount++;
            return new EventSubscription(this, listener);
        }

        /// <summary>
        /// Désabonne un callback. Sûr même s'il est appelé pendant un <see cref="Raise"/> en cours.
        /// Coût : O(n).
        /// </summary>
        public bool Unregister(Action listener)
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
        /// Émet le signal en ordre FIFO auprès de tous les abonnés présents au début de l'émission.
        /// Coût : O(n), 0 allocation GC.
        /// </summary>
        public void Raise()
        {
#if DEBUG
            if (LogOnRaise)
            {
                Debug.Log($"[EventChannel] '{name}' raised ({_activeCount} listener(s)).", this);
            }

            if (EventBusTelemetry.IsListening)
            {
                EventBusTelemetry.NotifyVoidRaised(this, _activeCount);
            }
#endif
            int snapshotCount = _listeners.Count;
            _dispatchDepth++;
            try
            {
                for (int i = 0; i < snapshotCount; i++)
                {
                    Action listener = _listeners[i];
                    if (listener == null)
                    {
                        continue;
                    }

                    try
                    {
                        listener.Invoke();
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
        public override void RaiseDebug() => Raise();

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
                Action item = _listeners[readIndex];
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
