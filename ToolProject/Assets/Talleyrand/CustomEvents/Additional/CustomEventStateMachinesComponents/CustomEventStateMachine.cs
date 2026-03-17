// Author: Clement PERSYN

using System;
using System.Collections.Generic;
using UnityEngine;

namespace Talleyrand.CustomEvent.Additional.CustomEventStateMachinesComponents
{
    public abstract class CustomEventStateMachine<T> : MonoBehaviour where T : Enum
    {
        [Header("StateMachine")]
        [SerializeField] protected T m_StartState;
        [SerializeField] protected StructEvent<T> m_ChangeStatesEvent;
        [SerializeField] protected StructEvent<T> m_EndStatesEvent;

        protected FiniteState<T> m_CurentState = null;
        protected Dictionary<T, FiniteState<T>> m_StateDictionary = new();

        private const string ERROR_MESSAGE = "No reference for the state in the dictionary";

        protected virtual void OnEnable()
        {
            m_ChangeStatesEvent?.Register(ChangeState);
        }

        protected virtual void OnDisable()
        {
            m_ChangeStatesEvent?.Unregister(ChangeState);
        }

        protected virtual void Start()
        {
            InitStates();
            ChangeState(m_StartState);
        }

        protected abstract void InitStates();

        protected virtual void ChangeState(T pState)
        {
            if (!m_StateDictionary.ContainsKey(pState)) Debug.LogError(ERROR_MESSAGE);

            m_CurentState?.Exit();
            m_CurentState = m_StateDictionary[pState];
            m_CurentState?.Enter();
        }

        private void Update()
        {
            m_CurentState?.Execute();
        }
    }
}