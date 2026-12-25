// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Talleyrand.Events.StateMachine
{
    /// <summary>
    /// Base non-générique commune permettant à l'Inspector Unity d'afficher les diagnostics runtime
    /// sur toutes les sous-classes de <see cref="FiniteStateMachine{T}"/>.
    /// </summary>
    public abstract class FiniteStateMachineBase : MonoBehaviour
    {
        /// <summary>Indique si la machine a démarré et possède un état actif.</summary>
        public abstract bool IsInitialized { get; }

        /// <summary>Nombre d'états enregistrés dans le dictionnaire de la machine.</summary>
        public abstract int RegisteredStateCount { get; }

        /// <summary>Nombre total de transitions effectuées depuis l'initialisation.</summary>
        public abstract int TransitionCount { get; }

        /// <summary>Type C# de l'enum d'état utilisé par cette machine.</summary>
        public abstract Type StateEnumType { get; }

        /// <summary>Nom lisible de l'état actif (pour l'affichage de debug).</summary>
        public abstract string CurrentStateDisplayName { get; }

        /// <summary>Nom lisible de l'état précédent (pour l'affichage de debug).</summary>
        public abstract string PreviousStateDisplayName { get; }

        /// <summary>Point d'entrée réservé à l'Inspector de debug en Play Mode.</summary>
        internal abstract bool DebugForceTransition(Enum nextState, bool forceRestart);
    }

    /// <summary>
    /// Machine à états finis locale et encapsulée, pilotée par un <see cref="Enum"/> et des <see cref="Action{T}"/> privées.
    /// Ne dépend d'aucun <see cref="ScriptableObject"/> : chaque instance de Prefab possède son propre cycle d'états isolé.
    /// Pour une machine globale exposée via <see cref="EventChannel{T}"/>, voir <see cref="ChannelStateMachine{T}"/>.
    /// </summary>
    /// <typeparam name="T">Enum identifiant les états.</typeparam>
    public abstract class FiniteStateMachine<T> : FiniteStateMachineBase where T : Enum
    {
        /// <summary>Plafond de transitions chaînées au sein d'un même appel (coupe-circuit contre les boucles infinies A ↔ B).</summary>
        public const int MaxChainedTransitions = 8;

        [Header("State Machine")]
        [Tooltip("État initial activé automatiquement dans Start().")]
        [SerializeField] protected T m_StartState;

        [Tooltip("Autorise un composant pont local (EventToState<T>) à demander des transitions sur cette machine.")]
        [SerializeField] private bool _allowEventBridge = true;

        [Tooltip("Journalise chaque transition dans la console (Editor et Development Build uniquement).")]
        [SerializeField] private bool _logTransitions;

        private readonly Dictionary<T, FiniteState<T>> _states = new Dictionary<T, FiniteState<T>>();
        private Action<T> _cachedStateTransitionCallback;

        private FiniteState<T> _currentState;
        private T _currentStateKey;
        private T _previousStateKey;
        private bool _hasCurrentState;
        private bool _hasPreviousState;
        private bool _statesInitialized;
        private int _transitionCount;

        private bool _isTransitioning;
        private bool _hasPendingTransition;
        private T _pendingStateKey;
        private bool _pendingForceRestart;

        /// <summary>
        /// Événement C# local émis après chaque transition complète : <c>(previousState, currentState)</c>.
        /// Lors de l'entrée dans l'état initial, <c>previousState</c> vaut également <c>currentState</c>.
        /// </summary>
        public event Action<T, T> StateChanged;

        /// <summary>Clé de l'état actuellement actif.</summary>
        public T CurrentState => _currentStateKey;

        /// <summary>Clé de l'état précédent (valide si <see cref="HasPreviousState"/> est vrai).</summary>
        public T PreviousState => _previousStateKey;

        /// <summary>Indique si un état précédent existe (au moins une transition après l'état initial).</summary>
        public bool HasPreviousState => _hasPreviousState;

        /// <inheritdoc/>
        public override bool IsInitialized => _hasCurrentState;

        /// <inheritdoc/>
        public override int RegisteredStateCount => _states.Count;

        /// <inheritdoc/>
        public override int TransitionCount => _transitionCount;

        /// <inheritdoc/>
        public override Type StateEnumType => typeof(T);

        /// <inheritdoc/>
        public override string CurrentStateDisplayName => _hasCurrentState ? _currentStateKey.ToString() : "<None>";

        /// <inheritdoc/>
        public override string PreviousStateDisplayName => _hasPreviousState ? _previousStateKey.ToString() : "<None>";

        protected virtual void Start()
        {
            InitializeIfNeeded();
        }

        /// <summary>
        /// Initialise le dictionnaire d'états (si ce n'est pas déjà fait) et entre dans <see cref="m_StartState"/>.
        /// Peut être appelé manuellement avant <c>Start()</c> (ex. tests unitaires ou spawn poolé).
        /// </summary>
        public void InitializeIfNeeded()
        {
            EnsureStatesRegistered();

            if (!_hasCurrentState)
            {
                ChangeState(m_StartState, forceRestart: true);
            }
        }

        protected virtual void Update()
        {
            _currentState?.Execute();
        }

        protected virtual void FixedUpdate()
        {
            _currentState?.FixedExecute();
        }

        /// <summary>
        /// Appelé une seule fois pour enregistrer tous les états de la machine via <see cref="RegisterState"/>.
        /// </summary>
        protected abstract void InitStates();

        /// <summary>
        /// Enregistre une instance de <see cref="FiniteState{T}"/> pour la clé <paramref name="stateKey"/>
        /// et lui injecte automatiquement l'<see cref="Action{T}"/> privée de transition.
        /// </summary>
        protected void RegisterState(T stateKey, FiniteState<T> state)
        {
            if (state == null)
            {
                Debug.LogError($"[{GetType().Name}] Cannot register a null state for '{stateKey}' on '{name}'.", this);
                return;
            }

            if (_states.ContainsKey(stateKey))
            {
                Debug.LogWarning($"[{GetType().Name}] Overwriting already registered state '{stateKey}' on '{name}'.", this);
            }

            _cachedStateTransitionCallback ??= OnStateRequestedTransition;
            state.Bind(this, _cachedStateTransitionCallback);
            _states[stateKey] = state;
        }

        /// <summary>
        /// Demande une transition vers <paramref name="nextStateKey"/>.
        /// Encapsulé (<c>protected</c>) : inaccessible depuis un script externe quelconque.
        /// Si appelé pendant un <c>Enter()</c> ou <c>Exit()</c> en cours, la transition est mise en file d'attente
        /// pour s'exécuter proprement juste après la transition courante.
        /// </summary>
        /// <param name="nextStateKey">État cible.</param>
        /// <param name="forceRestart">Si vrai, ré-exécute <c>Exit()</c> puis <c>Enter()</c> même si l'état est déjà actif.</param>
        /// <returns><c>true</c> si la transition a été exécutée ou mise en file ; <c>false</c> si ignorée ou invalide.</returns>
        protected bool ChangeState(T nextStateKey, bool forceRestart = false)
        {
            EnsureStatesRegistered();

            if (_isTransitioning)
            {
                _hasPendingTransition = true;
                _pendingStateKey = nextStateKey;
                _pendingForceRestart = forceRestart;
                return true;
            }

            _isTransitioning = true;
            try
            {
                bool anyExecuted = ExecuteSingleTransition(nextStateKey, forceRestart);
                int chainedSteps = 0;

                while (_hasPendingTransition)
                {
                    T queuedKey = _pendingStateKey;
                    bool queuedForce = _pendingForceRestart;
                    _hasPendingTransition = false;

                    chainedSteps++;
                    if (chainedSteps > MaxChainedTransitions)
                    {
                        Debug.LogError(
                            $"[{GetType().Name}] Infinite transition loop aborted on '{name}' after {MaxChainedTransitions} chained transitions (last target: '{queuedKey}').",
                            this);
                        return anyExecuted;
                    }

                    if (ExecuteSingleTransition(queuedKey, queuedForce))
                    {
                        anyExecuted = true;
                    }
                }

                return anyExecuted;
            }
            finally
            {
                _isTransitioning = false;
                _hasPendingTransition = false;
            }
        }

        /// <summary>
        /// Hook appelé après chaque changement d'état effectif (utilisé notamment par <see cref="ChannelStateMachine{T}"/>).
        /// </summary>
        protected virtual void OnTransitionCompleted(T previousState, bool hadPreviousState, T newState) { }

        internal bool TryRequestBridgeTransition(T nextStateKey, bool forceRestart)
        {
            if (!_allowEventBridge)
            {
                Debug.LogWarning(
                    $"[{GetType().Name}] Bridge transition to '{nextStateKey}' was ignored because '_allowEventBridge' is disabled on '{name}'.",
                    this);
                return false;
            }

            return ChangeState(nextStateKey, forceRestart);
        }

        internal override bool DebugForceTransition(Enum nextState, bool forceRestart)
        {
            if (nextState is T typedState)
            {
                return ChangeState(typedState, forceRestart);
            }

            return false;
        }

        private void OnStateRequestedTransition(T nextStateKey)
        {
            ChangeState(nextStateKey, forceRestart: false);
        }

        private void EnsureStatesRegistered()
        {
            if (_statesInitialized)
            {
                return;
            }

            _statesInitialized = true;
            InitStates();
        }

        private bool ExecuteSingleTransition(T targetKey, bool forceRestart)
        {
            if (!forceRestart && _hasCurrentState && EqualityComparer<T>.Default.Equals(_currentStateKey, targetKey))
            {
                return false;
            }

            if (!_states.TryGetValue(targetKey, out FiniteState<T> nextState) || nextState == null)
            {
                Debug.LogError($"[{GetType().Name}] State '{targetKey}' is not registered on '{name}'.", this);
                return false;
            }

            bool hadPrevious = _hasCurrentState;
            T outgoingKey = _currentStateKey;

            if (hadPrevious)
            {
                _currentState.Exit();
                _previousStateKey = outgoingKey;
                _hasPreviousState = true;
            }

            _currentState = nextState;
            _currentStateKey = targetKey;
            _hasCurrentState = true;
            _transitionCount++;

#if DEBUG
            if (_logTransitions)
            {
                string fromLabel = hadPrevious ? outgoingKey.ToString() : "<Init>";
                Debug.Log($"[{GetType().Name}] '{name}': {fromLabel} -> {targetKey}", this);
            }
#endif

            _currentState.Enter();

            T reportedPrevious = hadPrevious ? outgoingKey : targetKey;
            OnTransitionCompleted(outgoingKey, hadPrevious, targetKey);
            StateChanged?.Invoke(reportedPrevious, targetKey);
            return true;
        }
    }
}
