// Author: Clement PERSYN

using System;
using Talleyrand.Utils;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

namespace Talleyrand.Events.Components
{
    /// <summary>
    /// Active ou désactive un <see cref="GameObject"/> cible en réponse à deux <see cref="VoidEventChannel"/>.
    /// L'abonnement est maintenu entre <c>Awake</c> et <c>OnDestroy</c> pour pouvoir réactiver le GameObject même s'il se désactive lui-même.
    /// </summary>
    public sealed class VoidEventPopUp : MonoBehaviour
    {
        [Header("Target")]
        [Tooltip("Objet à activer/désactiver. Si laissé vide, cible ce GameObject.")]
        [SerializeField] private GameObject _targetObject;

        [FormerlySerializedAs("_StartActive")]
        [Tooltip("État initial appliqué dans Awake.")]
        [SerializeField] private bool _startActive;

        [Header("Show")]
        [FormerlySerializedAs("_SpawnEvent")]
        [SerializeField] private VoidEventChannel _spawnEvent;

        [FormerlySerializedAs("_SpawnAction")]
        [SerializeField] private UnityEvent _onSpawned;

        [Header("Hide")]
        [FormerlySerializedAs("_DespawnEvent")]
        [SerializeField] private VoidEventChannel _despawnEvent;

        [FormerlySerializedAs("_DespawnAction")]
        [SerializeField] private UnityEvent _onDespawned;

        private Action _showCallback;
        private Action _hideCallback;

        private void Awake()
        {
            if (_targetObject == null)
            {
                _targetObject = gameObject;
            }

            _showCallback = Show;
            _hideCallback = Hide;

            if (_spawnEvent != null)
            {
                _spawnEvent.Register(_showCallback);
            }

            if (_despawnEvent != null)
            {
                _despawnEvent.Register(_hideCallback);
            }

            _targetObject.SetActive(_startActive);
        }

        private void OnDestroy()
        {
            if (_spawnEvent != null && _showCallback != null)
            {
                _spawnEvent.Unregister(_showCallback);
            }

            if (_despawnEvent != null && _hideCallback != null)
            {
                _despawnEvent.Unregister(_hideCallback);
            }
        }

        /// <summary>Active la cible si elle est inactive et déclenche <c>_onSpawned</c>.</summary>
        [Button("Show PopUp")]
        public void Show()
        {
            if (_targetObject != null && !_targetObject.activeSelf)
            {
                _targetObject.SetActive(true);
                _onSpawned?.Invoke();
            }
        }

        /// <summary>Désactive la cible si elle est active et déclenche <c>_onDespawned</c>.</summary>
        [Button("Hide PopUp")]
        public void Hide()
        {
            if (_targetObject != null && _targetObject.activeSelf)
            {
                _targetObject.SetActive(false);
                _onDespawned?.Invoke();
            }
        }
    }
}
