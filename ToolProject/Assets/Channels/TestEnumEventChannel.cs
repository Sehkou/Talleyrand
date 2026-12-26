using Talleyrand.Events;
using UnityEngine;

/// <summary>Canal d'événement transportant une valeur de type <see cref="TestEnum"/>.</summary>
[CreateAssetMenu(fileName = "TestEnumEventChannel", menuName = "Talleyrand/Events/Custom/TestEnumEventChannel")]
public sealed class TestEnumEventChannel : EventChannel<TestEnum> { }
