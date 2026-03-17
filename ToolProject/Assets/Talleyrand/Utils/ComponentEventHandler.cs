using Talleyrand.Utils.Enum;
using UnityEngine;

#if UNITY_UI_EXIST
using UnityEngine.EventSystems;
#endif

namespace Talleyrand.Utils
{
    public abstract class ComponentEventHandler : MonoBehaviour
#if UNITY_UI_EXIST
    , IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
#endif
    {
        [TagSelector] [SerializeField] protected string m_CollisionTag = "";

        protected virtual void Start()
        {
            HandleGameEvent(UnityCompEventEnum.ObjectStart);
        }

        protected virtual void OnDestroy()
        {
            HandleGameEvent(UnityCompEventEnum.ObjectDestroy);
        }

        private void OnEnable()
        {
            HandleGameEvent(UnityCompEventEnum.ObjectEnable);
        }

        private void OnDisable()
        {
            HandleGameEvent(UnityCompEventEnum.ObjectDisable);
        }

#if UNITY_PHYSICS_EXIST
        private void OnTriggerEnter(Collider pCollider)
        {
            if (string.IsNullOrEmpty(m_CollisionTag) || pCollider.CompareTag(m_CollisionTag) || (pCollider.attachedRigidbody && pCollider.attachedRigidbody.CompareTag(m_CollisionTag)))
            {
                HandleGameEvent(EmitterGameEvent.TriggerEnter);
            }
        }

        private void OnTriggerExit(Collider pCollider)
        {
            if (string.IsNullOrEmpty(m_CollisionTag) || pCollider.CompareTag(m_CollisionTag) || (pCollider.attachedRigidbody && pCollider.attachedRigidbody.CompareTag(m_CollisionTag)))
            {
                HandleGameEvent(EmitterGameEvent.TriggerExit);
            }
        }
#endif

#if UNITY_PHYSICS2D_EXIST
        private void OnTriggerEnter2D(Collider2D pCollider)
        {
            if (string.IsNullOrEmpty(m_CollisionTag) || pCollider.CompareTag(m_CollisionTag))
            {
                HandleGameEvent(EmitterGameEvent.TriggerEnter2D);
            }
        }

        private void OnTriggerExit2D(Collider2D pCollider)
        {
            if (string.IsNullOrEmpty(m_CollisionTag) || pCollider.CompareTag(m_CollisionTag))
            {
                HandleGameEvent(EmitterGameEvent.TriggerExit2D);
            }
        }
#endif

        private void OnCollisionEnter()
        {
            HandleGameEvent(UnityCompEventEnum.CollisionEnter);
        }

        private void OnCollisionExit()
        {
            HandleGameEvent(UnityCompEventEnum.CollisionExit);
        }

        private void OnCollisionEnter2D()
        {
            HandleGameEvent(UnityCompEventEnum.CollisionEnter2D);
        }

        private void OnCollisionExit2D()
        {
            HandleGameEvent(UnityCompEventEnum.CollisionExit2D);
        }

#if UNITY_UI_EXIST
        private void OnMouseEnter()
        {
            HandleGameEvent(EmitterGameEvent.ObjectMouseEnter);
        }

        private void OnMouseExit()
        {
            HandleGameEvent(EmitterGameEvent.ObjectMouseExit);
        }

        private void OnMouseDown()
        {
            HandleGameEvent(EmitterGameEvent.ObjectMouseDown);
        }

        private void OnMouseUp()
        {
            HandleGameEvent(EmitterGameEvent.ObjectMouseUp);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            HandleGameEvent(EmitterGameEvent.UIMouseEnter);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            HandleGameEvent(EmitterGameEvent.UIMouseExit);
        }
        public void OnPointerDown(PointerEventData eventData)
        {
            HandleGameEvent(EmitterGameEvent.UIMouseDown);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            HandleGameEvent(EmitterGameEvent.UIMouseUp);
        }
#endif
        protected abstract void HandleGameEvent(UnityCompEventEnum gameEvent);
    }
}
