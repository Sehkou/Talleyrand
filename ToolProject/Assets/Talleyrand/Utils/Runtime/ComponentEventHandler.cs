// Author: Clement PERSYN

using Talleyrand.Utils.Enum;
using UnityEngine;

namespace Talleyrand.Utils
{
    /// <summary>
    /// Base abstraite convertissant les callbacks de cycle de vie et de physique (3D/2D) du <see cref="GameObject"/>
    /// en <see cref="UnityCompEventEnum"/>, avec filtrage homogène par Tag (collider ou rigidbody parent).
    /// N'implémente volontairement pas <c>IPointer*Handler</c> ni <c>OnMouse*</c> pour ne pas intercepter les clics UI
    /// ni forcer de raycasts caméra sur les objets gameplay standards (voir <see cref="UIComponentEventHandler"/>).
    /// </summary>
    public abstract class ComponentEventHandler : MonoBehaviour
    {
        [TagSelector]
        [Tooltip("Filtre les collisions/triggers sur ce Tag (vide = accepte tous les Tags). Vérifie le Collider et son Rigidbody attaché.")]
        [SerializeField] protected string m_CollisionTag = "";

        protected virtual void Start()
        {
            HandleGameEvent(UnityCompEventEnum.ObjectStart);
        }

        protected virtual void OnDestroy()
        {
            HandleGameEvent(UnityCompEventEnum.ObjectDestroy);
        }

        protected virtual void OnEnable()
        {
            HandleGameEvent(UnityCompEventEnum.ObjectEnable);
        }

        protected virtual void OnDisable()
        {
            HandleGameEvent(UnityCompEventEnum.ObjectDisable);
        }

#if UNITY_PHYSICS_EXIST
        private void OnTriggerEnter(Collider other)
        {
            if (MatchesTag3D(other))
            {
                HandleGameEvent(UnityCompEventEnum.TriggerEnter);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (MatchesTag3D(other))
            {
                HandleGameEvent(UnityCompEventEnum.TriggerExit);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision != null && MatchesTag3D(collision.collider))
            {
                HandleGameEvent(UnityCompEventEnum.CollisionEnter);
            }
        }

        private void OnCollisionExit(Collision collision)
        {
            if (collision != null && MatchesTag3D(collision.collider))
            {
                HandleGameEvent(UnityCompEventEnum.CollisionExit);
            }
        }

        private bool MatchesTag3D(Collider other)
        {
            if (other == null)
            {
                return false;
            }

            return string.IsNullOrEmpty(m_CollisionTag)
                || other.CompareTag(m_CollisionTag)
                || (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(m_CollisionTag));
        }
#endif

#if UNITY_PHYSICS2D_EXIST
        private void OnTriggerEnter2D(Collider2D other)
        {
            if (MatchesTag2D(other))
            {
                HandleGameEvent(UnityCompEventEnum.TriggerEnter2D);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (MatchesTag2D(other))
            {
                HandleGameEvent(UnityCompEventEnum.TriggerExit2D);
            }
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            if (collision != null && MatchesTag2D(collision.collider))
            {
                HandleGameEvent(UnityCompEventEnum.CollisionEnter2D);
            }
        }

        private void OnCollisionExit2D(Collision2D collision)
        {
            if (collision != null && MatchesTag2D(collision.collider))
            {
                HandleGameEvent(UnityCompEventEnum.CollisionExit2D);
            }
        }

        private bool MatchesTag2D(Collider2D other)
        {
            if (other == null)
            {
                return false;
            }

            return string.IsNullOrEmpty(m_CollisionTag)
                || other.CompareTag(m_CollisionTag)
                || (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag(m_CollisionTag));
        }
#endif

        protected abstract void HandleGameEvent(UnityCompEventEnum gameEvent);
    }
}
