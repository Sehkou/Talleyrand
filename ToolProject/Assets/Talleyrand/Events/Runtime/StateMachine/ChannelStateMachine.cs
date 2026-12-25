// Author: Clement PERSYN

using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace Talleyrand.Events.StateMachine
{
    /// <summary>
    /// Variante de <see cref="FiniteStateMachine{T}"/> connectée à des <see cref="EventChannel{T}"/> publics.
    /// Recommandée pour les états globaux uniques (ex. <c>GameFlow</c>, <c>MatchPhase</c>, <c>UI Navigation</c>).
    /// Pour des entités instanciées en plusieurs exemplaires (ennemis, PNJ, armes), préférer <see cref="FiniteStateMachine{T}"/>.
    /// </summary>
    /// <typeparam name="T">Enum identifiant les états.</typeparam>
    public abstract class ChannelStateMachine<T> : FiniteStateMachine<T> where T : Enum
    {
        [Header("Event Channels")]
        [FormerlySerializedAs("m_ChangeStatesEvent")]
        [Tooltip("Canal écouté pour déclencher un changement d'état depuis l'extérieur (optionnel).")]
        [SerializeField] protected EventChannel<T> m_ChangeStatesChannel;

        [Tooltip("Canal émis avec le nouvel état après chaque entrée dans un état (optionnel).")]
        [SerializeField] protected EventChannel<T> m_StateEnteredChannel;

        [FormerlySerializedAs("m_EndStatesEvent")]
        [Tooltip("Canal émis avec l'ancien état lorsqu'il vient d'être quitté (optionnel).")]
        [SerializeField] protected EventChannel<T> m_StateExitedChannel;

        private Action<T> _cachedChannelTransitionHandler;

        protected virtual void OnEnable()
        {
            if (m_ChangeStatesChannel != null)
            {
                _cachedChannelTransitionHandler ??= OnExternalTransitionRequested;
                m_ChangeStatesChannel.Register(_cachedChannelTransitionHandler);
            }
        }

        protected virtual void OnDisable()
        {
            if (m_ChangeStatesChannel != null && _cachedChannelTransitionHandler != null)
            {
                m_ChangeStatesChannel.Unregister(_cachedChannelTransitionHandler);
            }
        }

        protected override void OnTransitionCompleted(T previousState, bool hadPreviousState, T newState)
        {
            if (hadPreviousState && m_StateExitedChannel != null)
            {
                m_StateExitedChannel.Raise(previousState);
            }

            if (m_StateEnteredChannel != null)
            {
                m_StateEnteredChannel.Raise(newState);
            }
        }

        private void OnExternalTransitionRequested(T requestedState)
        {
            ChangeState(requestedState, forceRestart: false);
        }
    }
}
