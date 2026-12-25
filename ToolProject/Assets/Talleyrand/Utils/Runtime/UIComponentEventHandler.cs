// Author: Clement PERSYN

using Talleyrand.Utils.Enum;
using UnityEngine;

#if UNITY_UI_EXIST
using UnityEngine.EventSystems;
#endif

namespace Talleyrand.Utils
{
    /// <summary>
    /// Variante dédiée aux interactions pointeur / souris (UI <c>EventSystem</c> et colliders <c>OnMouse*</c>).
    /// Séparée de <see cref="ComponentEventHandler"/> afin que seuls les composants qui en héritent explicitement
    /// interceptent les raycasts UI.
    /// </summary>
    public abstract class UIComponentEventHandler : MonoBehaviour
#if UNITY_UI_EXIST
        , IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
#endif
    {
        protected virtual void Start() => HandleGameEvent(UnityCompEventEnum.ObjectStart);
        protected virtual void OnEnable() => HandleGameEvent(UnityCompEventEnum.ObjectEnable);
        protected virtual void OnDisable() => HandleGameEvent(UnityCompEventEnum.ObjectDisable);
        protected virtual void OnDestroy() => HandleGameEvent(UnityCompEventEnum.ObjectDestroy);

#if UNITY_UI_EXIST
        private void OnMouseEnter() => HandleGameEvent(UnityCompEventEnum.ObjectMouseEnter);
        private void OnMouseExit() => HandleGameEvent(UnityCompEventEnum.ObjectMouseExit);
        private void OnMouseDown() => HandleGameEvent(UnityCompEventEnum.ObjectMouseDown);
        private void OnMouseUp() => HandleGameEvent(UnityCompEventEnum.ObjectMouseUp);

        public void OnPointerEnter(PointerEventData eventData) => HandleGameEvent(UnityCompEventEnum.UIMouseEnter);
        public void OnPointerExit(PointerEventData eventData) => HandleGameEvent(UnityCompEventEnum.UIMouseExit);
        public void OnPointerDown(PointerEventData eventData) => HandleGameEvent(UnityCompEventEnum.UIMouseDown);
        public void OnPointerUp(PointerEventData eventData) => HandleGameEvent(UnityCompEventEnum.UIMouseUp);
#endif

        protected abstract void HandleGameEvent(UnityCompEventEnum gameEvent);
    }
}
