// Author: Clement PERSYN

using System;
using UnityEngine;

namespace Talleyrand.CustomEvent
{
    public class CustomSOEvent : ScriptableObject
    {
        protected event Action m_ActionEvent;
#if UNITY_EDITOR
        public bool m_IsInDebug;
        public int m_RegisterCount;

        private void OnEnable()
        {
            m_RegisterCount = 0;
        }
#endif


        public void Raise()
        {
            m_ActionEvent?.Invoke();
#if UNITY_EDITOR
            if (m_IsInDebug) Debug.Log(name + " raised");
#endif 
        }

        public void Register(Action pListener)
        {
            m_ActionEvent += pListener;
#if UNITY_EDITOR
            m_RegisterCount++;
#endif
        }

        public void Unregister(Action pListener)
        {
            m_ActionEvent -= pListener;
#if UNITY_EDITOR
            m_RegisterCount--;
#endif
        }
    }
}
