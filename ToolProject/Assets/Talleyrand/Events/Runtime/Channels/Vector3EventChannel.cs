// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>Canal d'événement transportant un <see cref="Vector3"/>.</summary>
    [CreateAssetMenu(fileName = "Vector3EventChannel", menuName = "Talleyrand/Events/Unity/Vector3 Event Channel")]
    public sealed class Vector3EventChannel : EventChannel<Vector3> { }
}
