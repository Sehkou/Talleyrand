// Author: Clement PERSYN

using System;
using UnityEngine;

namespace Talleyrand.CustomEvent.Additional
{
    public class CustomEventDebug : MonoBehaviour
    {
        [SerializeField] private CustomSOEvent _TestEvent;

        [SerializeField] private const string RECIEVE_MESAGE = " recieve";

        private void OnEnable()
        {
            _TestEvent?.Register(DebugPrint);
        }

        private void OnDisable()
        {
            _TestEvent?.Unregister(DebugPrint);
        }

        public void Emit()
        {
            _TestEvent?.Raise();
        }

        private void DebugPrint()
        {
            Debug.Log(_TestEvent.name + RECIEVE_MESAGE);
        }
    }
}