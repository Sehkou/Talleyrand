// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>Canal d'événement transportant un entier (<see cref="int"/>).</summary>
    [CreateAssetMenu(fileName = "IntEventChannel", menuName = "Talleyrand/Events/Primitives/Int Event Channel")]
    public sealed class IntEventChannel : EventChannel<int> { }
}
