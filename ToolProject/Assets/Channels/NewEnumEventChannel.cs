using Talleyrand.Events;
using UnityEngine;

/// <summary>Canal d'événement transportant une valeur de type <see cref="NewEnum"/>.</summary>
[CreateAssetMenu(fileName = "NewEnumEventChannel", menuName = "Talleyrand/Events/State Machines/NewEnum/NewEnumEventChannel")]
public sealed class NewEnumEventChannel : EventChannel<NewEnum> { }
