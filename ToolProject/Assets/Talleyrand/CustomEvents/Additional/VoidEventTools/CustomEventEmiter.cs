// Author: Clement PERSYN

using UnityEngine;
using System.Collections;

using Talleyrand.Utils;
using Talleyrand.Utils.Enum;

namespace Talleyrand.CustomEvent.VoidEventTools
{
    public class CustomEventEmiter : ComponentEventHandler
    {
        [SerializeField] private UnityCompEventEnum _EmitCondition;
        [SerializeField] private VoidEvent _EventToEmit;

        [SerializeField] private bool _IsOneShot;
        [SerializeField] private float _Delay = 0f;

        private bool _IsUsed;

        protected override void HandleGameEvent(UnityCompEventEnum pGameEvent)
        {
            if (pGameEvent == _EmitCondition) Raise();
        }

        private void Raise()
        {
            if (_IsOneShot && _IsUsed) return;

            _IsUsed = true;

            if (_Delay > 0) StartCoroutine(WaitAndRaise());
            else _EventToEmit.Raise();
        }

        private IEnumerator WaitAndRaise()
        {
            yield return new WaitForSeconds(_Delay);
            _EventToEmit.Raise();
        }
    }
}