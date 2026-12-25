using Talleyrand.Events;
using UnityEngine;

namespace Talleyrand.Events.Generated
{
    /// <summary>Canal d'événement transportant une valeur de type <see cref="TestEnum"/>.</summary>
    [CreateAssetMenu(fileName = "TestEnumEventChannel", menuName = "Talleyrand/Events/State Machines/TestEnum/TestEnumEventChannel")]
    public sealed class TestEnumEventChannel : EventChannel<TestEnum> { }
}
