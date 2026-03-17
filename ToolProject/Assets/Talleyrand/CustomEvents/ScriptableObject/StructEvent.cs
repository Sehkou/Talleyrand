// Author: Clement PERSYN

using System;

namespace Talleyrand.CustomEvent
{
    public class StructEvent<T> : CustomSOEvent
    {
        private event Action<T> _StructEvent;

        public void Raise(T pValue)
        {
            _StructEvent?.Invoke(pValue);
        }

        public void Register(Action<T> pListener)
        {
            _StructEvent += pListener;
        }

        public void Unregister(Action<T> pListener)
        {
            _StructEvent -= pListener;
        }
    }
}


