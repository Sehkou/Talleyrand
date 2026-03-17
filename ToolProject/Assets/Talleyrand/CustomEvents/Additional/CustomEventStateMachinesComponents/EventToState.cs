// Author: Clement PERSYN

using System;
using UnityEngine;

namespace Talleyrand.CustomEvent.Additional.CustomEventStateMachinesComponents
{
    public abstract class EventToState<T> : MonoBehaviour where T : Enum
    {
        [Header("StateMachine")]
        [SerializeField] private T _State;
        [SerializeField] private StructEvent<T> _ChangeStatesEvent;
        [SerializeField] private CustomSOEvent _EventTrigger;

        protected virtual void OnEnable()
        {
            _EventTrigger?.Register(RaiseState);
        }

        protected virtual void OnDisable()
        {
            _EventTrigger?.Unregister(RaiseState);
        }

        private void RaiseState()
        {
            _ChangeStatesEvent?.Raise(_State);
        }
    }
}
