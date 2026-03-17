// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.CustomEvent.VoidEventTools
{
    public abstract class CustomEventToAction : MonoBehaviour
    {
        [SerializeField] private VoidEvent _Event;

        private void OnEnable()
        {
            _Event?.Register(EventAction);
        }

        protected abstract void EventAction();

        private void OnDisable()
        {
            _Event?.Unregister(EventAction);
        }
    }
}