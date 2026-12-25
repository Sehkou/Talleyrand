// Author: Clement PERSYN

using UnityEngine;

namespace Talleyrand.Events.Components
{
    /// <summary>Composant reliant un <see cref="GameObjectEventChannel"/> à un <c>UnityEvent&lt;GameObject&gt;</c> dans l'Inspector.</summary>
    public sealed class GameObjectEventListener : UnityEventListener<GameObject> { }
}
