// Author: Clement PERSYN

using System.Collections;
using Talleyrand.Utils;
using Talleyrand.Utils.Enum;
using UnityEngine;

namespace Talleyrand.Events.Components
{
    /// <summary>
    /// Émet un <see cref="VoidEventChannel"/> lors d'interactions pointeur / souris (<c>IPointer*</c> UI ou <c>OnMouse*</c> Collider).
    /// </summary>
    public sealed class VoidUIEventEmitter : UIComponentEventHandler
    {
        [Header("UI / Pointer Emission")]
        [SerializeField] private UnityCompEventEnum _emitCondition = UnityCompEventEnum.UIMouseDown;
        [SerializeField] private VoidEventChannel _eventToEmit;
        [SerializeField] private bool _isOneShot;

        [Min(0f)]
        [SerializeField] private float _delay;
        [SerializeField] private bool _cancelPendingOnDisable = true;

        private bool _isUsed;
        private float _cachedDelaySeconds = -1f;
        private WaitForSeconds _cachedWait;
        private Coroutine _pendingCoroutine;

        [Button("Reset One-Shot")]
        public void ResetOneShot() => _isUsed = false;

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
            if (_eventToEmit == null || (_isOneShot && _isUsed))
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
        }
    }
}
