// Author: Clement PERSYN

using UnityEngine;
using UnityEngine.Events;

namespace Talleyrand.CustomEvent.VoidEventTools
{

    public class EventPopUp : MonoBehaviour
    {
        [SerializeField] private CustomSOEvent _SpawnEvent;
        [SerializeField] private UnityEvent _SpawnAction;

        [SerializeField] private CustomSOEvent _DespawnEvent;
        [SerializeField] private UnityEvent _DespawnAction;

        private GameObject _GameObject;

        [SerializeField] private bool _StartActive;

        private void Awake()
        {
            _GameObject.SetActive(_StartActive);
            _SpawnEvent?.Register(SpawnPopUp);
            _DespawnEvent?.Register(DesactivatePopUp);
        }

        private void SpawnPopUp()
        {
            if (!_GameObject.activeSelf)
                gameObject.SetActive(true);
        }

        private void DesactivatePopUp()
        {
            if (_GameObject.activeSelf)
                gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            _SpawnEvent?.Unregister(SpawnPopUp);
            _DespawnEvent?.Unregister(DesactivatePopUp);
        }
    }
}