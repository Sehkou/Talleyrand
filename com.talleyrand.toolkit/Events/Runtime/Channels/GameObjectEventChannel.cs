// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>Canal d'événement transportant une référence de <see cref="GameObject"/>.</summary>
    [CreateAssetMenu(fileName = "GameObjectEventChannel", menuName = "Talleyrand/Events/Unity/GameObject Event Channel")]
    public sealed class GameObjectEventChannel : EventChannel<GameObject> { }
}
