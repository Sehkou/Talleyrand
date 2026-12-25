// Author: Clement PERSYN

using System.Collections;
using Talleyrand.Utils;
using Talleyrand.Utils.Enum;
using UnityEngine;
using UnityEngine.Serialization;

namespace Talleyrand.Events.Components
{
    /// <summary>
    /// Émet automatiquement un <see cref="VoidEventChannel"/> lorsqu'un callback de cycle de vie ou physique survient sur ce <see cref="GameObject"/>.
    /// Pour les événements UI / souris (<c>IPointer*</c>, <c>OnMouse*</c>), utiliser <see cref="VoidUIEventEmitter"/>.
    /// </summary>
    public sealed class VoidEventEmitter : ComponentEventHandler
    {
        [Header("Emission")]
        [FormerlySerializedAs("_EmitCondition")]
        [Tooltip("Callback Unity déclenchant l'émission.")]
        [SerializeField] private UnityCompEventEnum _emitCondition;

        [FormerlySerializedAs("_EventToEmit")]
        [Tooltip("Canal d'événement à notifier.")]
        [SerializeField] private VoidEventChannel _eventToEmit;

        [FormerlySerializedAs("_IsOneShot")]
        [Tooltip("Si actif, l'événement n'est émis qu'une seule fois jusqu'à appel de ResetOneShot().")]
        [SerializeField] private bool _isOneShot;

        [FormerlySerializedAs("_Delay")]
        [Min(0f)]
        [Tooltip("Délai en secondes avant émission (0 = émission synchrone immédiate). Ignoré sur ObjectDisable / ObjectDestroy.")]
        [SerializeField] private float _delay;

        [Tooltip("Si actif, annule toute émission différée en attente lorsque le composant est désactivé.")]
        [SerializeField] private bool _cancelPendingOnDisable = true;

        private bool _isUsed;
        private float _cachedDelaySeconds = -1f;
        private WaitForSeconds _cachedWait;
        private Coroutine _pendingCoroutine;

        /// <summary>Réarme l'émetteur si <c>_isOneShot</c> est activé (utile pour l'Object Pooling).</summary>
        [Button("Reset One-Shot")]
        public void ResetOneShot() => _isUsed = false;

        /// <summary>Déclenche manuellement l'émission selon la configuration (one-shot et délai).</summary>
        [Button("Emit Now")]
        public void Emit() => EmitInternal(forceImmediate: false);

        protected override void OnDisable()
        {
            if (_cancelPendingOnDisable && _pendingCoroutine != null)
            {
                StopCoroutine(_pendingCoroutine);
                _pendingCoroutine = null;
            }

            base.OnDisable();
        }

        protected override void HandleGameEvent(UnityCompEventEnum gameEvent)
        {
            if (gameEvent != _emitCondition)
            {
                return;
            }

            bool cannotRunCoroutine = gameEvent == UnityCompEventEnum.ObjectDisable
                || gameEvent == UnityCompEventEnum.ObjectDestroy
                || !isActiveAndEnabled;

            EmitInternal(forceImmediate: cannotRunCoroutine);
        }

        private void EmitInternal(bool forceImmediate)
        {
            if (_eventToEmit == null)
            {
                return;
            }

            if (_isOneShot && _isUsed)
            {
                return;
            }

            _isUsed = true;

            if (_delay > 0f && !forceImmediate && isActiveAndEnabled)
            {
                _pendingCoroutine = StartCoroutine(WaitAndRaise());
            }
            else
            {
                _eventToEmit.Raise();
            }
        }

        private IEnumerator WaitAndRaise()
        {
            if (!Mathf.Approximately(_cachedDelaySeconds, _delay) || _cachedWait == null)
            {
                _cachedDelaySeconds = _delay;
                _cachedWait = new WaitForSeconds(_delay);
            }

            yield return _cachedWait;
            _pendingCoroutine = null;

            if (_eventToEmit != null)
            {
                _eventToEmit.Raise();
            }
        }

        private void OnValidate()
        {
            if (_delay < 0f)
            {
                _delay = 0f;
            }

            if (_delay > 0f && (_emitCondition == UnityCompEventEnum.ObjectDisable || _emitCondition == UnityCompEventEnum.ObjectDestroy))
            {
                Debug.LogWarning(
                    $"[{nameof(VoidEventEmitter)}] '{name}': Delay > 0 cannot run a Coroutine during '{_emitCondition}'. The event will be raised immediately instead.",
                    this);
            }

            if (IsPointerCondition(_emitCondition))
            {
                Debug.LogWarning(
                    $"[{nameof(VoidEventEmitter)}] '{name}': '{_emitCondition}' is a UI/Mouse pointer event. Use '{nameof(VoidUIEventEmitter)}' instead so standard gameplay objects do not intercept UI raycasts.",
                    this);
            }
        }

        private static bool IsPointerCondition(UnityCompEventEnum condition)
        {
            return condition >= UnityCompEventEnum.ObjectMouseEnter && condition <= UnityCompEventEnum.UIMouseUp;
        }
    }
}
