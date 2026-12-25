// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>Canal d'événement transportant un <see cref="Vector2"/>.</summary>
    [CreateAssetMenu(fileName = "Vector2EventChannel", menuName = "Talleyrand/Events/Unity/Vector2 Event Channel")]
    public sealed class Vector2EventChannel : EventChannel<Vector2> { }
}
