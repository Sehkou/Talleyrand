// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events.Components
{
    /// <summary>Composant reliant un <see cref="TransformEventChannel"/> à un <c>UnityEvent&lt;Transform&gt;</c> dans l'Inspector.</summary>
    public sealed class TransformEventListener : UnityEventListener<Transform> { }
}
