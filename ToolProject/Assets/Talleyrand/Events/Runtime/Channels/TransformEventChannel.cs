// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>Canal d'événement transportant une référence de <see cref="Transform"/>.</summary>
    [CreateAssetMenu(fileName = "TransformEventChannel", menuName = "Talleyrand/Events/Unity/Transform Event Channel")]
    public sealed class TransformEventChannel : EventChannel<Transform> { }
}
