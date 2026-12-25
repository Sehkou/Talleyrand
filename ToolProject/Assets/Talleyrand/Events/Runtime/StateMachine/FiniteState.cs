// Author: Clement PERSYN

using System;
using UnityEngine;

namespace Talleyrand.Events.StateMachine
{
    /// <summary>
    /// État individuel d'une <see cref="FiniteStateMachine{T}"/>.
    /// Les callbacks de cycle de vie sont <c>virtual</c> : surcharger uniquement ceux nécessaires à l'état.
    /// La transition vers un autre état s'effectue via <see cref="RequestTransition"/>, câblé automatiquement lors du <c>RegisterState</c>.
    /// </summary>
    /// <typeparam name="T">Enum identifiant les états de la machine.</typeparam>
    public abstract class FiniteState<T> where T : Enum
    {
        private Action<T> _requestTransition;
        private object _ownerMachine;

        /// <summary>Indique si cet état a bien été enregistré auprès d'une <see cref="FiniteStateMachine{T}"/>.</summary>
        public bool IsBound => _requestTransition != null;

        internal void Bind(object ownerMachine, Action<T> transitionCallback)
        {
            if (_ownerMachine != null && !ReferenceEquals(_ownerMachine, ownerMachine))
            {
                throw new InvalidOperationException(
                    $"State instance '{GetType().Name}' is already bound to another state machine and cannot be shared across multiple instances.");
            }

            _ownerMachine = ownerMachine;
            _requestTransition = transitionCallback;
        }

        /// <summary>
        /// Demande à la <see cref="FiniteStateMachine{T}"/> propriétaire de basculer vers <paramref name="nextState"/>.
        /// Encapsulé (<c>protected</c>) afin que seul l'état lui-même puisse initier ses transitions internes.
        /// </summary>
        protected void RequestTransition(T nextState)
        {
            if (_requestTransition == null)
            {
                Debug.LogError(
                    $"[{GetType().Name}] Cannot transition to '{nextState}': this state has not been registered via FiniteStateMachine.RegisterState().");
                return;
            }

            _requestTransition.Invoke(nextState);
        }

        /// <summary>Appelé une fois à l'entrée dans cet état.</summary>
        public virtual void Enter() { }

        /// <summary>Appelé à chaque frame dans <c>Update()</c> tant que cet état est actif.</summary>
        public virtual void Execute() { }

        /// <summary>Appelé à chaque pas physique dans <c>FixedUpdate()</c> tant que cet état est actif.</summary>
        public virtual void FixedExecute() { }

        /// <summary>Appelé une fois à la sortie de cet état.</summary>
        public virtual void Exit() { }
    }
}
