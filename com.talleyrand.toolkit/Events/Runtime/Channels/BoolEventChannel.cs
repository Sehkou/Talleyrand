// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>Canal d'événement transportant un booléen.</summary>
    [CreateAssetMenu(fileName = "BoolEventChannel", menuName = "Talleyrand/Events/Primitives/Bool Event Channel")]
    public sealed class BoolEventChannel : EventChannel<bool> { }
}
