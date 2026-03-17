// Author: Clement PERSYN

using System;
using UnityEngine;

namespace Talleyrand.CustomEvent
{
    public class CustomSOEvent : ScriptableObject
    {
        protected event Action m_ActionEvent;
#if UNITY_EDITOR
        public bool isInDebug;
        public int registerCount;

        private void OnEnable()
        {
            registerCount = 0;
        }
#endif


        public void Raise()
        {
            m_ActionEvent?.Invoke();
#if UNITY_EDITOR
            if (isInDebug) Debug.Log(name + " raised");
#endif 
        }

        public void Register(Action pListener)
        {
            m_ActionEvent += pListener;
#if UNITY_EDITOR
            registerCount++;
#endif
        }

        public void Unregister(Action pListener)
        {
            m_ActionEvent -= pListener;
#if UNITY_EDITOR
            registerCount--;
#endif
        }
    }
}
