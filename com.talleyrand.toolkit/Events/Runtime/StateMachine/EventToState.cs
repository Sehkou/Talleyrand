// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace Talleyrand.Events.StateMachine
{
    /// <summary>
    /// Table de routage déclarative associant une liste de <see cref="VoidEventChannel"/> à des états cibles <typeparamref name="T"/>.
    /// Peut piloter directement une <see cref="FiniteStateMachine{T}"/> locale (sur un acteur) et/ou un <see cref="EventChannel{T}"/> global.
    /// </summary>
    /// <typeparam name="T">Enum identifiant les états.</typeparam>
    public abstract class EventToState<T> : MonoBehaviour where T : Enum
    {
        /// <summary>Règle associant un canal déclencheur à un état cible.</summary>
        [Serializable]
        public struct TransitionBinding
        {
            [Tooltip("Canal Void déclenchant cette transition.")]
            public VoidEventChannel Trigger;

            [Tooltip("État cible demandé lorsque Trigger est émis.")]
            public T TargetState;

            [Tooltip("Force Exit() puis Enter() même si la machine est déjà dans TargetState.")]
            public bool ForceRestart;
        }

        private sealed class BindingSubscription
#if DEBUG
            : IDebugChannelSubscriberOwner
#endif
        {
            private readonly EventToState<T> _owner;
            private readonly int _bindingIndex;
            public readonly Action Callback;
            public VoidEventChannel SubscribedChannel;

#if DEBUG
            public UnityEngine.Object DebugOwner => _owner;
#endif

            public BindingSubscription(EventToState<T> owner, int bindingIndex)
            {
                _owner = owner;
                _bindingIndex = bindingIndex;
                Callback = OnTriggered;
            }

            private void OnTriggered() => _owner.ExecuteBinding(_bindingIndex);
        }

        [Header("Targets")]
        [Tooltip("Machine à états locale à piloter directement (recommandé pour un Prefab / acteur).")]
        [SerializeField] private FiniteStateMachine<T> _targetStateMachine;

        [FormerlySerializedAs("_ChangeStatesEvent")]
        [FormerlySerializedAs("_changeStatesEvent")]
        [Tooltip("Canal de transition global à notifier (recommandé pour une ChannelStateMachine globale).")]
        [SerializeField] private EventChannel<T> _targetTransitionChannel;

        [Header("Event -> State Table")]
        [Tooltip("Liste des associations [VoidEventChannel -> État cible].")]
        [SerializeField] private List<TransitionBinding> _transitions = new List<TransitionBinding>();

        private readonly List<BindingSubscription> _subscriptions = new List<BindingSubscription>();
        private bool _isSubscribed;

        /// <summary>Configure la machine cible par code (utile pour l'injection runtime ou les tests).</summary>
        public void SetTargetStateMachine(FiniteStateMachine<T> stateMachine)
        {
            _targetStateMachine = stateMachine;
        }

        /// <summary>Configure le canal de transition cible par code.</summary>
        public void SetTargetTransitionChannel(EventChannel<T> channel)
        {
            _targetTransitionChannel = channel;
        }

        /// <summary>Ajoute une règle de transition par code et l'active immédiatement si le composant est actif.</summary>
        public void AddBinding(VoidEventChannel trigger, T targetState, bool forceRestart = false)
        {
            int index = _transitions.Count;
            _transitions.Add(new TransitionBinding
            {
                Trigger = trigger,
                TargetState = targetState,
                ForceRestart = forceRestart
            });

            if (_isSubscribed && trigger != null)
            {
                BindingSubscription sub = GetOrCreateSubscriptionSlot(index);
                sub.SubscribedChannel = trigger;
                trigger.Register(sub.Callback);
            }
        }

        protected virtual void OnEnable()
        {
            SubscribeAll();
        }

        protected virtual void OnDisable()
        {
            UnsubscribeAll();
        }

        private void SubscribeAll()
        {
            if (_isSubscribed)
            {
                return;
            }

            _isSubscribed = true;

            for (int i = 0; i < _transitions.Count; i++)
            {
                VoidEventChannel trigger = _transitions[i].Trigger;
                if (trigger == null)
                {
                    continue;
                }

                BindingSubscription sub = GetOrCreateSubscriptionSlot(i);
                sub.SubscribedChannel = trigger;
                trigger.Register(sub.Callback);
            }
        }

        private void UnsubscribeAll()
        {
            if (!_isSubscribed)
            {
                return;
            }

            _isSubscribed = false;

            for (int i = 0; i < _subscriptions.Count; i++)
            {
                BindingSubscription sub = _subscriptions[i];
                if (sub.SubscribedChannel != null)
                {
                    sub.SubscribedChannel.Unregister(sub.Callback);
                    sub.SubscribedChannel = null;
                }
            }
        }

        private BindingSubscription GetOrCreateSubscriptionSlot(int index)
        {
            while (_subscriptions.Count <= index)
            {
                _subscriptions.Add(new BindingSubscription(this, _subscriptions.Count));
            }

            return _subscriptions[index];
        }

        private void ExecuteBinding(int index)
        {
            if ((uint)index >= (uint)_transitions.Count)
            {
                return;
            }

            TransitionBinding binding = _transitions[index];

            if (_targetStateMachine != null)
            {
                _targetStateMachine.TryRequestBridgeTransition(binding.TargetState, binding.ForceRestart);
            }

            if (_targetTransitionChannel != null)
            {
                _targetTransitionChannel.Raise(binding.TargetState);
            }
        }

        protected virtual void OnValidate()
        {
            for (int i = 0; i < _transitions.Count; i++)
            {
                VoidEventChannel first = _transitions[i].Trigger;
                if (first == null)
                {
                    continue;
                }

                for (int j = i + 1; j < _transitions.Count; j++)
                {
                    if (_transitions[j].Trigger == first)
                    {
                        Debug.LogWarning(
                            $"[{GetType().Name}] Duplicate trigger '{first.name}' at indices {i} and {j} on '{name}'. A single event would trigger conflicting state transitions.",
                            this);
                        break;
                    }
                }
            }
        }
    }
}
