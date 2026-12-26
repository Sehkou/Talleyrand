// Author: Clement PERSYN

using UnityEngine;
using UnityEngine.Serialization;

namespace Talleyrand.Events
{
    /// <summary>
    /// Base abstraite de tous les canaux d'événements basés sur <see cref="ScriptableObject"/>.
    /// Sépare strictement les métadonnées communes de la logique de dispatch (void vs typé).
    /// </summary>
    public abstract class EventChannelBase : ScriptableObject
    {
        [Header("Documentation & Debug")]
        [TextArea(2, 4)]
        [Tooltip("Description éditoriale du rôle et du contrat de ce canal.")]
        [SerializeField] private string _description;

        [FormerlySerializedAs("isInDebug")]
        [Tooltip("Journalise chaque émission dans la console (Editor et Development Build uniquement).")]
        [SerializeField] private bool _logOnRaise;

        /// <summary>Description éditoriale du canal.</summary>
        public string Description => _description;

        /// <summary>Indique si les émissions sont tracées dans la console en Editor / Development Build.</summary>
        public bool LogOnRaise => _logOnRaise;

        /// <summary>Nombre actuel d'abonnés actifs sur ce canal (O(1)).</summary>
        public abstract int ListenerCount { get; }

        /// <summary>
        /// Supprime tous les abonnés actifs. Sûr même en cours de dispatch.
        /// </summary>
        public abstract void ClearListeners();

        /// <summary>
        /// Déclenche une émission de test (avec la valeur de debug configurée pour les canaux typés).
        /// </summary>
        public abstract void RaiseDebug();

#if DEBUG
        /// <summary>
        /// Collecte la liste des delegates actuellement abonnés (introspection Editor uniquement).
        /// </summary>
        internal abstract void CollectDebugSubscribers(System.Collections.Generic.List<System.Delegate> results);
#endif
    }

#if DEBUG
    /// <summary>
    /// Interface interne permettant à un wrapper d'abonnement (ex. <c>EventToState</c>) d'exposer son composant Unity propriétaire à l'éditeur.
    /// </summary>
    internal interface IDebugChannelSubscriberOwner
    {
        UnityEngine.Object DebugOwner { get; }
    }
#endif
}
