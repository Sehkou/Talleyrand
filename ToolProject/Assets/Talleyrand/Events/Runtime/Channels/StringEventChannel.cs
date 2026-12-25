// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events
{
    /// <summary>Canal d'événement transportant une chaîne de caractères (<see cref="string"/>).</summary>
    [CreateAssetMenu(fileName = "StringEventChannel", menuName = "Talleyrand/Events/Primitives/String Event Channel")]
    public sealed class StringEventChannel : EventChannel<string> { }
}
