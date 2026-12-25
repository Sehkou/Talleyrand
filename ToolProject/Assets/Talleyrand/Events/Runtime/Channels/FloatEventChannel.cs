// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>Canal d'événement transportant un flottant (<see cref="float"/>).</summary>
    [CreateAssetMenu(fileName = "FloatEventChannel", menuName = "Talleyrand/Events/Primitives/Float Event Channel")]
    public sealed class FloatEventChannel : EventChannel<float> { }
}
