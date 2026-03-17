// Author: Clement PERSYN

using System;

namespace Talleyrand.CustomEvent.Additional.CustomEventStateMachinesComponents
{
    public abstract class FiniteState<T> where T : Enum
    {
        protected T m_State;
        protected StructEvent<T> m_StateChangeEvent;
        protected StructEvent<T> m_EndStateEvent;

        public FiniteState(T pState, StructEvent<T> pStateChangeEvent, StructEvent<T> pEndStateEvent)
        {
            m_State = pState;
            m_StateChangeEvent = pStateChangeEvent;
            m_EndStateEvent = pEndStateEvent;
        }

        protected void RaiseStateChange(T pState)
        {
            m_StateChangeEvent?.Raise(pState);
        }

        public abstract void Enter();
        public abstract void Execute();
        public virtual void Exit() 
        {
            m_EndStateEvent?.Raise(m_State);
        }
    }
}